extends SceneTree
# Проверка шага 11 «именные предметы» на живой игре.
# Запуск из корня репозитория: godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> -- --mode=<one|zero|data> [--shots=<папка>]
#   one  — шанс именного у босса подменён на 1: босс в заходе роняет именной; подбор, HUD, рюкзак, лагерь (ячейка,
#          подсказка, сравнение), надеть, бонусы в следующем заходе, запись и чтение временного файла, «Продолжить».
#   zero — шанс подменён на 0: 300 смертей босса в песочнице, именного нет ни разу.
#   data — шанс из данных (boss.tres): 2000 смертей в песочнице, доля именных около шанса, обычный предмет всегда.
# Проба: app/probes/NamedItemProbe.cs. Настоящий user://save.json не трогается: путь Session подменён.

const ClassList := preload("res://checks/common/class_list.gd")
var base_dir := checks_tmp("named")
const SANDBOX := "res://features/items/pickups/pickup_sandbox.tscn"
const ITEM := 5
const COIN := 1
var failures := 0
var checks := 0
var shots_dir := ""
var mode := "one"
var session
var router
var probe
var db: Resource
var map: Resource
var boss_table: Resource

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
		if arg.begins_with("--mode="):
			mode = arg.substr(7)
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

func physics(n: int) -> void:
	for i in n:
		await physics_frame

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

func read(path: String) -> String:
	return FileAccess.get_file_as_string(path)

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

func describe_file(path: String) -> String:
	var s = load("res://app/Session.cs").new()
	s.SavePath = path
	s.Setup(load("res://data/progression/profile_rules.tres"), db)
	s.name = "FileProbeSession"
	root.add_child(s)
	var d: String = probe.Describe(s)
	root.remove_child(s)
	s.free()
	return d

func pass_choices(rc: Node) -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)

func run() -> void:
	root.size = Vector2i(1152, 648)
	await process_frame
	db = load("res://data/items/item_database.tres")
	map = load("res://data/loot/loot_map.tres")
	boss_table = load("res://data/loot/boss.tres")
	probe = load("res://app/probes/NamedItemProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)
	var data_chance: float = boss_table.NamedChance
	print("== режим %s, шанс именного у босса в данных %s" % [mode, data_chance])
	ok(is_equal_approx(data_chance, 0.1), "в boss.tres шанс именного 0,1")
	ok(load("res://data/loot/common_enemy.tres").NamedChance == 0.0 and load("res://data/loot/elite_enemy.tres").NamedChance == 0.0,
		"у обычного и усиленного шанс именного 0")
	if mode == "one":
		boss_table.NamedChance = 1.0
		ok(is_equal_approx(probe.SpecNamedChance(map, "skeleton_boss"), 1.0), "подмена в памяти: запись карты добычи босса с шансом 1")
		await scenario_one()
	elif mode == "zero":
		boss_table.NamedChance = 0.0
		ok(probe.SpecNamedChance(map, "skeleton_boss") == 0.0, "подмена в памяти: шанс 0")
		await sandbox_rolls(300, 0.0)
	else:
		ok(is_equal_approx(probe.SpecNamedChance(map, "skeleton_boss"), 0.1), "шанс из данных 0,1")
		await sandbox_rolls(2000, 0.1)
	print("== Итог")
	ok(FileAccess.file_exists(user_save) == user_save_existed, "настоящий user://save.json не создан и не удалён")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	await frames(5)
	quit(1 if failures > 0 else 0)

func sandbox_rolls(n: int, chance: float) -> void:
	session.SavePath = fresh_dir(mode) + "/save.json"
	print("== песочница: %d смертей босса" % n)
	root.size = Vector2i(1152, 648)
	var scene: Node = load(SANDBOX).instantiate()
	root.add_child(scene)
	current_scene = scene
	await frames(3)
	var loot: Node = scene.get_node("LootController")
	var hero: Node3D = scene.get_node("Hero")
	loot.Setup(hero, hero.Health, hero.Stats, scene.get_node("Pickups"), db, map, 3, 777, 100000)
	var far: Vector3 = hero.global_position + Vector3(12, 0, 0)
	var named := 0
	var ordinary_missing := 0
	var level_ok := true
	var ids := {}
	for i in n:
		loot.DropFor("skeleton_boss", far)
		await physics(1)
		var plain := 0
		for p in loot.GetPickups():
			if p.Kind != ITEM: continue
			if p.ItemNamedId != "":
				named += 1
				ids[p.ItemNamedId] = ids.get(p.ItemNamedId, 0) + 1
			else:
				plain += 1
		if plain != 1: ordinary_missing += 1
		loot.ClearArena()
		await physics(1)
	print("  именных %d из %d (%.1f%%), по Id %s" % [named, n, 100.0 * named / n, ids])
	ok(ordinary_missing == 0, "обычный предмет падает в каждой смерти (без него %d)" % ordinary_missing)
	if chance == 0.0:
		ok(named == 0, "при шансе 0 именной не выпал ни разу")
	else:
		ok(absf(float(named) / n - chance) < 0.03, "доля именных %.3f около шанса %.2f" % [float(named) / n, chance])
		ok(ids.size() >= 4, "выпадают разные именные: %d из 6" % ids.size())

func scenario_one() -> void:
	var dir := fresh_dir("one")
	var path := dir + "/save.json"
	session.SavePath = path
	ok(probe.DoLoad(session).begins_with("ok=False missing=True"), "временного файла нет")
	session.NewGame("warrior")  # воин: класс по умолчанию
	var menu: Node = await go(router.GoToMainMenu)
	menu.get_node("Center/Box/Buttons/NewGame").pressed.emit()
	# Шаг 13: «Новая игра» открывает выбор класса; сценарий начинает воином.
	ok(menu.IsClassChoiceVisible, "показан выбор класса")
	var camp: Node = await go(menu.ClassButton("warrior").pressed.emit)
	ok(camp.name == "CampScreen", "новая игра → воин → лагерь")
	ok(probe.ShopNamedCount(session) == 0 and probe.ShopCount(session) > 0, "в ассортименте магазина именных нет (%d товаров)" % probe.ShopCount(session))

	print("== заход: босс роняет именной")
	var main: Node = await go(camp.get_node("Layout/TopBar/Row/Run").pressed.emit)
	ok(main.name == "Main", "заход начат")
	var rc: Node = main.get_node("Run")
	await pass_choices(rc)
	rc.StartNextWave()
	await frames(2)
	main.get_node("Enemies").process_mode = Node.PROCESS_MODE_DISABLED
	var hero: Node3D = main.get_node("Hero")
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	var loot: Node = main.get_node("LootController")
	var hud: Node = main.get_node("HudRoot")
	var boss = load("res://features/enemies/boss/skeleton_boss.tscn").instantiate()
	boss.Setup(hero)
	main.get_node("Enemies").add_child(boss)
	boss.global_position = hero.global_position + Vector3(14, 0, 0)
	rc.get_node("WaveSpawner").emit_signal("EnemySpawned", boss)
	await physics(10)
	var before := {}
	for p in loot.GetPickups(): before[p.get_instance_id()] = true
	boss.Health.TakeDamage(10000000.0)
	await physics(3)
	var named_pickup = null
	var plain_items := 0
	for p in loot.GetPickups():
		if before.has(p.get_instance_id()) or p.Kind != ITEM: continue
		if p.ItemNamedId != "": named_pickup = p
		else: plain_items += 1
	ok(named_pickup != null, "с босса упал именной: %s" % (named_pickup.ItemNamedId if named_pickup else "нет"))
	ok(plain_items == 1, "и обычный предмет тоже (%d)" % plain_items)
	if named_pickup == null:
		return
	var named_id: String = named_pickup.ItemNamedId
	var display: String = probe.NamedDisplayName(db, named_id)
	ok(named_pickup.Variant == 4, "луч именного — свой материал (вариант %d)" % named_pickup.Variant)
	ok(named_pickup.ItemRarity == 4, "редкость именного — эпический (%d)" % named_pickup.ItemRarity)
	named_pickup.global_position = Vector3(hero.global_position.x, 0.0, hero.global_position.z)
	await physics(4)
	ok(Array(loot.GetRunItemNamedIds()).has(named_id), "именной подобран: %s" % [loot.GetRunItemNamedIds()])
	var toast: Node = hud.find_child("LootToast", true, false)
	ok(toast.IsShown and toast.Message == "Подобран: %s (Именной)" % display, "HUD: «%s»" % toast.Message)
	await shot("01_hud_named_toast")
	rc.RunWon.emit()
	await frames(3)
	camp = await go(hud.get_node("%CampButton").pressed.emit)
	ok(camp.name == "CampScreen", "победа → лагерь")

	print("== лагерь: рюкзак, ячейка, подсказка")
	var idx: int = probe.BagIndexOfNamed(session)
	ok(idx >= 0 and probe.BagNamedId(session, idx) == named_id, "именной в рюкзаке профиля: " + (probe.BagItem(session, idx) if idx >= 0 else "нет"))
	ok(read(path).contains("\"namedId\": \"%s\"" % named_id), "в файле сохранения есть namedId")
	ok(read(path).count("namedId") == 1, "namedId записан только у именного (%d)" % read(path).count("namedId"))
	ok(describe_file(path) == probe.Describe(session), "файл = профиль в памяти")
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	var cell = inv.CellAt(Vector2i(1, idx))
	var named_color: Color = cell.get_theme_color("named", "ItemColors")
	ok(cell.HasItem and cell.BorderColor.is_equal_approx(named_color), "рамка ячейки цвета «именной»: %s (тема %s)" % [cell.BorderColor, named_color])
	ok(not named_color.is_equal_approx(cell.get_theme_color("epic", "ItemColors")), "цвет «именной» отличается от эпического")
	inv.ShowTooltipFor(Vector2i(1, idx))
	await frames(2)
	var tip: Node = inv.get_node("Tooltip")
	ok(tip.visible, "подсказка открыта")
	ok(tip.get_node("Box/Name").text == display, "название в подсказке: «%s»" % tip.get_node("Box/Name").text)
	ok(tip.get_node("Box/Name").get_theme_color("font_color").is_equal_approx(named_color), "название цвета «именной»")
	ok(tip.get_node("Box/Named").visible and tip.get_node("Box/Named").text == "Именной", "строка «Именной» под редкостью")
	ok(tip.get_node("Box/Info").text.contains("Эпический"), "редкость в строке: «%s»" % tip.get_node("Box/Info").text)
	ok(tip.get_node("Box/Compare").visible, "сравнение с надетым показано: «%s»" % tip.get_node("Box/Compare/CompareTitle").text)
	var affix_rows: int = tip.get_node("Box/Affixes").get_child_count()
	print("  INFO бонусов в подсказке %d, %s" % [affix_rows, probe.BagItem(session, idx)])
	await shot("02_camp_named_tooltip")
	# Обычная ячейка: строки «Именной» нет.
	inv.ShowTooltipFor(Vector2i(0, 1))
	await frames(2)
	ok(not tip.get_node("Box/Named").visible, "у обычного предмета строки «Именной» нет")
	tip.hide()

	print("== надеть именной")
	# Шаг 13: какой именной выпадет, случайно, а лук и посох воину не надеть. Тогда герой сначала меняет класс
	# в лагере на класс именного (подтверждение смены); проверка одна при любом исходе.
	var named_class: String = probe.BagItemClass(session, idx)
	if named_class != "" and named_class != probe.ProfileClass(session):
		var class_index: int = ClassList.index_of(camp.ClassSelect, named_class)
		camp.ClassSelect.select(class_index)
		camp.ClassSelect.item_selected.emit(class_index)
		camp.ClassConfirmButton.pressed.emit()
		await frames(2)
	ok(named_class == "" or probe.ProfileClass(session) == named_class, "класс героя подходит именному (класс именного %s, героя %s)" % [named_class, probe.ProfileClass(session)])
	idx = probe.BagIndexOfNamed(session)
	cell = inv.CellAt(Vector2i(1, idx))
	var before_stats := {}
	for id in [1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21]:
		before_stats[id] = probe.ProfileStat(session, id)
	cell.DoubleClicked.emit(Vector2i(1, idx))
	await frames(2)
	var slot: int = probe.EquippedNamedSlot(session, named_id)
	ok(slot > 0, "именной надет: место %d, %s" % [slot, probe.EquippedItem(session, slot)])
	ok(inv.CellAt(Vector2i(0, slot)).BorderColor.is_equal_approx(named_color), "ячейка снаряжения цвета «именной»")
	ok(describe_file(path) == probe.Describe(session), "надевание сохранено в файл")
	var stats: Array = probe.AffixStats(session, slot)
	await shot("03_camp_named_equipped")

	print("== следующий заход: бонусы именного у героя")
	main = await go(camp.get_node("Layout/TopBar/Row/Run").pressed.emit)
	rc = main.get_node("Run")
	await pass_choices(rc)
	rc.StartNextWave()
	await frames(2)
	hero = main.get_node("Hero")
	ok(probe.StatsDiff(hero, session) == "", "характеристики героя = профиля: " + probe.StatsDiff(hero, session))
	# Одна проверка на все бонусы: какой именной выпадет, случайно, а число проверок от этого не зависит.
	var bonus_line := []
	var bonuses_ok: bool = stats.size() > 0
	for id in stats:
		bonus_line.append("стат %d: %s, до надевания %s" % [id, hero.Stats.GetStat(id), before_stats[id]])
		bonuses_ok = bonuses_ok and not is_equal_approx(hero.Stats.GetStat(id), before_stats[id])
	ok(bonuses_ok, "бонусы именного у героя изменились после надевания: %s" % [bonus_line])
	camp = await go(router.GoToCamp)

	print("== перезапуск: файл читается заново, «Продолжить»")
	var saved_desc: String = probe.Describe(session)
	menu = await go(router.GoToMainMenu)
	session.NewGame("warrior")  # воин: класс по умолчанию
	ok(probe.Describe(session) != saved_desc, "профиль в памяти затёрт")
	var load_result: String = probe.DoLoad(session)
	ok(load_result.begins_with("ok=True") and load_result.contains("warnings=0"), "файл загружен без предупреждений: " + load_result)
	ok(probe.Describe(session) == saved_desc, "именной на месте после загрузки: " + probe.EquippedItem(session, slot))
	camp = await go(menu.get_node("Center/Box/Buttons/Continue").pressed.emit)
	ok(camp.name == "CampScreen" and probe.EquippedNamedSlot(session, named_id) == slot, "«Продолжить» → лагерь, именной надет")
	menu = await go(router.GoToMainMenu)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
