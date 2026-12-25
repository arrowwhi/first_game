extends SceneTree

# Проверка цикла шага 10: меню → новая игра → лагерь → заход → исход → лагерь → меню → «Продолжить»;
# повреждённый файл, файл новой версии, подтверждение новой игры, двойные нажатия.
# Шаг 14: лагерь по умолчанию выбирает бесконечный режим; цикл шага 10 и ступени идут на арене (pick_arena),
# заход раздела магазина — бесконечный. Выбор режима целиком — checks/camp/run_mode.gd.
# Запуск из корня репозитория: godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]
# Проба: app/probes/CampProbe.cs. Настоящий user://save.json не трогается: автозагрузке Session подменяется
# путь на временную папку прогона (CHECKS_TMP).
const Mouse := preload("res://checks/common/mouse.gd")

var base_dir := checks_tmp("camp")
const STR := 1
var failures := 0
var checks := 0
var shots_dir := ""
var session
var router
var probe
var rules: Resource
var db: Resource
var scene_changes := 0
var saved_count := 0
var only := ""
const W1 := 1
const W2 := 2
const SHIELD := 3
const ITEM := 5
const MELEE_POWER := 18
const ARMOR := 14
var dummy: Node3D = null

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
		if arg.begins_with("--only="):
			only = arg.substr(7)
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func frames(n: int) -> void:
	for i in n:
		await process_frame

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await process_frame
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	img.save_png(path)
	print("  SHOT ", path)

func fresh_dir(name: String) -> String:
	var dir := base_dir + "/" + name
	if DirAccess.dir_exists_absolute(dir):
		OS.execute("rm", ["-rf", dir])
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func write(path: String, text: String) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(text)
	f.close()

func read(path: String) -> String:
	return FileAccess.get_file_as_string(path)

# Отдельный экземпляр Session на тот же файл: что лежит на диске, как после перезапуска игры.
func describe_file(path: String) -> String:
	var s = load("res://app/Session.cs").new()
	s.SavePath = path
	s.Setup(rules, db)
	s.name = "FileProbeSession"
	root.add_child(s)
	var d: String = probe.Describe(s)
	root.remove_child(s)
	s.free()
	return d

func use_save(path: String) -> String:
	session.SavePath = path
	# Как загрузка при запуске игры.
	return probe.DoLoad(session)

# Шаг 13: «Новая игра» (после подтверждения перезаписи, если файл есть) открывает выбор класса, игру начинает
# кнопка класса. Сценарий проверяет цикл воином — классом по умолчанию; классы целиком — checks/camp/hero_classes.gd.
func pick_class(menu: Node, id: String = "warrior") -> void:
	ok(menu.IsClassChoiceVisible and menu.ClassButton(id) != null and current_scene == menu, "показан выбор класса, кнопка «%s»" % id)
	if menu.ClassButton(id) != null:
		menu.ClassButton(id).pressed.emit()

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

func mouse_button(pos: Vector2, pressed: bool, double := false) -> void:
	var e := InputEventMouseButton.new()
	e.double_click = double
	e.button_index = MOUSE_BUTTON_LEFT
	e.pressed = pressed
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	if pressed:
		e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func mouse_move(pos: Vector2) -> void:
	var e := InputEventMouseMotion.new()
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	Input.parse_input_event(e)

# Двойной щелчок по центру узла, как в сценарии магазина.
func double_click(c: Control) -> void:
	var p := c.get_global_rect().get_center()
	mouse_move(p)
	await frames(1)
	mouse_button(p, true)
	await frames(1)
	mouse_button(p, false)
	await frames(1)
	mouse_button(p, true, true)
	await frames(1)
	mouse_button(p, false)
	await frames(3)

func on_scene_changed() -> void:
	scene_changes += 1

func on_saved() -> void:
	saved_count += 1

func alive_enemies(scene: Node) -> Array:
	var res := []
	for e in scene.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

func kill_alive(scene: Node) -> void:
	for e in alive_enemies(scene):
		e.get_node("HealthComponent").TakeDamage(1000000.0)

func menu_btn(menu: Node, name: String) -> Button:
	return menu.get_node("Center/Box/Buttons/" + name)

func camp_btn(camp: Node, name: String) -> Button:
	return camp.get_node("Layout/TopBar/Row/" + name)

# Шаг 14: по умолчанию лагерь выбирает бесконечный режим; цикл шага 10 и ступени идут на арене, как щелчок по пункту.
func pick_arena(camp: Node) -> void:
	var modes: OptionButton = camp.ModeSelect
	modes.select(modes.get_item_index(1))
	modes.item_selected.emit(modes.get_item_index(1))

func run() -> void:
	root.size = Vector2i(1152, 648)
	await process_frame
	rules = load("res://data/progression/profile_rules.tres")
	db = load("res://data/items/item_database.tres")
	probe = load("res://app/probes/CampProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)
	var user_save_text := read(user_save) if user_save_existed else ""
	scene_changed.connect(on_scene_changed)
	node_added.connect(seed_main)
	session.Saved.connect(on_saved)
	ok(router != null and router.ChangeCount == 0, "автозагрузка SceneRouter есть, смен сцены не было")
	if only == "cycle":
		await cycle10()
		await direct_run()
		finish(user_save, user_save_existed, user_save_text)
		return

	# ---------- 1. Меню без сохранения ----------
	print("== 1. Меню без сохранения")
	var a := fresh_dir("a")
	var a_path := a + "/save.json"
	ok(use_save(a_path).begins_with("ok=False missing=True"), "файла нет")
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	var menu: Node = await go(router.GoToMainMenu)
	ok(menu != null and menu.name == "MainMenu", "открыто главное меню")
	ok(router.ChangeCount == 1 and scene_changes == 1, "одна смена сцены (%d, %d)" % [router.ChangeCount, scene_changes])
	ok(not menu_btn(menu, "Continue").visible, "«Продолжить» скрыта: сохранения нет")
	ok(menu.MessageText == "", "сообщения нет")
	ok(menu_btn(menu, "NewGame").has_focus(), "фокус на «Новая игра»")
	await shot("01_menu_no_save")

	print("== 2. Новая игра без сохранения → лагерь")
	menu_btn(menu, "NewGame").pressed.emit()
	ok(not menu.IsConfirmVisible, "подтверждение не нужно: сохранения нет")
	var camp: Node = await go(func(): pick_class(menu))
	ok(camp != null and camp.name == "CampScreen", "открыт лагерь")
	ok(FileAccess.file_exists(a_path), "при входе в лагерь файл записан")
	ok(saved_count == 1, "Save при входе один раз (%d)" % saved_count)
	ok(camp.StatusText == "", "строка состояния пуста")
	ok(describe_file(a_path) == probe.Describe(session), "файл = профиль в памяти: " + describe_file(a_path))
	ok(camp.SelectedMode == 0 and session.SelectedLevelId == "endless" and session.SelectedTier == 1,
		"по умолчанию выбран бесконечный режим: %s, ступень %d" % [session.SelectedLevelId, session.SelectedTier])
	pick_arena(camp)
	ok(session.SelectedLevelId == "level_01" and session.SelectedTier == 1, "выбрана «Арена»: level_01, ступень 1")
	ok(camp.TierCount == 1, "в списке одна ступень")
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	ok(tabs.get_tab_title(0) == "Снаряжение" and tabs.get_tab_title(1) == "Характеристики" and tabs.get_tab_title(2) == "Магазин",
		"вкладки: %s, %s, %s" % [tabs.get_tab_title(0), tabs.get_tab_title(1), tabs.get_tab_title(2)])
	ok(tabs.current_tab == 0, "открыта вкладка «Снаряжение»")
	ok(camp_btn(camp, "Run").has_focus(), "фокус на «В заход»")

	print("== 3. Надеть предмет, разложить очко")
	probe.Give(session, db)
	await frames(2)
	await shot("02_camp_inventory")
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	var json_before := read(a_path)
	var cell = inv.CellAt(Vector2i(1, 0))
	cell.DoubleClicked.emit(Vector2i(1, 0))
	await frames(2)
	var desc: String = probe.Describe(session)
	# Шаг 13: у воина второе место оружия пусто, двойной щелчок надевает туда (Equipment.PreferredSlot).
	ok(desc.contains("eq=Weapon1:sword/L1/Common[];Weapon2:sword/L2/Rare"), "меч надет во второе место: " + desc)
	ok(saved_count == 2, "после надевания Save (%d)" % saved_count)
	ok(read(a_path) != json_before, "файл обновлён")
	ok(describe_file(a_path) == desc, "файл = профиль: " + describe_file(a_path))

	tabs.current_tab = 1
	await frames(2)
	var stats: Node = camp.get_node("Layout/Tabs/StatsScreen")
	ok(stats.visible, "вкладка «Характеристики» открыта")
	var free_before: int = stats.Remaining
	ok(free_before > 0, "свободных очков: %d" % free_before)
	stats.PrimaryRow(STR).PlusClicked.emit(STR)
	await frames(1)
	ok(stats.PendingTo(STR) == 1, "черновик: +1 к силе")
	ok(saved_count == 2, "черновик не сохраняет")
	await shot("03_camp_stats")
	stats.ApplyButton.pressed.emit()
	await frames(2)
	desc = probe.Describe(session)
	ok(desc.contains("alloc=Strength=1"), "очко разложено: " + desc)
	ok(saved_count == 3, "после «Применить» Save (%d)" % saved_count)
	ok(describe_file(a_path) == desc, "файл = профиль после раскладки")

	print("== 4. Уход с вкладки характеристик сбрасывает черновик")
	stats.PrimaryRow(STR).PlusClicked.emit(STR)
	ok(stats.PendingTo(STR) == 1, "черновик: +1")
	var json_alloc := read(a_path)
	tabs.current_tab = 2
	await frames(2)
	ok(stats.PendingTo(STR) == 0, "после перехода на «Магазин» черновик пуст")
	ok(read(a_path) == json_alloc and probe.Describe(session) == desc, "профиль и файл не изменились")
	ok(camp.get_node("Layout/Tabs/ShopScreen").is_visible_in_tree(), "вкладка магазина открыта")
	await shot("04_camp_shop")
	tabs.current_tab = 1
	stats.PrimaryRow(STR).PlusClicked.emit(STR)
	ok(stats.PendingTo(STR) == 1, "снова черновик +1 перед уходом из лагеря")

	print("== 5. В заход (двойное нажатие)")
	var changes: int = router.ChangeCount
	var sc := scene_changes
	camp_btn(camp, "Run").pressed.emit()
	camp_btn(camp, "Run").pressed.emit()
	ok(stats.PendingTo(STR) == 0, "уход из лагеря сбросил черновик")
	var main: Node = await go(func(): pass)
	ok(main != null and main.name == "Main", "открыт заход")
	ok(router.ChangeCount == changes + 1 and scene_changes == sc + 1, "одна смена сцены на два нажатия (%d, %d)" % [router.ChangeCount - changes, scene_changes - sc])
	var rc: Node = main.get_node("Run")
	ok(rc.State == 1 or (rc.State == 2 and rc.IsChoosingAbility), "RunController: волна или выбор способности перед волной 1 (%d)" % rc.State)
	ok(probe.Describe(session) == desc, "профиль при старте захода тот же")

	print("== 6. Поражение во время выбора способности → «В лагерь»")
	var hud: Node = main.get_node("HudRoot")
	var hero: Node = main.get_node("Hero")
	var choice_screen: Control = hud.get_node("%AbilityChoiceScreen")
	ok(rc.State == 2 and rc.CurrentWave == 0 and rc.IsChoosingAbility, "заход начался с выбора способности перед волной 1")
	ok(choice_screen.is_visible_in_tree(), "экран выбора способности открыт")
	ok(not paused, "во время выбора дерево не на паузе")
	print("  INFO действие pause в InputMap: ", InputMap.has_action("pause"), "; кнопки меню в заходе нет")
	hero.Health.TakeDamage(100000000.0)
	await frames(3)
	ok(rc.State == 4, "поражение: State == Lost")
	ok(not choice_screen.is_visible_in_tree(), "поражение закрыло экран выбора")
	var camp_button: Button = hud.get_node("%CampButton")
	ok(hud.get_node("%OutcomePanel").visible and hud.get_node("%DefeatTitle").visible, "панель «Поражение» видна")
	ok(camp_button.is_visible_in_tree() and hud.get_node("%RestartButton").is_visible_in_tree(), "кнопки «Начать заново» и «В лагерь» видны")
	ok(root.get_visible_rect().encloses(camp_button.get_global_rect()), "«В лагерь» внутри окна")
	await frames(20)
	await shot("05_outcome_defeat")
	changes = router.ChangeCount
	sc = scene_changes
	var saves := saved_count
	camp_button.pressed.emit()
	camp_button.pressed.emit()
	hud.get_node("%RestartButton").pressed.emit()
	camp = await go(func(): pass)
	ok(camp != null and camp.name == "CampScreen", "после поражения — лагерь")
	ok(root.find_child("AbilityChoiceScreen", true, false) == null, "в лагере экрана выбора способности нет")
	ok(not paused, "в лагере дерево не на паузе")
	ok(router.ChangeCount == changes + 1 and scene_changes == sc + 1, "одна смена сцены на три нажатия (%d, %d)" % [router.ChangeCount - changes, scene_changes - sc])
	ok(saved_count == saves + 1, "вход в лагерь сохранил игру")
	ok(describe_file(a_path) == probe.Describe(session), "файл = профиль")
	ok(probe.Describe(session).contains("tiers= "), "поражение ступень не открыло: " + probe.Describe(session))

	print("== 7. Победа → ступень 2 открыта")
	main = await go(camp_btn(camp, "Run").pressed.emit)
	rc = main.get_node("Run")
	hud = main.get_node("HudRoot")
	hero = main.get_node("Hero")
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	var guard := 0
	while rc.State != 3 and rc.State != 4 and guard < 60000:
		if rc.State == 1:
			kill_alive(main)
		elif rc.State == 2 and rc.IsChoosingAbility:
			rc.ChooseAbility(rc.CurrentChoice[0].Id)
		elif rc.State == 2:
			rc.StartNextWave()
		await physics_frame
		guard += 1
	ok(rc.State == 3, "заход выигран (State %d, кадров %d)" % [rc.State, guard])
	await frames(3)
	ok(hud.get_node("%VictoryTitle").visible and hud.get_node("%CampButton").is_visible_in_tree(), "панель «Победа» с «В лагерь»")
	ok(probe.Describe(session).contains("tiers=level_01=2"), "ступень 2 открыта в профиле: " + probe.Describe(session))
	await frames(20)
	await shot("06_outcome_victory")
	camp = await go(hud.get_node("%CampButton").pressed.emit)
	ok(camp.name == "CampScreen", "после победы — лагерь")
	ok(camp.TierCount == 2, "в списке две ступени")
	ok(session.SelectedTier == 1, "прежний выбор (ступень 1) сохранён")
	ok(describe_file(a_path).contains("tiers=level_01=2"), "открытая ступень записана в файл")
	var select: OptionButton = camp_btn(camp, "TierSelect")
	select.select(1)
	select.item_selected.emit(1)
	ok(session.SelectedTier == 2, "выбрана ступень 2")
	await shot("07_camp_tier2")

	print("== 7b. Победа на уровне, не совпадающем с выбранным")
	var tiers_before: String = probe.Describe(session)
	ok(session.TrySelectRun("level_99", 1), "выбран чужой уровень level_99")
	main = await go(router.GoToRun)
	ok(main.name == "Main" and main.get_node("Run").Level.Id == "level_01", "заход идёт на level_01")
	main.get_node("Run").RunWon.emit()
	await frames(2)
	var after_wrong: String = probe.Describe(session)
	ok(after_wrong.contains("tiers=level_01=2 ") and not after_wrong.contains("level_99"), "ступень не отмечена: " + after_wrong)
	ok(not main.get_node("HudRoot/%AbilityChoiceScreen").is_visible_in_tree(), "победа закрыла экран выбора, открытый перед волной 1")
	camp = await go(router.GoToCamp)
	ok(camp.name == "CampScreen", "назад в лагерь")
	ok(root.find_child("AbilityChoiceScreen", true, false) == null and not paused, "в лагере нет экрана выбора, паузы нет")
	ok(camp.SelectedMode == 0, "уровень не из лагеря — лагерь вернулся к бесконечному режиму")
	pick_arena(camp)
	select = camp_btn(camp, "TierSelect")
	select.select(1)
	select.item_selected.emit(1)

	print("== 8. В меню → «Продолжить» читает файл заново")
	var final_desc: String = probe.Describe(session)
	menu = await go(camp_btn(camp, "Menu").pressed.emit)
	ok(menu.name == "MainMenu", "открыто меню")
	ok(menu_btn(menu, "Continue").visible and menu_btn(menu, "Continue").has_focus(), "«Продолжить» видна и в фокусе")
	ok(menu.MessageText == "", "сообщения нет")
	await shot("08_menu_with_save")
	# Профиль в памяти затираем: «Продолжить» должна взять всё из файла, как после перезапуска игры.
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	ok(probe.Describe(session).begins_with("lvl=1 exp=0"), "в памяти пустой профиль")
	changes = router.ChangeCount
	menu_btn(menu, "Continue").pressed.emit()
	menu_btn(menu, "Continue").pressed.emit()
	camp = await go(func(): pass)
	ok(camp.name == "CampScreen", "«Продолжить» → лагерь")
	ok(router.ChangeCount == changes + 1, "одна смена сцены на два нажатия")
	ok(probe.Describe(session) == final_desc, "профиль восстановлен из файла: " + probe.Describe(session))
	ok(final_desc.contains("Weapon2:sword/L2/Rare") and final_desc.contains("alloc=Strength=1"), "экипировка и очки на месте")
	inv = camp.get_node("Layout/Tabs/InventoryScreen")
	ok(inv.CellAt(Vector2i(0, 1)).HasItem, "ячейка оружия 1 показывает меч")
	stats = camp.get_node("Layout/Tabs/StatsScreen")
	ok(camp.TierCount == 2 and camp.SelectedArenaTier == 2 and camp.SelectedMode == 0,
		"после загрузки бесконечный режим, в списке арены по умолчанию высшая ступень 2")

	print("== 9. Новая игра при сохранении — подтверждение")
	menu = await go(router.GoToMainMenu)
	var json_keep := read(a_path)
	menu_btn(menu, "NewGame").pressed.emit()
	await frames(2)
	ok(menu.IsConfirmVisible, "показан вопрос «перезаписать?»")
	ok(current_scene == menu and read(a_path) == json_keep, "без ответа ничего не происходит")
	await shot("09_menu_confirm")
	menu.get_node("ConfirmPanel/Center/Panel/Box/Buttons/Cancel").pressed.emit()
	await frames(2)
	ok(not menu.IsConfirmVisible and current_scene == menu, "«Отмена» закрыла вопрос")
	ok(read(a_path) == json_keep and probe.Describe(session) == final_desc, "файл и профиль не тронуты")
	menu_btn(menu, "NewGame").pressed.emit()
	menu.get_node("ConfirmPanel/Center/Panel/Box/Buttons/Confirm").pressed.emit()
	camp = await go(func(): pick_class(menu))
	ok(camp.name == "CampScreen", "«Да» → выбор класса → лагерь")
	var fresh: String = describe_file(a_path).split(" shop=")[0]
	ok(fresh.begins_with("lvl=1 exp=0 free=0") and not fresh.contains("=1,") and fresh.contains("gold=0 tiers= bag= eq=Weapon1:sword/L1/Common[];Shield:wooden_shield/L1/Common[] "), "файл перезаписан новым профилем воина: " + fresh)

	print("== 10. Повреждённый файл")
	var b := fresh_dir("b")
	var b_path := b + "/save.json"
	write(b_path, "{ это не json")
	ok(use_save(b_path).begins_with("ok=False missing=False error=Corrupted"), "загрузка: Corrupted")
	menu = await go(router.GoToMainMenu)
	ok(not menu_btn(menu, "Continue").visible, "«Продолжить» скрыта")
	var files_b := DirAccess.get_files_at(b)
	ok(files_b.size() == 1 and files_b[0].begins_with("save.corrupt-"), "файл отложен: " + str(files_b))
	ok(files_b.size() == 1 and read(b + "/" + files_b[0]) == "{ это не json", "копия не изменена")
	ok(menu.MessageText.begins_with("Сохранение повреждено") and files_b.size() == 1 and menu.MessageText.contains(files_b[0]), "сообщение: " + menu.MessageText)
	await shot("10_menu_corrupt")
	menu = await go(router.GoToMainMenu)
	ok(menu.MessageText.begins_with("Сохранение повреждено"), "сообщение остаётся до ухода из меню")
	menu_btn(menu, "NewGame").pressed.emit()
	ok(not menu.IsConfirmVisible, "сохранения нет — без подтверждения")
	camp = await go(func(): pick_class(menu))
	ok(camp.name == "CampScreen" and FileAccess.file_exists(b_path), "новая игра записана в save.json")
	ok(DirAccess.get_files_at(b).size() == 2 and read(b + "/" + files_b[0]) == "{ это не json", "отложенная копия цела")
	menu = await go(router.GoToMainMenu)
	ok(menu.MessageText == "" and menu_btn(menu, "Continue").visible, "после ухода из меню сообщения нет, «Продолжить» видна")

	print("== 10b. Повреждённый файл, отложить не удалось")
	var e := fresh_dir("e")
	var e_path := e + "/save.json"
	write(e_path, "[1, 2")
	OS.execute("chmod", ["555", e])
	var r_e := use_save(e_path)
	ok(r_e.begins_with("ok=False missing=False error=Corrupted") and r_e.ends_with("copy="), "Corrupted, копии нет: " + r_e)
	ok(FileAccess.file_exists(e_path) and DirAccess.get_files_at(e).size() == 1, "файл остался на месте")
	menu = await go(router.GoToMainMenu)
	ok(not menu_btn(menu, "Continue").visible, "«Продолжить» скрыта: файл тот же, что не загрузился")
	ok(menu_btn(menu, "NewGame").visible, "«Новая игра» видна")
	ok(menu.MessageText.begins_with("Сохранение не загрузилось, и отложить файл не удалось"), "сообщение: " + menu.MessageText)
	await shot("10b_menu_not_moved")
	menu = await go(router.GoToMainMenu)
	ok(not menu_btn(menu, "Continue").visible, "после возврата в меню «Продолжить» всё ещё скрыта")
	OS.execute("chmod", ["755", e])
	menu_btn(menu, "NewGame").pressed.emit()
	ok(menu.IsConfirmVisible, "файл есть — подтверждение")
	menu.get_node("ConfirmPanel/Center/Panel/Box/Buttons/Confirm").pressed.emit()
	camp = await go(func(): pick_class(menu))
	ok(camp.name == "CampScreen" and camp.StatusText == "", "новая игра записана поверх файла")
	ok(read(e_path) != "[1, 2", "файл перезаписан")
	menu = await go(router.GoToMainMenu)
	ok(menu_btn(menu, "Continue").visible, "файл изменился — «Продолжить» снова видна")

	print("== 11. Файл новой версии")
	var c := fresh_dir("c")
	var c_path := c + "/save.json"
	var v99 := json_keep.replace("\"version\": 2", "\"version\": 99")
	ok(v99 != json_keep, "собран файл версии 99")
	write(c_path, v99)
	var mtime := FileAccess.get_modified_time(c_path)
	ok(use_save(c_path).contains("error=UnsupportedVersion"), "загрузка: UnsupportedVersion")
	ok(session.IsSaveBlocked, "запись запрещена")
	menu = await go(router.GoToMainMenu)
	ok(not menu_btn(menu, "Continue").visible, "«Продолжить» скрыта")
	ok(menu.MessageText.begins_with("Сохранение сделано более новой версией"), "сообщение: " + menu.MessageText)
	await shot("11_menu_newer")
	# Лагерь при запрете записи (прямой переход, в игре сюда без новой игры не попасть): ошибка в строке состояния.
	camp = await go(router.GoToCamp)
	ok(camp.StatusText.begins_with("Игра не сохранена.") and camp.StatusText.contains("более новой версией"), "строка состояния: " + camp.StatusText)
	ok(read(c_path) == v99 and FileAccess.get_modified_time(c_path) == mtime, "файл новой версии не изменён")
	await shot("12_camp_save_blocked")
	menu = await go(router.GoToMainMenu)
	ok(menu.MessageText.begins_with("Сохранение сделано более новой версией"), "сообщение о версии держится, пока запрет")
	menu_btn(menu, "NewGame").pressed.emit()
	ok(menu.IsConfirmVisible, "файл есть — подтверждение")
	menu.get_node("ConfirmPanel/Center/Panel/Box/Buttons/Cancel").pressed.emit()
	ok(read(c_path) == v99 and session.IsSaveBlocked, "«Отмена»: файл и запрет на месте")
	menu_btn(menu, "NewGame").pressed.emit()
	menu.get_node("ConfirmPanel/Center/Panel/Box/Buttons/Confirm").pressed.emit()
	camp = await go(func(): pick_class(menu))
	ok(not session.IsSaveBlocked and camp.StatusText == "", "новая игра сняла запрет, сохранение прошло")
	var files_c := DirAccess.get_files_at(c)
	var aside := ""
	for f in files_c:
		if f.begins_with("save.corrupt-"):
			aside = f
	ok(files_c.size() == 2 and aside != "" and read(c + "/" + aside) == v99, "файл версии 99 отложен нетронутым: " + str(files_c))

	print("== 12. Предупреждения загрузки")
	var d := fresh_dir("d")
	var d_path := d + "/save.json"
	write(d_path, json_keep.replace("\"sword\"", "\"no_such_base\""))
	var r_d := use_save(d_path)
	ok(r_d.begins_with("ok=True") and not r_d.contains("warnings=0"), "загружено с предупреждениями: " + r_d)
	menu = await go(router.GoToMainMenu)
	ok(menu.MessageText.begins_with("Сохранение загружено, но часть данных устарела"), "сообщение: " + menu.MessageText)
	ok(menu_btn(menu, "Continue").visible, "«Продолжить» видна")

	print("== 14. Магазин в лагере")
	root.size = Vector2i(1152, 648)
	var f := fresh_dir("f")
	var f_path := f + "/save.json"
	use_save(f_path)
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	session.ShopRestockDue = false
	camp = await go(router.GoToCamp)
	var shop: Control = camp.get_node("Layout/Tabs/ShopScreen")
	inv = camp.get_node("Layout/Tabs/InventoryScreen")
	tabs = camp.get_node("Layout/Tabs")
	ok(tabs.get_tab_title(2) == "Магазин" and tabs.get_tab_control(2) == shop, "вкладка «Магазин» — экран магазина")
	ok(probe.StockCount(session) == 6 and shop.StockCellCount == 6, "пустой ассортимент новой игры заполнен при входе (%d)" % probe.StockCount(session))
	ok(describe_file(f_path) == probe.Describe(session), "ассортимент записан в файл при входе")
	tabs.current_tab = 2
	await frames(2)
	await shot("14_camp_shop")
	var stock_entry: String = probe.StockPrint(session)

	# Нехватка золота: у новой игры золота нет.
	saves = saved_count
	var file_before := read(f_path)
	ok(shop.BuyAt(0) == 3 and shop.MessageText.begins_with("Не хватает золота"), "нехватка золота: " + shop.MessageText)
	await frames(2)
	ok(saved_count == saves and read(f_path) == file_before, "отказ не сохраняет")

	# Покупка двойным щелчком.
	probe.SetGold(session, 100000)
	var bag_text_before: String = inv.BackpackCountText
	var bag_before: int = probe.BagCount(session)
	var price: int = shop.StockPrice(1)
	await double_click(shop.StockCell(1))
	ok(shop.LastPurchaseResult == 1, "покупка двойным щелчком (%d): %s" % [shop.LastPurchaseResult, shop.MessageText])
	ok(probe.Gold(session) == 100000 - price and probe.BagCount(session) == bag_before + 1, "золото списано (%d), предмет в рюкзаке" % price)
	ok(saved_count == saves + 1, "после покупки Save (%d)" % (saved_count - saves))
	ok(describe_file(f_path) == probe.Describe(session), "файл = профиль после покупки")
	ok(inv.BackpackCountText != bag_text_before, "вкладка «Снаряжение» перерисовала рюкзак: %s → %s" % [bag_text_before, inv.BackpackCountText])
	await shot("14_camp_shop_bought")

	# Продажа.
	saves = saved_count
	var gold_before: int = probe.Gold(session)
	var sell_price: int = shop.BackpackSellPrice(0)
	ok(shop.SellAt(0), "продажа: " + shop.MessageText)
	await frames(2)
	ok(probe.Gold(session) == gold_before + sell_price and probe.BagCount(session) == bag_before, "золото начислено (%d), предмет ушёл" % sell_price)
	ok(saved_count == saves + 1 and describe_file(f_path) == probe.Describe(session), "после продажи Save, файл = профиль")

	# Полный рюкзак.
	probe.FillBag(session, db)
	await frames(2)
	saves = saved_count
	var r_full: int = shop.BuyAt(2)
	await frames(2)
	ok(r_full == 4 and shop.MessageText.begins_with("Рюкзак полон"), "полный рюкзак: " + shop.MessageText)
	ok(saved_count == saves, "отказ при полном рюкзаке не сохраняет")
	probe.ClearBag(session)
	await frames(2)

	# Перезапуск без захода: новый Load из файла даёт тот же ассортимент.
	var stock_saved: String = probe.StockPrint(session)
	ok(stock_saved != stock_entry, "купленный товар ушёл из ассортимента")
	menu = await go(camp_btn(camp, "Menu").pressed.emit)
	ok(use_save(f_path).begins_with("ok=True"), "файл загружен заново")
	camp = await go(router.GoToCamp)
	ok(probe.StockPrint(session) == stock_saved, "без захода ассортимент тот же")

	# После захода ассортимент другой, и он уже в файле.
	main = await go(camp_btn(camp, "Run").pressed.emit)
	ok(main.name == "Main", "заход")
	camp = await go(router.GoToCamp)
	ok(not session.ShopRestockDue, "лагерь снял флаг обновления")
	ok(probe.StockPrint(session) != stock_saved and probe.StockCount(session) == 6, "после захода ассортимент другой")
	ok(describe_file(f_path) == probe.Describe(session), "новый ассортимент записан при возврате")
	var stock_after_run: String = probe.StockPrint(session)
	menu = await go(camp_btn(camp, "Menu").pressed.emit)
	camp = await go(router.GoToCamp)
	ok(probe.StockPrint(session) == stock_after_run, "лагерь без захода ассортимент не меняет")

	print("== 13. «В лагерь» скрыта без подписчика")
	var lone_hud: Node = load("res://features/hud/hud_root.tscn").instantiate()
	root.add_child(lone_hud)
	await frames(1)
	ok(not lone_hud.get_node("%CampButton").visible, "HUD без SetCampAvailable: кнопки нет")
	lone_hud.SetCampAvailable(true)
	ok(lone_hud.get_node("%CampButton").visible, "SetCampAvailable(true) показывает кнопку")
	lone_hud.queue_free()
	await frames(1)

	await cycle10()
	await direct_run()
	finish(user_save, user_save_existed, user_save_text)

func finish(user_save: String, user_save_existed: bool, user_save_text: String) -> void:
	print("== Итог")
	ok(mains_added > 0 and loot_seeded == mains_added and ability_seeded == mains_added,
		"зёрна поставлены в каждую главную сцену: сцен %d, добыча %d, способности %d" % [mains_added, loot_seeded, ability_seeded])
	ok(FileAccess.file_exists(user_save) == user_save_existed and (not user_save_existed or read(user_save) == user_save_text), "настоящий user://save.json не тронут")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

func physics(n: int) -> void:
	for i in n:
		await physics_frame

func base_index(id: String) -> int:
	for i in db.Bases.size():
		if db.Bases[i].Id == id:
			return i
	return -1

func pass_choices(rc: Node) -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)

# Настоящий удар мечом по мишени из melee_test.tscn перед героем (как в session/profile_in_run.gd).
# Возвращает [урон, крит, ожидаемый урон по формуле с уроном оружия, урон оружия по хитбоксу] или [].
func strike(scene: Node, hero: Node3D, seed: int) -> Array:
	if dummy == null or not is_instance_valid(dummy):
		var holder: Node = load("res://features/player/melee_test.tscn").instantiate()
		dummy = holder.get_node("TargetFront")
		holder.remove_child(dummy)
		dummy.owner = null
		holder.free()
		scene.add_child(dummy)
	var fwd: Vector3 = -hero.global_basis.z
	fwd.y = 0
	dummy.global_position = Vector3(hero.global_position.x, 0.0, hero.global_position.z) + fwd.normalized() * 1.2
	dummy.get_node("HealthComponent").Restore()
	await physics(2)
	var weapon: Node = hero.Weapon
	var hitbox: Node = weapon.get_node("HitboxComponent")
	var hits := []
	var on_hit := func(t, d, c): hits.append([t, d, c])
	hitbox.HitLanded.connect(on_hit)
	var result := []
	for attempt in 4:
		hits.clear()
		weapon.SetCritSeed(seed + attempt)
		var started: bool = hero.TryAttack()
		await physics(40)
		if started and hits.size() >= 1:
			var t: Node = hits[0][0]
			var dmg: float = hits[0][1]
			var crit: bool = hits[0][2]
			var armor: float = max(0.0, t.Stats.GetStat(ARMOR))
			var rules_c = hitbox.CombatRules
			var factor: float = (rules_c.CritMultiplier if crit else 1.0) * rules_c.ArmorConstant / (rules_c.ArmorConstant + armor)
			var expected: float = hitbox.Damage * (1.0 + hero.Stats.GetStat(MELEE_POWER)) * factor
			result = [dmg, crit, expected, hitbox.Damage]
			break
		await physics(30)
	hitbox.HitLanded.disconnect(on_hit)
	return result

# Заход из лагеря: выбор перед волной 1 пройден, волна 1 идёт, враги выключены (бой ведёт сценарий).
func enter_run(camp: Node) -> Node:
	var main: Node = await go(camp_btn(camp, "Run").pressed.emit)
	var rc: Node = main.get_node("Run")
	await pass_choices(rc)
	rc.StartNextWave()
	await frames(2)
	main.get_node("Enemies").process_mode = Node.PROCESS_MODE_DISABLED
	return main

func stats_text(camp: Node, label: String) -> String:
	return camp.get_node("Layout/Tabs/StatsScreen/Margin/Columns/HeroPanel/Box/" + label).text

# Критерий шага 10 целиком на временном файле: новая игра → лагерь → заход (урон, опыт, добыча) → лагерь →
# «перезапуск» (Load из файла) → «Продолжить» → надеть найденное → следующий заход с бонусами предмета.
func cycle10() -> void:
	print("== 15. Полный цикл шага 10: герой на профиле")
	var g := fresh_dir("g")
	var g_path := g + "/save.json"
	ok(use_save(g_path).begins_with("ok=False missing=True"), "файла нет")
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	var menu: Node = await go(router.GoToMainMenu)
	menu_btn(menu, "NewGame").pressed.emit()
	var camp: Node = await go(func(): pick_class(menu))
	ok(camp.name == "CampScreen" and FileAccess.file_exists(g_path), "новая игра → воин → лагерь, файл записан")
	pick_arena(camp)
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	ok(probe.Item(session, W1).begins_with("sword/L1/Common") and probe.Item(session, W2) == ""
		and probe.Item(session, SHIELD).begins_with("wooden_shield/L1/Common"),
		"стартовые меч и щит воина надеты, второе место пусто: %s | %s | %s" % [probe.Item(session, W1), probe.Item(session, W2), probe.Item(session, SHIELD)])
	ok(inv.CellAt(Vector2i(0, W1)).HasItem and not inv.CellAt(Vector2i(0, W2)).HasItem and inv.CellAt(Vector2i(0, SHIELD)).HasItem,
		"лагерь показывает их в ячейках экипировки")
	ok(probe.Level(session) == 1 and probe.Experience(session) == 0 and probe.BagIds(session) == "", "уровень 1, опыта 0, рюкзак пуст")
	await shot("15_camp_start_gear")

	# ---- Заход 1 ----
	var main: Node = await enter_run(camp)
	var hero: Node3D = main.get_node("Hero")
	var rc: Node = main.get_node("Run")
	var loot: Node = main.get_node("LootController")
	ok(hero.GetWeapon(0).Def.Id == "sword" and hero.GetWeapon(1) == null and hero.Shield.IsEquipped, "в заходе меч и щит профиля, второй слот пуст")
	ok(is_equal_approx(hero.GetWeapon(0).Damage, probe.ItemDamage(session, W1)), "урон меча = урон предмета профиля (%s)" % hero.GetWeapon(0).Damage)
	ok(probe.StatsDiff(hero, session) == "", "характеристики героя = профиля: " + probe.StatsDiff(hero, session))
	var hit: Array = await strike(main, hero, 77)
	ok(hit.size() == 4, "удар мечом попал по мишени")
	if hit.size() == 4:
		ok(is_equal_approx(hit[3], probe.ItemDamage(session, W1)), "урон оружия в ударе = урон предмета (%s)" % hit[3])
		ok(abs(hit[0] - hit[2]) < 0.01, "урон удара по формуле: %s (ожидалось %s, крит %s)" % [hit[0], hit[2], hit[1]])
	# Опыт: 10 обычных скелетов — уровень 2.
	var far := Vector3(hero.global_position.x + 40.0, 0.0, hero.global_position.z + 40.0)
	for i in 10:
		rc.EnemyDied.emit("skeleton_minion", far)
	await frames(1)
	ok(probe.Level(session) == 2 and probe.Unspent(session) > 0, "опыт за убийства в профиле: уровень %d, очков %d" % [probe.Level(session), probe.Unspent(session)])
	# Добыча: усиленный воин роняет предмет, герой его подбирает.
	var items := []
	var guard := 0
	while items.size() == 0 and guard < 30:
		rc.EnemyDied.emit("elite_warrior", far)
		await physics(1)
		items = loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == ITEM)
		guard += 1
	ok(items.size() > 0, "усиленный воин уронил предмет")
	if items.size() > 0:
		items[0].global_position = Vector3(hero.global_position.x, 0.0, hero.global_position.z)
		await physics(4)
	ok(loot.RunItemCount >= 1, "предмет подобран: " + str(loot.GetRunItemIds()))
	var found_id: String = loot.GetRunItemIds()[0] if loot.RunItemCount > 0 else ""
	var level_run1: int = probe.Level(session)
	var exp_run1: int = probe.Experience(session)
	rc.RunWon.emit()
	await frames(3)
	var hud: Node = main.get_node("HudRoot")
	camp = await go(hud.get_node("%CampButton").pressed.emit)
	ok(camp.name == "CampScreen", "победа → «В лагерь» → лагерь")
	ok(found_id != "" and probe.BagIds(session).split(",").has(found_id), "найденный предмет в рюкзаке: %s" % probe.BagIds(session))
	ok(stats_text(camp, "Level").contains(str(level_run1)), "экран характеристик: «%s»" % stats_text(camp, "Level"))
	ok(stats_text(camp, "Experience").contains(str(exp_run1)), "опыт на экране: «%s»" % stats_text(camp, "Experience"))
	var after_run: String = probe.Describe(session)
	ok(describe_file(g_path) == after_run, "файл записан при возврате: " + after_run)

	# ---- Очки после нового уровня, «Применить» сохраняет ----
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	tabs.current_tab = 1
	await frames(2)
	var stats: Node = camp.get_node("Layout/Tabs/StatsScreen")
	ok(stats.Remaining == probe.Unspent(session) and stats.Remaining > 0, "очки доступны на экране: %d" % stats.Remaining)
	ok(not stats.PrimaryRow(STR).PlusButton.disabled, "кнопка «+» Силы доступна")
	var saves := saved_count
	var str_before: float = probe.ProfileStat(session, STR)
	stats.PrimaryRow(STR).PlusButton.pressed.emit()
	await frames(1)
	stats.ApplyButton.pressed.emit()
	await frames(2)
	ok(is_equal_approx(probe.ProfileStat(session, STR), str_before + 1.0), "«Применить»: Сила %s → %s" % [str_before, probe.ProfileStat(session, STR)])
	ok(saved_count == saves + 1 and describe_file(g_path) == probe.Describe(session), "«Применить» сохранило игру")
	await shot("15_camp_after_run")

	# ---- «Перезапуск»: профиль в памяти затёрт, файл читается заново ----
	var saved_desc: String = probe.Describe(session)
	menu = await go(camp_btn(camp, "Menu").pressed.emit)
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	ok(probe.Describe(session) != saved_desc, "профиль в памяти затёрт")
	ok(menu_btn(menu, "Continue").visible, "«Продолжить» видна")
	camp = await go(menu_btn(menu, "Continue").pressed.emit)
	ok(camp.name == "CampScreen" and probe.Describe(session) == saved_desc, "«Продолжить»: всё на месте")

	# ---- Надеть найденное, следующий заход с его бонусами ----
	inv = camp.get_node("Layout/Tabs/InventoryScreen")
	var bag_index: int = Array(probe.BagIds(session).split(",")).find(found_id)
	var slot := -1
	var before_equip := {}
	for id in [1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24]:
		before_equip[id] = probe.ProfileStat(session, id)
	if bag_index >= 0:
		inv.CellAt(Vector2i(1, bag_index)).DoubleClicked.emit(Vector2i(1, bag_index))
		await frames(2)
		for sl in range(1, 8):
			if probe.Item(session, sl).begins_with(found_id + "/") and not probe.Item(session, sl).begins_with("sword/L1/Common") and not probe.Item(session, sl).begins_with("wooden_shield/L1/Common"):
				slot = sl
	ok(slot >= 0, "найденный предмет надет: место %d, %s" % [slot, probe.Item(session, slot) if slot >= 0 else ""])
	ok(describe_file(g_path) == probe.Describe(session), "надевание сохранено")
	var item_stats: Array = probe.ItemStats(session, slot) if slot >= 0 else []
	pick_arena(camp)
	main = await enter_run(camp)
	hero = main.get_node("Hero")
	ok(probe.StatsDiff(hero, session) == "", "следующий заход: характеристики героя = профиля: " + probe.StatsDiff(hero, session))
	# Одна проверка на все бонусы предмета: число проверок сценария не зависит от того, сколько их выпало.
	var stat_line := []
	var bonuses_ok := item_stats.size() > 0
	for id in item_stats:
		stat_line.append("%d: герой %s, профиль %s, до надевания %s" % [id, hero.Stats.GetStat(id), probe.ProfileStat(session, id), before_equip[id]])
		bonuses_ok = bonuses_ok and is_equal_approx(hero.Stats.GetStat(id), probe.ProfileStat(session, id)) \
			and not is_equal_approx(hero.Stats.GetStat(id), before_equip[id])
	ok(bonuses_ok, "бонусы предмета у героя = профиля и изменились после надевания: %s" % [stat_line])
	ok(slot != W1 or is_equal_approx(hero.GetWeapon(0).Damage, probe.ItemDamage(session, W1)),
		"урон нового оружия у героя (если надето в первое место): %s" % hero.GetWeapon(0).Damage)
	print("  INFO бонусы предмета: ", item_stats, " ", stat_line)
	camp = await go(router.GoToCamp)
	ok(camp.name == "CampScreen", "назад в лагерь")

# Прямой запуск app/main.tscn (без меню и лагеря): профиль новый, на диск ничего не пишется.
func direct_run() -> void:
	print("== 16. Прямой запуск app/main.tscn не пишет на диск")
	var h := fresh_dir("h")
	var h_path := h + "/save.json"
	ok(use_save(h_path).begins_with("ok=False missing=True"), "файла нет")
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	change_scene_to_file("res://app/main.tscn")
	await frames(5)
	var main: Node = current_scene
	var rc: Node = main.get_node("Run")
	await pass_choices(rc)
	rc.StartNextWave()
	await frames(2)
	var hero: Node3D = main.get_node("Hero")
	ok(probe.Item(session, W1).begins_with("sword/L1/Common") and hero.GetWeapon(0).Def.Id == "sword", "профиль по умолчанию: стартовый меч")
	ok(session.SelectedLevelId == "", "уровень не выбран")
	for i in 10:
		rc.EnemyDied.emit("skeleton_minion", Vector3(40, 0, 40))
	rc.RunWon.emit()
	await frames(3)
	ok(probe.Level(session) == 2 and not probe.Describe(session).contains("tiers=level_01"), "опыт в профиле, ступень не отмечена")
	change_scene_to_file("res://features/hud/hud_test.tscn")
	await frames(5)
	ok(not FileAccess.file_exists(h_path) and DirAccess.get_files_at(h).size() == 0, "файл не появился")
	# Файл есть: прямой запуск читает его профиль и не переписывает.
	var g_path := base_dir + "/g/save.json"
	var g_text := read(g_path)
	ok(use_save(g_path).begins_with("ok=True"), "загружен файл раздела 15")
	change_scene_to_file("res://app/main.tscn")
	await frames(5)
	main = current_scene
	rc = main.get_node("Run")
	await pass_choices(rc)
	rc.StartNextWave()
	for i in 5:
		rc.EnemyDied.emit("skeleton_minion", Vector3(40, 0, 40))
	await frames(2)
	change_scene_to_file("res://features/hud/hud_test.tscn")
	await frames(5)
	ok(read(g_path) == g_text, "файл не изменился")

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

# Зерна главной сцены. Main._lootSeed и RunController._abilitySeed — экспортируемые поля; сигнал node_added
# приходит, когда узел входит в дерево, раньше его _Ready, поэтому зерно успевает попасть в настройку добычи
# и выбора способностей. С ним добыча раздела 15 одна и та же в каждом прогоне: редкий посох с двумя бонусами
# (при случайном зерне иногда выпадал щит той же базы, что надет, и проверка бонусов падала).
const LOOT_SEED := 11
const ABILITY_SEED := 7

# Счётчики: сколько главных сцен вошло в дерево и сколько раз зёрна поставлены. Если поле переименуют,
# проверка «in» молча не сработает, и итог раздела покажет расхождение.
var mains_added := 0
var loot_seeded := 0
var ability_seeded := 0

func seed_main(n: Node) -> void:
	if n.name == "Main":
		mains_added += 1
	if n.name == "Main" and "_lootSeed" in n:
		n.set("_lootSeed", LOOT_SEED)
		loot_seeded += 1
	elif n.name == "Run" and "_abilitySeed" in n:
		n.set("_abilitySeed", ABILITY_SEED)
		ability_seeded += 1
