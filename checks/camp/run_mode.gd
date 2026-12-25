extends SceneTree
# Шаг 14, лагерь: выбор режима захода и рекорд бесконечного режима (DESIGN.md, 3.1).
#   1. Первый вход в лагерь: выбран режим «Бесконечные комнаты», в Session — уровень endless, ступень 1; списка
#      ступеней не видно, на его месте «Рекорд: 0 комнат»; строка подсказки — о бесконечном режиме, без ступеней.
#      Верхняя строка влезает в холст 1152: её минимальная ширина и все её кнопки и списки — внутри холста.
#   2. Бесконечный заход (по умолчанию, кнопкой «В заход»): уровень endless, две комнаты зачищены, герой гибнет;
#      RunWon не приходит.
#   3. Возврат в лагерь: режим тот же, «Рекорд: 2 комнаты» (то же число, что «Рекорд: 2» в HUD захода), в файле
#      сохранения endlessBest = 2; ступени арены не открылись (в профиле, на диске и в списке одна ступень).
#   4. Формы числа в рекорде: файл с другим рекордом загружается заново (новый профиль — снова бесконечный режим).
#   5. «Арена»: список ступеней виден, рекорд скрыт, подсказка о ступенях арены, строка влезает; выбранная ступень
#      идёт в заход на арене, как раньше; возврат в лагерь сохраняет режим и ступень.
#   6. Бесконечный режим и обратно: заход идёт на endless, режим переживает возврат, ступень арены помнится;
#      скрытый список ступеней выбор не меняет.
# Число проверок не зависит от случая (стороны выходов, состав комнат). С ключом window — снимки обоих режимов
# при 1152×648 и в окне 1920×1080 в CHECKS_TMP/run_mode/shots.
# Пробы: app/probes/CampProbe.cs, TierProbe.cs, EndlessProbe.cs.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono [--headless] --path . --fixed-fps 60 -s "$PWD/checks/camp/run_mode.gd" -- [window]

const ENDLESS := 0
const ARENA := 1
const ARENA_LEVEL := "level_01"
const ENDLESS_LEVEL := "endless"
const ROW := "Layout/TopBar/Row"
# Узлы верхней строки, которые должны целиком быть на холсте (видимые в текущем режиме).
const ROW_CONTROLS := ["ClassSelect", "ModeSelect", "TierSelect", "Record", "Run", "Settings", "Menu"]
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}

var checks := 0
var failures := 0
var window := false
var dir := ""
var shots_dir := ""
var session: Node
var router: Node
var camp_probe: RefCounted
var tier_probe: RefCounted
var endless_probe: RefCounted
var rules: Resource
var db: Resource
var run_won := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond: print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

# Временная папка прогона: CHECKS_TMP от раннера, иначе подпапка системной временной папки.
func checks_tmp(sub: String) -> String:
	var d := OS.get_environment("CHECKS_TMP")
	if d == "":
		d = OS.get_cache_dir().path_join("game_checks")
	d = d.path_join(sub)
	DirAccess.make_dir_recursive_absolute(d)
	return d

func frames(n: int) -> void:
	for i in n: await process_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

func save_path() -> String:
	return dir.path_join("save.json")

func read(path: String) -> String:
	return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

func write(path: String, text: String) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(text)
	f.close()

# Рекорд в файле сохранения; −1 — файла или поля нет.
func file_best() -> int:
	var data = JSON.parse_string(read(save_path()))
	if data is Dictionary and data.has("endlessBest"):
		return int(data["endlessBest"])
	return -1

# Высшая открытая ступень арены в файле: отдельный экземпляр Session на тот же файл, как после перезапуска игры.
func file_highest() -> int:
	var s = load("res://app/Session.cs").new()
	s.SavePath = save_path()
	s.Setup(rules, db)
	s.name = "FileProbeSession"
	root.add_child(s)
	var highest: int = tier_probe.Highest(s)
	root.remove_child(s)
	s.free()
	return highest

var drawn := false
func _on_drawn() -> void:
	drawn = true

func shot(name: String) -> void:
	if not window: return
	drawn = false
	if not RenderingServer.frame_post_draw.is_connected(_on_drawn):
		RenderingServer.frame_post_draw.connect(_on_drawn)
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn: print("  снимок %s устарел: окно не рисуется" % name)
	DirAccess.make_dir_recursive_absolute(shots_dir)
	root.get_texture().get_image().save_png(shots_dir + "/" + name + ".png")
	print("  снимок ", shots_dir + "/" + name + ".png")

# Холст нужного размера: без окна — root.size, с окном — размер окна.
func set_canvas(size: Vector2i) -> void:
	if window:
		DisplayServer.window_set_size(size)
	else:
		root.size = size
	await frames(3)

func pick_mode(camp: Node, mode: int) -> void:
	var select: OptionButton = camp.ModeSelect
	var index := select.get_item_index(mode)
	select.select(index)
	select.item_selected.emit(index)
	await frames(2)

func pick_tier(camp: Node, tier: int) -> void:
	var select: OptionButton = camp.get_node(ROW + "/TierSelect")
	var index := select.get_item_index(tier)
	select.select(index)
	select.item_selected.emit(index)
	await frames(1)

# Что в верхней строке не влезает в холст: минимальная ширина строки с полями TopBar (16 + 16) и видимые узлы.
# Пустой список — всё влезает.
func row_problems(camp: Node) -> Array:
	var problems := []
	var view: Rect2 = root.get_visible_rect()
	var row: Control = camp.get_node(ROW)
	var need: float = row.get_combined_minimum_size().x + 32.0
	var widths := []
	for c in row.get_children():
		if c.visible:
			widths.append("%s %.0f" % [c.name, c.get_combined_minimum_size().x])
	print("  верхняя строка при %s: минимум %.0f (%s)" % [view.size, need, ", ".join(widths)])
	if need > view.size.x + 0.5:
		problems.append("минимум строки %.0f шире холста %.0f" % [need, view.size.x])
	for name in ROW_CONTROLS:
		var c: Control = row.get_node(name)
		if c.visible and not view.encloses(c.get_global_rect()):
			problems.append("%s за краем: %s" % [name, c.get_global_rect()])
	return problems

# ---------- Заход ----------

func alive_enemies(sc: Node) -> Array:
	var res := []
	for e in sc.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

# Без «Запаса здоровья» (пересчёт максимума снимает бессмертие) и «Дополнительной жизни» (перехватывает смерть).
func bot_pick(rc: Node) -> String:
	for a in rc.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life" and a.Id != "heal":
			return a.Id
	return rc.CurrentChoice[0].Id

func finish_choices(rc: Node) -> void:
	var guard := 0
	while rc.IsChoosingAbility and guard < 10:
		rc.ChooseAbility(bot_pick(rc))
		await frames(1)
		guard += 1

func clear_room(sc: Node, rc: Node) -> void:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive_enemies(sc):
			e.get_node("HealthComponent").TakeDamage(1000000.0)
		await physics_frame
		guard += 1

func on_won() -> void:
	run_won += 1

# Бесконечный заход из лагеря: две комнаты, затем смерть героя. Возвращает число зачищенных комнат.
func endless_run(main: Node) -> int:
	var rc: Node = main.get_node("Run")
	var flow: Node = rc.get_node("RoomFlow")
	var hero: Node = main.get_node("Hero")
	rc.RunWon.connect(on_won)
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	await finish_choices(rc)
	await wait_until(func(): return rc.State == 1, 600)
	await clear_room(main, rc)
	await finish_choices(rc)
	await wait_until(func(): return flow.OpenExits.size() > 0, 600)
	var exits: Array = flow.OpenExits
	if exits.size() > 0:
		var side: int = flow.CurrentRoom.Exits[0]
		var door: Node3D = flow.CurrentRoom.GetDoor(side)
		hero.global_position = Vector3(door.global_position.x, 0.0, door.global_position.z) + INWARD[side] * 1.0
	# Переход идёт с затемнением (~0,7 с) и ждёт навигацию новой комнаты: ждём событие с запасом в 10 с.
	await wait_until(func(): return flow.Depth == 2 and rc.State == 1, 600)
	await clear_room(main, rc)
	var cleared: int = flow.RoomsCleared
	await finish_choices(rc)
	hero.Health.TakeDamage(100000000.0)
	await wait_until(func(): return rc.State == 4, 300)
	await frames(3)
	return cleared

# ---------- Сценарий ----------

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	dir = checks_tmp("run_mode")
	shots_dir = dir.path_join("shots")
	if FileAccess.file_exists(save_path()):
		DirAccess.remove_absolute(save_path())
	await set_canvas(Vector2i(1152, 648))
	rules = load("res://data/progression/profile_rules.tres")
	db = load("res://data/items/item_database.tres")
	camp_probe = load("res://app/probes/CampProbe.cs").new()
	tier_probe = load("res://app/probes/TierProbe.cs").new()
	endless_probe = load("res://app/probes/EndlessProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = save_path()
	session.NewGame(1)  # воин

	print("== 1. Первый вход: бесконечный режим по умолчанию")
	var camp: Node = await go(router.GoToCamp)
	ok(camp.name == "CampScreen", "лагерь открыт")
	var modes: OptionButton = camp.ModeSelect
	ok(modes.item_count == 2 and modes.get_item_text(modes.get_item_index(ENDLESS)) == "Бесконечные комнаты"
		and modes.get_item_text(modes.get_item_index(ARENA)) == "Арена: 10 волн",
		"режимы: «%s», «%s»" % [modes.get_item_text(0), modes.get_item_text(1)])
	ok(camp.SelectedMode == ENDLESS and session.SelectedLevelId == ENDLESS_LEVEL and session.SelectedTier == 1,
		"выбран бесконечный режим: уровень %s, ступень %d" % [session.SelectedLevelId, session.SelectedTier])
	ok(not camp.IsTierSelectVisible and camp.RecordText == "Рекорд: 0 комнат",
		"ступеней не видно, рекорд «%s»" % camp.RecordText)
	var hint: String = camp.HintsText
	ok(hint.contains("В бесконечном режиме враги сильнее") and not hint.contains("ступен"),
		"подсказка о бесконечном режиме без ступеней: %s" % hint.replace("\n", " | "))
	var problems: Array = row_problems(camp)
	ok(problems.is_empty(), "бесконечный режим: верхняя строка влезает в 1152 %s" % [problems])
	await shot("camp_endless_1152")

	print("== 2. Бесконечный заход")
	var main: Node = await go(camp.get_node(ROW + "/Run").pressed.emit)
	var rc: Node = main.get_node("Run")
	ok(main.name == "Main" and rc.Level.Id == ENDLESS_LEVEL and rc.IsEndless, "заход: уровень %s, бесконечный" % rc.Level.Id)
	var cleared := await endless_run(main)
	ok(cleared == 2 and rc.State == 4 and run_won == 0, "зачищено комнат %d, герой погиб (State %d), RunWon %d" % [cleared, rc.State, run_won])
	ok(endless_probe.EndlessBest(session) == 2, "рекорд в профиле: %d" % endless_probe.EndlessBest(session))
	var hud: Node = main.get_node("HudRoot")
	var hud_record: String = hud.get_node("%RecordLabel").text
	camp = await go(hud.get_node("%CampButton").pressed.emit)

	print("== 3. Возврат в лагерь")
	ok(camp.name == "CampScreen" and camp.SelectedMode == ENDLESS and session.SelectedLevelId == ENDLESS_LEVEL,
		"после захода — лагерь, режим тот же: %s" % session.SelectedLevelId)
	ok(camp.RecordText == "Рекорд: 2 комнаты" and hud_record == "Рекорд: 2",
		"рекорд в лагере «%s» — то же число, что в HUD захода «%s»" % [camp.RecordText, hud_record])
	ok(file_best() == 2, "рекорд в файле сохранения: %d" % file_best())
	ok(tier_probe.Highest(session) == 1 and file_highest() == 1 and camp.TierCount == 1
		and camp_probe.Describe(session).contains("tiers= "),
		"ступени арены не открылись: в профиле %d, в файле %d, в списке %d; %s"
		% [tier_probe.Highest(session), file_highest(), camp.TierCount, camp_probe.Describe(session).split(" bag=")[0]])

	print("== 4. Формы числа в рекорде")
	var json := read(save_path())
	var forms := []
	var forms_ok := true
	for pair in [[1, "1 комната"], [4, "4 комнаты"], [5, "5 комнат"], [11, "11 комнат"], [12, "12 комнат"],
			[21, "21 комната"], [22, "22 комнаты"], [111, "111 комнат"]]:
		write(save_path(), json.replace("\"endlessBest\": 2", "\"endlessBest\": %d" % pair[0]))
		var loaded: String = camp_probe.DoLoad(session)
		camp = await go(router.GoToCamp)
		forms.append(camp.RecordText)
		forms_ok = forms_ok and loaded.begins_with("ok=True") and camp.RecordText == "Рекорд: " + pair[1] \
			and camp.SelectedMode == ENDLESS
	ok(forms_ok, "формы числа (после загрузки — бесконечный режим): %s" % [forms])
	problems = row_problems(camp)
	ok(problems.is_empty(), "с рекордом из трёх цифр («%s») верхняя строка влезает в 1152 %s" % [camp.RecordText, problems])
	write(save_path(), json)
	ok(camp_probe.DoLoad(session).begins_with("ok=True") and endless_probe.EndlessBest(session) == 2, "файл с рекордом 2 загружен обратно")

	print("== 5. Арена со ступенью")
	ok(tier_probe.Unlock(session, 2), "открыта ступень 2 арены")
	camp = await go(router.GoToCamp)
	ok(camp.SelectedMode == ARENA and camp.IsTierSelectVisible and camp.RecordText == "" and camp.TierCount == 2,
		"уровень арены выбран — лагерь открыт на арене: ступеней %d, рекорд скрыт" % camp.TierCount)
	await pick_mode(camp, ENDLESS)
	ok(session.SelectedLevelId == ENDLESS_LEVEL and not camp.IsTierSelectVisible, "переключение на бесконечный режим")
	await pick_mode(camp, ARENA)
	ok(camp.SelectedMode == ARENA and camp.IsTierSelectVisible and camp.RecordText == ""
		and session.SelectedLevelId == ARENA_LEVEL and session.SelectedTier == 2 and camp.SelectedArenaTier == 2,
		"«Арена»: ступени видны, рекорд скрыт, в Session %s ступень %d" % [session.SelectedLevelId, session.SelectedTier])
	hint = camp.HintsText
	ok(hint.contains("Следующая ступень арены открывается победой") and not hint.contains("бесконечном"),
		"подсказка о ступенях арены: %s" % hint.replace("\n", " | "))
	problems = row_problems(camp)
	ok(problems.is_empty(), "арена: верхняя строка влезает в 1152 %s" % [problems])
	await shot("camp_arena_1152")
	var tiers: OptionButton = camp.get_node(ROW + "/TierSelect")
	var tip2 := tiers.tooltip_text
	await pick_tier(camp, 1)
	ok(session.SelectedLevelId == ARENA_LEVEL and session.SelectedTier == 1, "выбрана ступень 1 арены")
	ok(tip2 == tiers.get_item_text(tiers.get_item_index(2)) and tiers.tooltip_text == tiers.get_item_text(tiers.get_item_index(1))
		and tiers.tooltip_text.begins_with("Ступень 1: ") and tiers.tooltip_text.ends_with("золото ×1"),
		"подсказка списка ступеней — полный текст выбранной: «%s» → «%s»" % [tip2, tiers.tooltip_text])
	main = await go(camp.get_node(ROW + "/Run").pressed.emit)
	rc = main.get_node("Run")
	ok(rc.Level.Id == ARENA_LEVEL and not rc.IsEndless and rc.Tier == 1 and rc.TotalWaves == 10,
		"заход на арене: %s, ступень %d, волн %d" % [rc.Level.Id, rc.Tier, rc.TotalWaves])
	camp = await go(router.GoToCamp)
	ok(camp.SelectedMode == ARENA and camp.SelectedArenaTier == 1 and session.SelectedLevelId == ARENA_LEVEL
		and session.SelectedTier == 1, "возврат: режим «Арена» и ступень 1 сохранены")

	print("== 6. Бесконечный режим и обратно")
	await pick_mode(camp, ENDLESS)
	var tier_select: OptionButton = camp.get_node(ROW + "/TierSelect")
	tier_select.select(1)
	tier_select.item_selected.emit(1)
	ok(session.SelectedLevelId == ENDLESS_LEVEL and session.SelectedTier == 1, "скрытый список ступеней выбор не меняет")
	main = await go(camp.get_node(ROW + "/Run").pressed.emit)
	rc = main.get_node("Run")
	ok(rc.Level.Id == ENDLESS_LEVEL and rc.IsEndless, "заход: %s" % rc.Level.Id)
	camp = await go(router.GoToCamp)
	ok(camp.SelectedMode == ENDLESS and camp.RecordText == "Рекорд: 2 комнаты" and not camp.IsTierSelectVisible,
		"возврат: бесконечный режим сохранён, рекорд «%s»" % camp.RecordText)
	await pick_mode(camp, ARENA)
	ok(camp.SelectedArenaTier == 1 and session.SelectedLevelId == ARENA_LEVEL and session.SelectedTier == 1,
		"снова «Арена»: помнится ступень 1, а не высшая 2")

	if window:
		print("== Снимки")
		await set_canvas(Vector2i(1920, 1080))
		await shot("camp_arena_1920")
		await pick_mode(camp, ENDLESS)
		await shot("camp_endless_1920")
		await set_canvas(Vector2i(1152, 648))

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if FileAccess.file_exists(save_path()):
		DirAccess.remove_absolute(save_path())
	for i in 10:
		await process_frame
	quit(1 if failures > 0 else 0)
