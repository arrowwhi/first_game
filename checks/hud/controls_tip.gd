extends SceneTree
# Подсказка управления в бою (features/hud/ControlsTip) и галочка «Подсказки управления» (DESIGN.md, 11).
# Заходы через SceneRouter, как у игрока:
#   воин  — подсказка видна при выборе первой способности и в перерыве перед волной 1; строки и клавиши из InputMap;
#           не налезает на HUD (прямоугольники Control) и на полосу стрелок за кадром при нескольких размерах
#           холста; после переназначения клавиши в настройках из паузы показывает новую; с начала волны 1 видна
#           ещё 8 с и гаснет, на паузе отсчёт стоит; повторное подключение HUD к заходу отсчёт не перезапускает
#           и после 8 с подсказку не возвращает; с волны 2 скрыта;
#   лучник — строка «перекат»; волна 1 сразу зачищена: в перерыве перед волной 2 и в волне 2 подсказки нет,
#           хотя отсчёт не кончился;
#   маг   — строка «барьер»; у героя без приёма строки ПКМ нет; галочка из паузы прячет подсказку сразу, пишется
#           в файл, переживает перечитывание файла (как перезапуск) и прячет подсказку в новом заходе и в лагере.
# Без окна размеры холста задаются root.size; с ключом window — размер окна (1152×648 и 1280×960, холст
# 1152×864) и снимки в CHECKS_TMP/controls_tip/shots. Проба: app/probes/SettingsProbe.cs.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s controls_tip.gd -- [window]
var checks := 0
var failures := 0
var window := false
var shots_dir := ""
var keep_hero = null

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

func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e5:
		keep_hero.Health.SetMaxHealth(1e6)
		keep_hero.Health.Restore()
	return false

func key_event(code: int, pressed: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.pressed = pressed
	Input.parse_input_event(e)

func tap_key(code: int) -> void:
	key_event(code, true)
	await frames(2)
	key_event(code, false)
	await frames(2)

func file_text(path: String) -> String:
	return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

func enemies_of(scene: Node) -> Array:
	var r := []
	for e in scene.get_node("Enemies").get_children():
		if e.get("Health") != null and not e.IsDead: r.append(e)
	return r

func finish_choices(rc) -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)

# Снимок после отрисовки кадра; окно, которое macOS не рисует, не держит сценарий дольше 60 кадров.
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

var session: Node
var router: Node
var probe: Node
var scene: Node
var rc: Node
var hero: Node3D
var hud: Node
var tip: Control
var pm: Node

func start_run(hero_class: String) -> void:
	session.NewGame(hero_class)
	session.TrySelectRun("level_01", 1)
	router.GoToRun()
	await frames(8)
	scene = current_scene
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	hud = scene.get_node("HudRoot")
	tip = hud.ControlsTip
	pm = scene.get_node("PauseMenu")
	keep_hero = hero
	hero.Health.SetMaxHealth(1e6)
	hero.Health.Restore()
	hero.set("_aimDeadZone", 100000)

# Пауза → Настройки; вернуть экран настроек.
func open_pause_settings() -> Control:
	await tap_key(KEY_ESCAPE)
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(2)
	return pm.get_node("SettingsScreen")

# Настройки → Esc → пауза → Esc.
func close_pause_settings() -> void:
	await tap_key(KEY_ESCAPE)
	await tap_key(KEY_ESCAPE)

# Элементы HUD, на которые подсказка не должна налезать в любом состоянии захода. Полоски босса здесь нет: она
# появляется только с боссом (волна 10), а подсказка с волны 2 скрыта — это проверяет заход лучника.
const STATIC_PARTS := ["HealthBar", "ExtraLivesCounter", "ShieldBar", "DodgeRollBar", "BarrierBar", "ManaBar",
	"BuffIcons", "WeaponSlotsBar", "AbilitySlotsBar", "GoldCounter", "LootToast", "WaveCounter"]

# Три проверки расположения при текущем размере холста: внутри экрана; мимо элементов HUD (и того, что видно
# сейчас: карточки выбора или панель «Следующая волна»); мимо полосы, где рисуются стрелки на врагов за кадром.
func check_layout(label: String, extra: Array) -> void:
	var view: Rect2 = root.get_visible_rect()
	var r: Rect2 = tip.get_global_rect()
	ok(tip.IsShown and view.encloses(r), "%s: подсказка на экране %s, холст %s" % [label, r, view.size])
	var hits := []
	var parts := []
	for p in STATIC_PARTS: parts.append(hud.get_node(p))
	parts.append_array(extra)
	for c in parts:
		var cr: Rect2 = c.get_global_rect()
		if cr.size.x > 0.0 and cr.size.y > 0.0 and r.intersects(cr): hits.append("%s %s" % [c.name, cr])
	ok(hits.is_empty(), "%s: не налезает на элементы HUD (%d проверено)%s" % [label, parts.size(),
		"" if hits.is_empty() else ": " + ", ".join(hits)])
	# Стрелка лежит остриём на рамке с отступами _edgeMargin (бока, низ) и _topMargin (верх), основанием — на
	# _arrowLength внутрь; вместе с контуром. Подсказка должна быть внутри рамки, сжатой ещё на длину стрелки.
	var arrows: Control = hud.get_node("OffscreenArrows")
	var side: float = arrows.get("_edgeMargin") + arrows.get("_arrowLength") + arrows.get("_outlineWidth")
	var top: float = arrows.get("_topMargin") + arrows.get("_arrowLength") + arrows.get("_outlineWidth")
	var free := Rect2(side, top, view.size.x - 2.0 * side, view.size.y - top - side)
	ok(free.encloses(r), "%s: мимо полосы стрелок за кадром: %s внутри %s" % [label, r, free])

func set_canvas(size: Vector2i) -> void:
	if window:
		DisplayServer.window_set_size(size)
	else:
		root.size = size
	await frames(4)

func layout_sizes() -> Array:
	if window: return [Vector2i(1152, 648), Vector2i(1280, 960)]
	return [Vector2i(1152, 648), Vector2i(1152, 864), Vector2i(1600, 648), Vector2i(1152, 1000)]

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	window = args.has("window")
	var dir := checks_tmp("controls_tip")
	shots_dir = dir.path_join("shots")
	var cfg := dir + "/settings.cfg"
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	await set_canvas(Vector2i(1152, 648))
	probe = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(probe)
	probe.SetPath(cfg)
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"

	print("== Воин: начало захода")
	await start_run("warrior")
	ok(probe.ControlHints(), "галочка «Подсказки управления» по умолчанию включена")
	ok(rc.IsChoosingAbility and tip.IsShown and not tip.IsCountingDown, "выбор первой способности: подсказка видна без отсчёта")
	var t: String = tip.Text
	print("  строки: ", t.replace("\n", " | "))
	for line in ["WASD — движение", "ЛКМ — атака", "ПКМ — блок щитом", "X — смена оружия", "Q, E — способности", "Escape — пауза"]:
		ok(t.contains(line), "строка «%s»" % line)
	var cards: Control = hud.get_node("AbilityChoiceScreen/Center/Content")
	for size in layout_sizes():
		await set_canvas(size)
		ok(cards.is_visible_in_tree(), "%s: карточки выбора на экране %s" % [size, cards.get_global_rect()])
		check_layout("выбор %dx%d" % [size.x, size.y], [cards])
		await shot("tip_choice_%dx%d" % [size.x, size.y])
	await finish_choices(rc)
	await frames(2)
	var inter: Control = hud.get_node("IntermissionPanel")
	ok(inter.visible and tip.IsShown and rc.CurrentWave == 0, "перерыв перед волной 1: панель «Дальше» и подсказка видны")
	for size in layout_sizes():
		await set_canvas(size)
		check_layout("перерыв %dx%d" % [size.x, size.y], [inter])
		await shot("tip_intermission_%dx%d" % [size.x, size.y])
	await set_canvas(Vector2i(1152, 648))

	print("== Переназначение клавиши в настройках из паузы")
	var ss: Control = await open_pause_settings()
	ss.GetRow("swap_weapon").KeyButton.pressed.emit()
	await frames(1)
	await tap_key(KEY_C)
	ok(ss.KeyTextOf("swap_weapon") == "C", "смена оружия теперь на C: %s" % ss.KeyTextOf("swap_weapon"))
	ok(tip.Text.contains("C — смена оружия"), "подсказка сразу показывает новую клавишу: %s" % tip.Text.replace("\n", " | "))
	await close_pause_settings()
	ok(not paused and tip.IsShown and tip.Text.contains("C — смена оружия") and not tip.Text.contains("X — "),
		"после паузы подсказка с новой клавишей")

	print("== Волна 1: отсчёт, пауза, угасание")
	rc.StartNextWave()
	await frames(2)
	ok(rc.CurrentWave == 1 and tip.IsShown and tip.IsCountingDown, "волна 1: подсказка видна, идёт отсчёт")
	var total: float = tip.TimeLeft
	ok(total > 7.9 and total <= 8.0, "показа осталось около 8 с: %.3f" % total)
	await frames(60)
	var before_pause: float = tip.TimeLeft
	ok(absf((total - before_pause) - 1.0) < 0.05, "за 60 кадров прошла 1 с: %.3f → %.3f" % [total, before_pause])
	# HUD подключили к тому же заходу заново (ShowRunState → OnWaveStarted(1)): отсчёт не начинается сначала.
	hud.SetupRun(rc)
	await frames(1)
	ok(tip.IsShown and tip.IsCountingDown and tip.TimeLeft <= before_pause,
		"повторное подключение HUD посреди отсчёта его не перезапускает: %.3f → %.3f" % [before_pause, tip.TimeLeft])
	before_pause = tip.TimeLeft
	await tap_key(KEY_ESCAPE)
	ok(paused and pm.IsOpen, "пауза открыта")
	var on_pause: float = tip.TimeLeft
	await frames(120)
	ok(is_equal_approx(tip.TimeLeft, on_pause) and tip.IsShown, "на паузе отсчёт стоит: %.3f → %.3f" % [on_pause, tip.TimeLeft])
	await tap_key(KEY_ESCAPE)
	ok(not paused, "пауза снята")
	var fade: float = tip.get("_fadeTime")
	var guard := 0
	while tip.TimeLeft > fade * 0.5 and guard < 900:
		await process_frame
		guard += 1
	ok(tip.IsShown and tip.modulate.a > 0.0 and tip.modulate.a < 1.0, "в конце показа гаснет: прозрачность %.2f" % tip.modulate.a)
	guard = 0
	while tip.IsShown and guard < 600:
		await process_frame
		guard += 1
	ok(not tip.IsShown and not tip.visible and not tip.IsCountingDown and rc.CurrentWave == 1, "через 8 с волны 1 подсказка скрыта")
	# Отсчёт за заход один: повторное подключение HUD в той же волне 1 подсказку не возвращает.
	hud.SetupRun(rc)
	await frames(30)
	ok(rc.CurrentWave == 1 and rc.State == 1 and not tip.IsShown and not tip.IsCountingDown,
		"после 8 с повторное подключение HUD в волне 1 подсказку не показывает")
	keep_hero = null

	print("== Лучник: перекат; волна 2 без подсказки")
	await start_run("archer")
	ok(tip.IsShown and tip.SecondaryText == "ПКМ — перекат", "строка приёма лучника: %s" % tip.SecondaryText)
	await finish_choices(rc)
	rc.StartNextWave()
	var waited := 0
	while enemies_of(scene).is_empty() and waited < 600:
		await physics_frame
		waited += 1
	ok(tip.IsCountingDown and tip.IsShown, "волна 1 началась, подсказка видна")
	waited = 0
	while rc.State != 2 and waited < 600:  # RunState.Intermission
		for e in enemies_of(scene): e.Health.TakeDamage(1e9)
		await physics_frame
		waited += 1
	ok(rc.State == 2 and rc.CurrentWave == 1, "волна 1 зачищена, перерыв перед волной 2 (State=%s)" % rc.State)
	await finish_choices(rc)
	await frames(2)
	ok(not tip.IsShown and not tip.IsCountingDown, "в перерыве перед волной 2 подсказки нет, хотя 8 с не прошло")
	rc.StartNextWave()
	await frames(2)
	ok(rc.CurrentWave == 2 and not tip.IsShown, "волна 2: подсказка скрыта")
	keep_hero = null

	print("== Маг: барьер; без приёма; галочка")
	await start_run("mage")
	ok(tip.IsShown and tip.SecondaryText == "ПКМ — барьер", "строка приёма мага: %s" % tip.SecondaryText)
	hero.SetupMove(null)
	tip.RefreshKeys()
	ok(tip.SecondaryText == "" and not tip.Text.contains("ПКМ"), "у героя без приёма строки ПКМ нет: %s" % tip.Text.replace("\n", " | "))
	ss = await open_pause_settings()
	var cb: CheckBox = ss.get_node("Center/Panel/Box/Columns/Left/ControlHints")
	ok(cb.button_pressed, "галочка «Подсказки управления» в настройках включена")
	cb.button_pressed = false
	await frames(1)
	ok(not tip.visible and not probe.ControlHints(), "выключена из паузы: подсказка скрыта сразу")
	await close_pause_settings()
	ok(not paused and not tip.IsShown, "после паузы подсказки нет")
	ok(file_text(cfg).contains("control_hints=false"), "в файле [game] control_hints=false")
	probe.SetControlHints(true)
	probe.LoadSettings()
	ok(not probe.ControlHints() and probe.LastLoadError() == "", "файл прочитан заново (как при запуске игры): галочка выключена")
	keep_hero = null
	await start_run("warrior")
	ok(rc.IsChoosingAbility and not tip.IsShown, "в новом заходе подсказки нет")
	router.GoToCamp()
	await frames(20)
	ok(current_scene.name == "CampScreen" and not current_scene.AreHintsVisible and current_scene.HintsText == "",
		"в лагере подсказок вкладок нет")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	probe.ResetBindings()
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	probe.queue_free()
	quit(1 if failures > 0 else 0)
