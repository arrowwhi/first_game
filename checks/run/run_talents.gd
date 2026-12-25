extends SceneTree
# Дерево талантов в заходе (DESIGN.md, 6.7): временные очки поверх постоянной раскладки. Главная сцена, герой — в Session,
# заход начат из лагеря, поэтому файл сохранения есть и видно, что заход его не трогает.
#   воин     — ступень 2: очки идут от опыта до множителя ступени; сообщение о новом очке от настоящего убийства;
#              в бою и во время выбора способности тратить нельзя; в перерыве кнопка «Таланты (N)», покупка щелчком,
#              ранги «постоянные+временные», отказы; эффекты видят итоговый ранг и событие; Enter закрывает панель,
#              а волну не начинает; Esc закрывает панель, а паузу не открывает; начало волны закрывает панель;
#   конец    — после смерти героя панели и новых очков нет, профиль и файл прежние; «Начать заново» — всё с нуля;
#   маг      — стихия выбирается в панели один раз, сменить нельзя; в лагере она сохранена, временных рангов нет;
#   комнаты  — бесконечный режим (endless_stub): кнопка появляется вместе с открытыми дверями, уход в дверь с открытой
#              панелью закрывает её, в следующем перерыве очки на месте;
#   вёрстка  — холсты 1152×648 и 1152×864: панель, кнопка и сообщение внутри, подписи узлов влезают в кнопки, кнопка
#              не лежит на «Дальше», дверях и строках HUD.
# С ключом window — настоящее окно и снимки в CHECKS_TMP/run_talents/shots.
# Пробы: app/probes/TalentProbe.cs, TierProbe.cs.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono [--headless] --path . --fixed-fps 60 -s "$PWD/checks/run/run_talents.gd" -- [window]
const Mouse := preload("res://checks/common/mouse.gd")
const STEP := 350
const RUNNING := 1
const BREAK := 2
const LOST := 4
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}

var checks := 0
var failures := 0
var window := false
var shots_dir := ""
var path := ""
var drawn := false
var probe
var tiers
var session: Node
var router: Node

var sc: Node
var rc: Node
var hero: Node
var hud: Node
var loot: Node
var pause: Node
var talents: Control  # RunTalentsScreen
var view: Control     # TalentTreeView
var died_experience := 0

func _initialize() -> void:
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func same(got: Variant, want: Variant, msg: String) -> void:
	ok(got == want, "%s: %s%s" % [msg, got, "" if got == want else " (нужно %s)" % [want]])

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func pframes(n := 2) -> void:
	for i in n:
		await process_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func hover(c: Control) -> void:
	var m := InputEventMouseMotion.new()
	m.position = Mouse.to_window(root, c.get_global_rect().get_center())
	m.global_position = m.position
	Input.parse_input_event(m)
	await pframes()

func click(c: Control) -> void:
	if not root.get_visible_rect().encloses(c.get_global_rect()):
		ok(false, "%s вне окна: %s" % [c.name, c.get_global_rect()])
	await hover(c)
	for pressed in [true, false]:
		var e := InputEventMouseButton.new()
		e.button_index = MOUSE_BUTTON_LEFT
		e.pressed = pressed
		e.position = Mouse.to_window(root, c.get_global_rect().get_center())
		e.global_position = e.position
		Input.parse_input_event(e)
		await process_frame
	await pframes()

func buy(node: String) -> void:
	await click(view.NodeButton(node))

# Действие с клавиатуры: Enter (ui_accept) или Esc (pause).
func press(action: String) -> void:
	for pressed in [true, false]:
		var e := InputEventAction.new()
		e.action = action
		e.pressed = pressed
		Input.parse_input_event(e)
		await process_frame
	await pframes()

func set_canvas(big: bool) -> void:
	if window:
		DisplayServer.window_set_size(Vector2i(1280, 960) if big else Vector2i(1152, 648))
	else:
		root.size = Vector2i(1152, 864) if big else Vector2i(1152, 648)
	await pframes(4)

func shot(name: String) -> void:
	if not window:
		return
	await pframes(3)
	RenderingServer.force_draw()
	drawn = false
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn:
		print("  снимок %s устарел: окно не рисуется" % name)
	root.get_texture().get_image().save_png(shots_dir + "/" + name + ".png")
	print("  снимок ", shots_dir + "/" + name + ".png")

# ---------- Заход ----------

func bind_scene() -> void:
	sc = current_scene
	rc = sc.get_node("Run")
	hero = sc.get_node("Hero")
	hud = sc.get_node("HudRoot")
	loot = sc.get_node("LootController")
	pause = sc.get_node("PauseMenu")
	talents = hud.RunTalents
	view = talents.View
	died_experience = 0
	swings = 0
	hero.Weapon.AttackStarted.connect(func(): swings += 1)
	rc.EnemyDied.connect(func(id, _at): died_experience += loot.ExperienceFor(id))
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()

# Лагерь (пишет файл), затем заход на выбранном уровне.
func enter_run(level: String, tier: int) -> void:
	router.GoToCamp()
	await frames(6)
	ok(session.TrySelectRun(level, tier), "выбран %s, ступень %d" % [level, tier])
	router.GoToRun()
	await frames(6)
	bind_scene()

# Без «Запаса здоровья» и «Дополнительной жизни»: они сбили бы бессмертие и смерть.
func finish_choices() -> void:
	while rc.IsChoosingAbility:
		var pick: String = rc.CurrentChoice[0].Id
		for a in rc.CurrentChoice:
			if a.Id != "max_health" and a.Id != "extra_life":
				pick = a.Id
				break
		rc.ChooseAbility(pick)
		await frames(1)
	await pframes()

func alive() -> Array:
	return sc.get_node("Enemies").get_children().filter(func(e): return not e.IsDead)

func kill(e: Node) -> void:
	e.Health.TakeDamage(1000000.0)

func clear_wave() -> void:
	var guard := 0
	while rc.State == RUNNING and guard < 3600:
		for e in alive():
			kill(e)
		await physics_frame
		guard += 1
	await pframes()

# Очки захода без лишних убийств: тот же вход, что зовёт Main на смерти врага.
var swings := 0

# Щелчок ЛКМ в точке холста, мимо кнопок.
func click_at(point: Vector2) -> void:
	for pressed in [true, false]:
		var e := InputEventMouseButton.new()
		e.button_index = MOUSE_BUTTON_LEFT
		e.pressed = pressed
		e.position = Mouse.to_window(root, point)
		e.global_position = e.position
		Input.parse_input_event(e)
		await process_frame
	await pframes()

func give_points(n: int) -> void:
	rc.AddTalentExperience(n * STEP)
	await pframes()

func saved_talents() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(path))["hero"].get("talents", {})

# ---------- Вёрстка ----------

# Панель влезает в холст, подписи узлов — в свои кнопки. Пусто — да.
func panel_problems(tag: String) -> Array:
	var problems := []
	var margin: Control = talents.get_node("Window/Margin")
	var canvas := root.get_visible_rect()
	var labels := 0
	for button in view.find_children("*", "Button", true, false):
		if button.has_node("Box/Name"):
			labels += 1
			var box: Control = button.get_node("Box")
			var need_box := box.get_combined_minimum_size()
			if need_box.x > box.size.x + 0.5 or need_box.y > box.size.y + 0.5:
				problems.append("%s: подписям «%s» нужно %s, есть %s" % [tag, button.RankText, need_box, box.size])
			await hover(button)
			if margin.get_combined_minimum_size().y > canvas.size.y + 0.5:
				problems.append("%s: описание «%s» распирает панель" % [tag, button.NameText])
	var need := margin.get_combined_minimum_size()
	print("  %s: панели нужно %s, холст %s, узлов %d" % [tag, need, canvas.size, labels])
	if need.x > canvas.size.x + 0.5 or need.y > canvas.size.y + 0.5:
		problems.append("%s: нужно %s, холст %s" % [tag, need, canvas.size])
	for part in talents.get_node("Window/Margin/Content").get_children() + view.get_node("Columns").get_children() + [view.get_node("Details"), talents.CloseButton]:
		if part.visible and not canvas.encloses(part.get_global_rect()):
			problems.append("%s: %s за краем: %s" % [tag, part.name, part.get_global_rect()])
	return problems

func check_panel(tag: String) -> void:
	var problems := []
	for big in [false, true]:
		await set_canvas(big)
		problems += await panel_problems(tag)
	await set_canvas(false)
	ok(problems.is_empty(), "%s: панель влезает в холст %s" % [tag, problems])

func check_button(others: Array) -> void:
	var problems := []
	for big in [false, true]:
		await set_canvas(big)
		var rect: Rect2 = talents.OpenButton.get_global_rect()
		if not root.get_visible_rect().encloses(rect):
			problems.append("за краем: %s" % rect)
		for name in others:
			var other: Control = hud.get_node(name)
			if not other.is_visible_in_tree() or other.get_global_rect().intersects(rect):
				problems.append("%s: виден %s, %s на кнопке %s" % [name, other.is_visible_in_tree(), other.get_global_rect(), rect])
	await set_canvas(false)
	ok(problems.is_empty(), "кнопка «Таланты» внутри холста и ни на чём не лежит %s" % [problems])

# ---------- Сценарий ----------

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	RenderingServer.frame_post_draw.connect(func(): drawn = true)
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join("run_talents")
	shots_dir = dir.path_join("shots")
	DirAccess.make_dir_recursive_absolute(shots_dir)
	path = dir + "/save.json"
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	# Настоящий курсор над окном не должен вмешиваться в щелчки (см. camp/talents_camp.gd).
	if window:
		DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_MOUSE_PASSTHROUGH, true)
	await set_canvas(false)
	probe = load("res://app/probes/TalentProbe.cs").new()
	tiers = load("res://app/probes/TierProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = path
	await check_warrior()
	await check_end_and_restart()
	await check_mage()
	await check_rooms()
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	DirAccess.remove_absolute(path)
	quit(1 if failures > 0 else 0)

func check_warrior() -> void:
	print("== Воин: очки от опыта")
	session.NewGame("warrior")
	tiers.Unlock(session, 2)
	probe.LevelUp(session, 3)
	probe.Buy(session, "warrior", "bloodthirst")
	await enter_run("level_01", 2)
	var profile_before: int = tiers.TotalExperience(session)
	same(probe.DescribeRun(rc), "exp=0 free=0 branch=", "начало захода: очков нет")
	same([probe.EffectRank(rc, "bloodthirst"), probe.EffectRank(rc, "feast")], [1, 0], "эффекты видят постоянные ранги")
	await finish_choices()
	ok(rc.CanSpendTalents and talents.CanOpen and not talents.OpenButton.is_visible_in_tree(), "перерыв перед волной 1: очков нет — кнопки нет")
	rc.StartNextWave()
	await wait_until(func(): return alive().size() > 0, 600)
	kill(alive()[0])
	await pframes()
	same([probe.DescribeRun(rc), died_experience], ["exp=10 free=0 branch=", 10], "опыт одного убийства — в очки захода")
	same(tiers.TotalExperience(session) - profile_before, 15, "а в профиль — с множителем ступени 2 (×1,5)")
	ok(not talents.Toast.IsShown, "очка ещё нет — сообщения нет")
	rc.AddTalentExperience(STEP - 11 - died_experience)
	await pframes()
	ok(not talents.Toast.IsShown and probe.DescribeRun(rc) == "exp=339 free=0 branch=", "опыта почти на очко: " + probe.DescribeRun(rc))
	rc.AddTalentExperience(1)
	await wait_until(func(): return alive().size() > 0, 600)
	kill(alive()[0])
	await pframes()
	ok(talents.Toast.is_visible_in_tree() and talents.Toast.Message == "Очки талантов: +1, свободно 1",
		"350-я единица опыта с убийства: «%s»" % talents.Toast.Message)
	ok(root.get_visible_rect().encloses(talents.Toast.get_global_rect())
		and talents.Toast.get_global_rect().position.y >= hud.get_node("%LootToast").get_global_rect().end.y,
		"сообщение внутри холста и ниже сообщения о добыче любой ширины: %s" % talents.Toast.get_global_rect())
	await shot("warrior_toast")
	ok(not rc.CanSpendTalents and not talents.Open() and not talents.OpenButton.visible and not rc.TryBuyTalent("bloodthirst"), "в бою очко не потратить")

	print("== Воин: трата в перерыве")
	await clear_wave()
	ok(rc.State == BREAK and rc.IsChoosingAbility and not talents.OpenButton.visible and not talents.Open()
		and not rc.TryBuyTalent("bloodthirst"), "идёт выбор способности: таланты ждут")
	await finish_choices()
	ok(talents.OpenButton.is_visible_in_tree() and talents.OpenButton.text == "Таланты (1)", "после выбора — кнопка «%s»" % talents.OpenButton.text)
	await check_button(["%IntermissionPanel", "%AbilitySlotsBar", "%WeaponSlotsBar"])
	await shot("warrior_button")
	await give_points(5)
	same(talents.OpenButton.text, "Таланты (6)", "число на кнопке растёт сразу")
	var permanent: String = probe.DescribeCurrent(session)
	probe.WatchRanks(rc)
	await click_at(Vector2(300, 300))
	ok(swings == 1, "контроль: щелчок по полю без панели даёт взмах (%d)" % swings)
	await wait_until(func(): return not hero.Weapon.IsBusy, 120)
	swings = 0
	await click(talents.OpenButton)
	ok(talents.IsOpen and talents.FreeText == "Очки захода: 6" and talents.ProgressText.begins_with("Вложено за заход: 0 из 6"),
		"щелчок открыл панель: «%s», «%s»" % [talents.FreeText, talents.ProgressText])
	same(Array(view.ColumnIds), ["warrior_blood", "warrior_rage", "warrior_sweep"], "три ветки воина")
	same([view.NodeButton("bloodthirst").RankText, view.BranchTitle("warrior_blood")], ["1 / 3 · цена 1", "Кровь: 1 из 10"], "до трат — постоянные ранги")
	await buy("bloodthirst")
	same(probe.DescribeRun(rc).split(" ", true, 1)[1], "free=5 branch= bloodthirst=1+1", "куплен временный ранг")
	same([view.NodeButton("bloodthirst").RankText, view.BranchTitle("warrior_blood")], ["1+1 / 3 · цена 1", "Кровь: 2 из 10"], "ранг на кнопке — постоянный+временный")
	ok(view.DetailsText.contains("Ранг 2 из 3 (временных 1)"), "и в описании: " + view.DetailsText.replace("\n", " | "))
	same([probe.EffectRank(rc, "bloodthirst"), probe.RankLog], [2, "bloodthirst=2"], "эффекты: итоговый ранг и событие")
	await buy("blood_shield")
	ok(view.DetailsStatus == "Закрыт: сначала возьмите «Пир» или «Густая кровь».", "отказ: " + view.DetailsStatus)
	await buy("bloodthirst")
	same(view.NodeButton("bloodthirst").RankText, "1+2 / 3 · взят", "взят полностью")
	for point in [Vector2(300, 300), Vector2(8, 640), Vector2(700, 60), Vector2(1000, 500)]:
		await click_at(point)
	ok(talents.IsOpen and swings == 0, "щелчки по панели и её фону не дают взмаха (%d)" % swings)
	await buy("bloodthirst")
	same(view.DetailsStatus, "Взят полностью.", "сверх предела не купить")
	await buy("feast")
	await buy("blood_shield")
	same(view.DetailsStatus, "Не хватает очков: цена 3, свободно 2.", "условия ключевого узла — по сумме очков, а платят временные")
	await check_panel("воин")
	await hover(view.NodeButton("blood_shield"))
	await shot("warrior_panel")
	await buy("circular_strike")
	await buy("circular_strike")
	same(probe.DescribeRun(rc).split(" ", true, 1)[1], "free=0 branch= bloodthirst=1+2 circular_strike=0+2 feast=0+1", "все очки вложены")
	same(probe.RankLog, "bloodthirst=2 bloodthirst=3 feast=1 circular_strike=1 circular_strike=2", "событие — на каждую покупку, отказы молчат")
	ok(talents.IsOpen, "очки кончились — панель открыта, пока игрок её не закроет")
	var note: Label = talents.get_node("Window/Margin/Content/EffectsNote")
	ok(not note.visible, "воин: таланты действуют, пометки нет")

	print("== Клавиши и конец перерыва")
	await press("ui_accept")
	ok(not talents.IsOpen and rc.State == BREAK and root.gui_get_focus_owner() == hud.get_node("%NextWaveButton"),
		"Enter закрыл панель, волна не началась, фокус снова у «Дальше»")
	ok(not talents.OpenButton.visible, "свободных очков нет — кнопки нет")
	await give_points(1)
	await click(talents.OpenButton)
	# Настоящие клавиши: событие действия (InputEventAction) фокус не двигает.
	var strayed := []
	for code in [KEY_TAB, KEY_DOWN, KEY_LEFT, KEY_UP, KEY_RIGHT]:
		for pressed in [true, false]:
			var e := InputEventKey.new()
			e.keycode = code
			e.physical_keycode = code
			e.pressed = pressed
			Input.parse_input_event(e)
			await process_frame
		if root.gui_get_focus_owner() != talents.CloseButton:
			strayed.append("%s → %s" % [OS.get_keycode_string(code), root.gui_get_focus_owner()])
			talents.CloseButton.grab_focus()
	ok(strayed.is_empty(), "Tab и стрелки не уводят фокус на кнопки под панелью %s" % [strayed])
	await press("pause")
	ok(not talents.IsOpen and not pause.IsOpen and not paused, "Esc закрыл панель, паузу не открыл")
	await press("pause")
	ok(pause.IsOpen, "следующий Esc — пауза")
	pause.Close()
	await pframes()
	await click(talents.OpenButton)
	rc.StartNextWave()
	await pframes()
	ok(rc.State == RUNNING and not talents.IsOpen and not talents.OpenButton.visible and not rc.TryBuyTalent("circular_strike"),
		"волна началась: панель закрыта, покупки нет")
	same(probe.DescribeCurrent(session), permanent, "постоянная раскладка не изменилась")

func check_end_and_restart() -> void:
	print("== Конец захода и перезапуск")
	await clear_wave()
	await finish_choices()
	await click(talents.OpenButton)
	ok(talents.IsOpen, "панель открыта в перерыве")
	var before: String = probe.DescribeRun(rc)
	var permanent: String = probe.DescribeCurrent(session)
	var file := FileAccess.get_file_as_string(path)
	hero.Health.TakeDamage(1e9)
	await wait_until(func(): return rc.State == LOST, 60)
	await pframes()
	ok(rc.State == LOST and not talents.IsOpen and not talents.OpenButton.visible and hud.get_node("%OutcomePanel").visible, "поражение закрыло панель")
	await give_points(3)
	same(probe.DescribeRun(rc), before, "после исхода очков больше не дают")
	ok(not rc.CanSpendTalents and not rc.TryBuyTalent("thick_blood") and not rc.ChooseTalentBranch("mage_fire")
		and probe.DescribeRun(rc) == before, "после исхода контроллер покупку и выбор стихии отклоняет")
	await click(hud.get_node("%RestartButton"))
	await frames(8)
	bind_scene()
	same(probe.DescribeRun(rc), "exp=0 free=0 branch=", "«Начать заново»: временное сгорело")
	same([probe.EffectRank(rc, "bloodthirst"), probe.EffectRank(rc, "feast")], [1, 0], "остались постоянные ранги")
	same(probe.DescribeCurrent(session), permanent, "раскладка профиля прежняя")
	ok(FileAccess.get_file_as_string(path) == file and file.contains("bloodthirst"), "файл сохранения заход не трогал")
	router.GoToCamp()
	await frames(8)
	same(saved_talents(), {"warrior": {"ranks": {"bloodthirst": 1.0}}}, "лагерь записал только постоянное")

func check_mage() -> void:
	print("== Маг: стихия в заходе")
	session.NewGame("mage")
	await enter_run("level_01", 1)
	await finish_choices()
	ok(rc.CanSpendTalents, "перерыв: тратить можно")
	await give_points(4)
	await click(talents.OpenButton)
	same(Array(view.ColumnIds), ["", "mage_sorcerer", "mage_overload"], "стихия не выбрана: на её месте выбор")
	ok(view.ChoicePanel.MessageText.contains("только в лагере"), view.ChoicePanel.MessageText)
	var note: Label = talents.get_node("Window/Margin/Content/EffectsNote")
	ok(note.is_visible_in_tree() and note.text.contains("пока не действуют"), "у мага узлы без эффектов — пометка: " + note.text)
	await buy("recoil")
	same(probe.DescribeRun(rc), "exp=1400 free=3 branch= recoil=0+1", "общая ветка открыта и до выбора")
	await hover(view.ChoicePanel.BranchButton("mage_fire"))
	await check_panel("маг, выбор стихии")
	await hover(view.ChoicePanel.BranchButton("mage_fire"))
	await shot("mage_choice")
	await click(view.ChoicePanel.BranchButton("mage_ice"))
	same([Array(view.ColumnIds), view.ChoicePanel == null], [["mage_ice", "mage_sorcerer", "mage_overload"], true], "выбран лёд, выбора больше нет")
	ok(not rc.ChooseTalentBranch("mage_fire") and not rc.ChooseTalentBranch("mage_ice"), "сменить стихию в заходе нельзя")
	await buy("frost")
	await buy("brittleness")
	same(probe.DescribeRun(rc), "exp=1400 free=0 branch=mage_ice brittleness=0+1 frost=0+1 recoil=0+1", "куплены узлы льда")
	await check_panel("маг, лёд")
	await hover(view.NodeButton("deep_freeze"))
	await shot("mage_ice")
	same(saved_talents(), {}, "файл заход не трогал: стихии в нём ещё нет")
	await click(talents.CloseButton)
	ok(not talents.IsOpen, "«Готово» закрывает щелчком")
	router.GoToCamp()
	await frames(8)
	same(saved_talents(), {"mage": {"branch": "mage_ice", "ranks": {}}}, "лагерь сохранил стихию, временных рангов нет")
	var tab: Control = current_scene.get_node("Layout/Tabs/TalentsScreen")
	same([tab.View.ColumnIds[0], tab.View.NodeButton("frost").RankText], ["mage_ice", "0 / 1 · цена 2"], "и вкладка лагеря её показывает")

func check_rooms() -> void:
	print("== Бесконечный режим")
	await enter_run("endless_stub", 1)
	var flow: Node = rc.get_node("RoomFlow")
	await finish_choices()
	await wait_until(func(): return rc.State == RUNNING, 60)
	await give_points(2)
	await clear_wave()
	ok(rc.IsChoosingAbility and not talents.OpenButton.visible, "комната зачищена, идёт выбор способности: кнопки нет")
	await finish_choices()
	await wait_until(func(): return flow.CurrentRoom.ExitsOpen, 60)
	await pframes()
	ok(hud.DoorsHintVisible and talents.OpenButton.is_visible_in_tree(), "двери открыты — и кнопка «%s»" % talents.OpenButton.text)
	await check_button(["%DoorsHint", "%AbilitySlotsBar", "%WeaponSlotsBar"])
	await shot("rooms_button")
	await click(talents.OpenButton)
	await buy("frost")
	ok(probe.DescribeRun(rc).ends_with(" branch=mage_ice frost=0+1"), "куплено между комнатами: " + probe.DescribeRun(rc))
	var side: int = [1, 2, 4].filter(func(s): return flow.CurrentRoom.GetDoor(s).StateId == 2)[0]
	var door: Vector3 = flow.CurrentRoom.GetDoor(side).global_position
	hero.global_position = Vector3(door.x, 0, door.z) + INWARD[side]
	await wait_until(func(): return flow.IsTransitioning, 60)
	await pframes(1)
	ok(flow.IsTransitioning and not talents.IsOpen and not talents.Open(), "герой ушёл в дверь: панель закрылась и не открывается")
	await give_points(1)
	var in_door: String = probe.DescribeRun(rc)
	ok(not rc.CanSpendTalents and not rc.TryBuyTalent("brittleness") and probe.DescribeRun(rc) == in_door,
		"и контроллер покупку в переходе отклоняет: " + in_door)
	await wait_until(func(): return flow.Depth == 2 and rc.State == RUNNING, 240)
	await give_points(1)
	await clear_wave()
	await finish_choices()
	await wait_until(func(): return flow.CurrentRoom.ExitsOpen, 60)
	await pframes()
	ok(flow.Depth == 2 and talents.OpenButton.is_visible_in_tree() and probe.DescribeRun(rc).contains(" frost=0+1"), "в комнате 2 таланты на месте: " + probe.DescribeRun(rc))
