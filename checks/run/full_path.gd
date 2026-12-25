extends SceneTree

# Шаг 14, фаза 4: полный путь бесконечного режима на настоящих данных — уровень endless, набор комнат игры
# data/rooms/room_pool.tres («Зал склепа»), правила data/levels/endless/endless_rules.tres. Заглушки не участвуют.
#   1. Главное меню → «Новая игра» → класс → лагерь: режим по умолчанию — «Бесконечные комнаты», рекорд 0.
#   2. «В заход»: бот проходит rooms комнат и входит в следующую. Глубина босса — BossPeriod правил уровня,
#      rooms = max(MIN_ROOMS, BossPeriod + 2): комната босса и ещё одна после неё. Герой бессмертен (здоровье
#      около 1e6 восстанавливается каждый кадр), враги убиваются уроном по здоровью, после зачистки бот выбирает
#      способность, если показана панель выбора; к открытой двери — первой в порядке выходов (север, восток,
#      запад) — герой идёт ногами: действия ввода move_* по пути навигационной сетки, без переноса в зону двери.
#      По пути (одной проверкой на каждое правило):
#        - у каждой комнаты от 2 до 4 дверей, все по серединам стен; среди rooms комнат есть 2, 3 и 4 двери;
#        - двери каждой комнаты совпали с предсказанием пробы (то же зерно, тот же планировщик);
#        - ступень и множители врагов по глубине не убывают;
#        - перед уходом в комнатах было что убирать (трупы, подборы), после каждого перехода в мире нет врагов,
#          снарядов и подборов прошлой комнаты (снарядов к уходу здесь нет: враги гибнут сразу; их очистку
#          проверяет run/endless_flow);
#        - в каждой комнате в HUD «Комната N» и строка рекорда; рекорд в профиле пишется на каждой зачистке;
#        - боссы только в комнатах босса.
#   3. Смерть героя в комнате rooms + 1: «Пройдено комнат: rooms, рекорд: rooms» и «Новый рекорд!».
#   4. «В лагерь»: «Рекорд: rooms комнат», в файле сохранения тот же рекорд, ступени арены не открылись.
#   5. Режим «Арена: 10 волн» → заход на арене как раньше: level_01, ступень 1, 10 волн, началась волна 1.
# Зерно цепочки комнат подбирается из данных: проба app/probes/RoomPathProbe.cs проходит цепочку тем же
# планировщиком и берёт первое зерно из 1..MAX_SEED, при котором среди rooms комнат есть 2, 3 и 4 двери (бот
# уходит через первый выход — проба тоже). Нет такого — проверка встречи 2, 3 и 4 дверей падает с понятным
# текстом, заход идёт с зерном 1. Зёрна добычи (LOOT_SEED) и выбора способностей (ABILITY_SEED) фиксированы.
# Все зёрна сценарий ставит главной сцене из обработчика SceneTree.node_added (до её _Ready), а саму сцену создаёт
# SceneRouter, как в игре. Число проверок от случая не зависит; состав комнат (число и виды врагов) в проверки
# не входит — его правит баланс.
# С ключом window (только checks/run.sh --window) — снимки в CHECKS_TMP/full_path/shots: лагерь в бесконечном режиме,
# первая комната с 2, 3 и 4 дверями (doors2_*, doors3_*, doors4_*: вид игры и высокая камера обзора; номер комнаты —
# в журнале), первая комната босса с живым боссом (вид игры, обзор, камера над боссом), панель исхода с рекордом,
# лагерь с рекордом.
# Пробы: app/probes/CampProbe.cs, TierProbe.cs, EndlessProbe.cs, RoomPathProbe.cs. Путь сохранения подменён на CHECKS_TMP.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono [--headless] --path . --fixed-fps 60 -s "$PWD/checks/run/full_path.gd" -- [window]

const MIN_ROOMS := 12
const MAX_SEED := 1000
const LOOT_SEED := 777
const ABILITY_SEED := 99
const ENDLESS := 0
const ARENA := 1
const ENDLESS_LEVEL := "endless"
const ENDLESS_LEVEL_PATH := "res://data/levels/endless/endless.tres"
const ARENA_LEVEL := "level_01"
const POOL := "res://data/rooms/room_pool.tres"
const ROW := "Layout/TopBar/Row"
const SIZE := Vector2i(1152, 648)
const MOVES := ["move_left", "move_right", "move_up", "move_down"]
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
# Камера обзора для снимков: наклон следящей камеры (55°), но дальше — вся комната 30 × 26 м в кадре (как rooms/room_shots).
const OVERVIEW_PITCH := 55.0
const OVERVIEW_DISTANCE := 34.0
const OVERVIEW_TARGET := Vector3(0, 0, 0.5)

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
var path_probe: RefCounted
var rooms := MIN_ROOMS      # сколько комнат пройти: max(MIN_ROOMS, BossPeriod + 2)
var boss_period := 0        # BossPeriod правил уровня endless
var room_seed := 0          # подобранное зерно цепочки комнат; 0 — не нашлось
var predicted := []         # двери комнат 1..rooms по пробе при зерне захода
var rules: Resource
var db: Resource

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var hud: Node
var camera: Camera3D
var nav_map: RID
var keep_alive := false

# Что видели обработчики.
var waves := []          # [{depth, tier, health, damage, frame}] на каждый WaveStarted
var entered := []        # [{depth, world, frame}] — мир в кадре смены комнаты, после очистки
var before_exit := []    # [depth, world] — мир, когда герой пошёл к двери (для журнала: что убирала смена)
var bosses := []         # глубины, на которых появился босс (все, включая комнату смерти)
var boss: Node3D = null  # последний появившийся босс (для снимка)
var run_won := 0
var run_lost := 0
var seeded := 0          # сколько раз главной сцене поставлено зерно

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func _initialize() -> void:
	window = OS.get_cmdline_user_args().has("window")
	run.call_deferred()

# ---------- Время и кадры ----------

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func pframes(n: int) -> void:
	for i in n:
		await process_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func go(fn: Callable) -> Node:
	fn.call()
	await pframes(4)
	return current_scene

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

# Бессмертие бота: здоровье около 1e6 восстанавливается каждый кадр и переживает «Запас здоровья» (пересчёт
# максимума). 1e6, а не 1e9: шаг float у 1e9 — 64, удар врага иначе не засчитывается (CLAUDE.md, шаги 7 и 11).
func _physics_process(_delta: float) -> bool:
	if keep_alive and hero != null and is_instance_valid(hero) and not hero.IsDead:
		if hero.Health.MaxHealth < 500000.0:
			hero.Health.SetMaxHealth(1000000.0)
		hero.Health.Restore()
	return false

# ---------- Файлы и снимки ----------

func checks_tmp(sub: String) -> String:
	var d := OS.get_environment("CHECKS_TMP")
	if d == "":
		d = OS.get_cache_dir().path_join("game_checks")
	d = d.path_join(sub)
	DirAccess.make_dir_recursive_absolute(d)
	return d

func save_path() -> String:
	return dir.path_join("save.json")

func file_best() -> int:
	if not FileAccess.file_exists(save_path()):
		return -1
	var data = JSON.parse_string(FileAccess.get_file_as_string(save_path()))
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

# Снимок окна (только с ключом window): ждём отрисовку с пределом — окно под другими окнами macOS может не рисовать.
func shot(name: String) -> void:
	if not window:
		return
	RenderingServer.force_draw()
	drawn = false
	if not RenderingServer.frame_post_draw.is_connected(_on_drawn):
		RenderingServer.frame_post_draw.connect(_on_drawn)
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn:
		print("  снимок %s устарел: окно не рисуется" % name)
	DirAccess.make_dir_recursive_absolute(shots_dir)
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("  снимок ", path)

# Снимок с высокой камеры: вся комната в кадре. Камера живёт только на время снимка.
func overview_shot(name: String) -> void:
	await camera_shot(name, OVERVIEW_TARGET, OVERVIEW_DISTANCE)

# Снимок со своей камеры: наклон следящей (55°), цель target, расстояние distance. Камера живёт только на время снимка.
func camera_shot(name: String, target: Vector3, distance: float) -> void:
	if not window:
		return
	var cam := Camera3D.new()
	cam.fov = 50.0
	sc.add_child(cam)
	var pitch := deg_to_rad(OVERVIEW_PITCH)
	cam.global_position = target + Vector3(0, sin(pitch), cos(pitch)) * distance
	cam.look_at(target, Vector3.UP)
	cam.make_current()
	await pframes(2)
	await shot(name)
	camera.make_current()
	sc.remove_child(cam)
	cam.free()
	await pframes(1)

# ---------- Зерно главной сцены ----------

# SceneRouter добавляет главную сцену в дерево в конце кадра; node_added приходит при входе в дерево, до _Ready,
# поэтому закрытые [Export]-поля зерна ещё можно задать.
func _on_node_added(node: Node) -> void:
	if node.get_parent() == root and node.name == "Main":
		node.set("_endlessSeed", room_seed if room_seed != 0 else 1)
		node.set("_lootSeed", LOOT_SEED)
		node.get_node("Run").set("_abilitySeed", ABILITY_SEED)
		seeded += 1

# ---------- Обработчики захода ----------

func children_of(path: String) -> int:
	var n := 0
	for c in sc.get_node(path).get_children():
		if not c.is_queued_for_deletion():
			n += 1
	return n

# Снаряды и удары по площади врагов прямо в корне сцены (Enemy.AddToWorld).
func stray_count() -> int:
	var n := 0
	for c in sc.get_children():
		if not c.is_queued_for_deletion() and c is Node3D and c.get_script() != null:
			var cls := String(c.get_script().resource_path)
			if cls.ends_with("Projectile.cs") or cls.ends_with("AreaStrike.cs") or cls.ends_with("HomingProjectile.cs"):
				n += 1
	return n

func world() -> Dictionary:
	return {"enemies": children_of("Enemies"), "projectiles": children_of("Projectiles"),
		"pickups": children_of("Pickups"), "stray": stray_count()}

func on_wave_started(wave: int, _total: int) -> void:
	waves.append({"depth": wave, "tier": rc.Tier, "health": rc.EnemyHealthMultiplier, "damage": rc.EnemyDamageMultiplier,
		"frame": Engine.get_physics_frames()})

func on_entered(depth: int, _entry: int) -> void:
	entered.append({"depth": depth, "world": world(), "frame": Engine.get_physics_frames()})

func on_spawned(enemy) -> void:
	if enemy.Def != null and enemy.Def.IsBoss:
		bosses.append(rc.CurrentWave)
		boss = enemy

# Босс подошёл к герою ближе 6 м (или его уже нет).
func boss_near() -> bool:
	return boss == null or not is_instance_valid(boss) or flat(boss.global_position).distance_to(flat(hero.global_position)) < 6.0

func on_won() -> void:
	run_won += 1

func on_lost() -> void:
	run_lost += 1

# ---------- Бот ----------

func alive_enemies() -> Array:
	var res := []
	for e in sc.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

# Без «Запаса здоровья» и «Дополнительной жизни» (мешают бессмертию и смерти в конце), из применяемых — не лечение.
func bot_pick() -> String:
	for a in rc.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life" and a.Id != "heal":
			return a.Id
	return rc.CurrentChoice[0].Id

# Выбор способности, пока показана панель. Возвращает [выборов, из них с видимой панелью].
func finish_choices() -> Array:
	var made := 0
	var shown := 0
	var panel: Control = hud.get_node("%AbilityChoiceScreen")
	while rc.IsChoosingAbility and made < 10:
		await pframes(1)
		if panel.is_visible_in_tree():
			shown += 1
		rc.ChooseAbility(bot_pick())
		made += 1
		await frames(1)
	return [made, shown]

func clear_room() -> void:
	var guard := 0
	while rc.State == 1 and guard < 7200:
		for e in alive_enemies():
			e.get_node("HealthComponent").TakeDamage(10000000.0)
		await physics_frame
		guard += 1

func release_moves() -> void:
	for a in MOVES:
		Input.action_release(a)

func steer(d: Vector3) -> void:
	d = flat(d)
	d = d.normalized() if d.length() > 0.05 else Vector3.ZERO
	for pair in [["move_right", d.x], ["move_left", -d.x], ["move_down", d.z], ["move_up", -d.z]]:
		if pair[1] > 0.0:
			Input.action_press(pair[0], pair[1])
		else:
			Input.action_release(pair[0])

func door_point(side: int, inward: float) -> Vector3:
	return flat(flow.CurrentRoom.GetDoor(side).global_position) + INWARD[side] * inward

# Выход, через который уходит бот: первый в порядке выходов плана (север, восток, запад). Так же идёт проба
# RoomPathProbe: от выхода зависит вход следующей комнаты, а с ним число её дверей.
func first_exit() -> int:
	return flow.CurrentRoom.Exits[0]

# Форма слова «комната» после числа, как в лагере (RussianPlural): 1 комната, 2 комнаты, 5 комнат.
func rooms_word(n: int) -> String:
	if n % 100 >= 11 and n % 100 <= 14:
		return "комнат"
	if n % 10 == 1:
		return "комната"
	if n % 10 >= 2 and n % 10 <= 4:
		return "комнаты"
	return "комнат"

# Глубина — комната босса (правило EndlessRules.IsBossRoom).
func is_boss_depth(depth: int) -> bool:
	return boss_period > 0 and depth % boss_period == 0

# Герой идёт к открытой двери ногами: по пути сетки до точки в 2,5 м перед проёмом, дальше прямо в проём, пока поток
# не начнёт переход. Возвращает число кадров ходьбы; -1 — не дошёл.
func walk_to_exit(side: int) -> int:
	var approach: Vector3 = NavigationServer3D.map_get_closest_point(nav_map, door_point(side, 2.5))
	var path := PackedVector3Array()
	var age := 99
	var straight := false
	for i in 60 * 30:
		if flow.IsTransitioning:
			release_moves()
			return i
		var to_approach := flat(approach - hero.global_position)
		if not straight and to_approach.length() < 0.6:
			straight = true
		if straight:
			steer(-INWARD[side])
		else:
			age += 1
			if age > 6:
				path = NavigationServer3D.map_get_path(nav_map, hero.global_position, approach, true)
				age = 0
			var d := to_approach
			for p in path:
				var step := flat(p - hero.global_position)
				if step.length() > 0.6:
					d = step
					break
			steer(d)
		await physics_frame
	release_moves()
	return -1

# Двери текущей комнаты по серединам стен: у северной и южной x = 0, у восточной и западной z = 0.
func doors_centered() -> bool:
	var room: Node3D = flow.CurrentRoom
	var res := true
	for side in [1, 2, 3, 4]:
		var p: Vector3 = room.GetDoor(side).global_position - room.global_position
		res = res and (absf(p.x) < 0.01 if side == 1 or side == 3 else absf(p.z) < 0.01)
	return res

func doors_open() -> int:
	var n := 0
	for side in [1, 2, 3, 4]:
		if flow.CurrentRoom.GetDoor(side).StateId == 2:
			n += 1
	return n

# ---------- Лагерь ----------

func pick_mode(camp: Node, mode: int) -> void:
	var select: OptionButton = camp.ModeSelect
	var index := select.get_item_index(mode)
	select.select(index)
	select.item_selected.emit(index)
	await pframes(2)

func bind_run(main: Node) -> void:
	sc = main
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	hud = sc.get_node("HudRoot")
	camera = sc.get_node("FollowCamera")

# ---------- Сценарий ----------

func run() -> void:
	dir = checks_tmp("full_path")
	shots_dir = dir.path_join("shots")
	if FileAccess.file_exists(save_path()):
		DirAccess.remove_absolute(save_path())
	if window:
		DisplayServer.window_set_size(SIZE)
	else:
		root.size = SIZE
	await pframes(3)
	rules = load("res://data/progression/profile_rules.tres")
	db = load("res://data/items/item_database.tres")
	camp_probe = load("res://app/probes/CampProbe.cs").new()
	tier_probe = load("res://app/probes/TierProbe.cs").new()
	endless_probe = load("res://app/probes/EndlessProbe.cs").new()
	path_probe = load("res://app/probes/RoomPathProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = save_path()
	node_added.connect(_on_node_added)
	var started_ms := Time.get_ticks_msec()

	# Число комнат и зерно — из данных уровня: глубина босса из правил, зерно — первое, при котором проба видит
	# среди rooms комнат 2, 3 и 4 двери.
	var level: Resource = load(ENDLESS_LEVEL_PATH)
	boss_period = int(level.Endless.BossPeriod)
	rooms = maxi(MIN_ROOMS, boss_period + 2)
	room_seed = path_probe.FindSeed(level, rooms, MAX_SEED)
	# Без подходящего зерна заход идёт с зерном 1 — предсказание для сверки тоже по нему.
	predicted = Array(path_probe.DoorCounts(level, room_seed if room_seed != 0 else 1, rooms))
	print("  BossPeriod %d, комнат %d, зерно комнат %d (подобрано из 1..%d), двери по пробе: %s" % [boss_period, rooms, room_seed, MAX_SEED, predicted])

	print("== 1. Главное меню → новая игра → лагерь")
	ok(camp_probe.DoLoad(session).begins_with("ok=False missing=True"), "сохранения нет")
	var menu: Node = await go(router.GoToMainMenu)
	ok(menu.name == "MainMenu" and not menu.get_node("Center/Box/Buttons/Continue").visible, "главное меню, «Продолжить» скрыта")
	menu.get_node("Center/Box/Buttons/NewGame").pressed.emit()
	ok(menu.IsClassChoiceVisible and not menu.IsConfirmVisible and menu.ClassButton("warrior") != null,
		"«Новая игра» — выбор класса без подтверждения")
	var camp: Node = await go(menu.ClassButton("warrior").pressed.emit)
	ok(camp.name == "CampScreen" and FileAccess.file_exists(save_path()), "лагерь открыт, профиль записан в CHECKS_TMP")
	var modes: OptionButton = camp.ModeSelect
	ok(camp.SelectedMode == ENDLESS and modes.get_item_text(modes.selected) == "Бесконечные комнаты"
		and session.SelectedLevelId == ENDLESS_LEVEL and not camp.IsTierSelectVisible and camp.RecordText == "Рекорд: 0 комнат",
		"режим по умолчанию «%s» (уровень %s), ступеней не видно, «%s»" % [modes.get_item_text(modes.selected), session.SelectedLevelId, camp.RecordText])
	await shot("01_camp_endless")

	print("== 2. Бесконечный заход: зерно, %d комнат, босс каждые %d" % [rooms, boss_period])
	var main: Node = await go(camp.get_node(ROW + "/Run").pressed.emit)
	bind_run(main)
	ok(main.name == "Main" and seeded == 1 and int(main.get("_endlessSeed")) == (room_seed if room_seed != 0 else 1)
		and int(main.get("_lootSeed")) == LOOT_SEED and int(rc.get("_abilitySeed")) == ABILITY_SEED and rc.Level.Id == ENDLESS_LEVEL
		and rc.IsEndless and flow.IsSetUp, "заход: уровень %s, комнаты, зерно %d" % [rc.Level.Id, int(main.get("_endlessSeed"))])
	nav_map = hero.get_world_3d().navigation_map
	rc.WaveStarted.connect(on_wave_started)
	rc.EnemySpawned.connect(on_spawned)
	rc.RunWon.connect(on_won)
	rc.RunLost.connect(on_lost)
	flow.RoomEntered.connect(on_entered)
	keep_alive = true

	var pool_paths := []
	for def in load(POOL).Rooms:
		pool_paths.append(def.Scene.resource_path)
	var doors_by_depth := []      # число дверей комнаты (вход + выходы)
	var shot_doors := {}          # число дверей → снимок сделан
	var rooms_from_pool := true
	var centered := true
	var hud_ok := true
	var hud_bad := []
	var record_ok := true
	var record_bad := []
	var choices_ok := true
	var choices_info := []
	var exits_ok := true
	var walk_frames := []
	var all_walked := true
	var room_frames := []
	var stuck := ""               # где бот остановился; пусто — прошёл все комнаты
	var choice := await finish_choices()
	choices_info.append(choice)
	choices_ok = choices_ok and choice[0] == choice[1]
	for depth in range(1, rooms + 1):
		var room_start := Engine.get_physics_frames()
		var started := await wait_until(func(): return rc.State == 1 and rc.CurrentWave == depth, 600)
		if not started:
			stuck = "комната %d: волна не началась (State %d, волна %d)" % [depth, rc.State, rc.CurrentWave]
			break
		var room: Node3D = flow.CurrentRoom
		rooms_from_pool = rooms_from_pool and pool_paths.has(room.scene_file_path)
		centered = centered and doors_centered()
		doors_by_depth.append(1 + room.Exits.size())
		# HUD в бою: номер комнаты и рекорд (на начале захода 0, поэтому рекорд — число уже зачищенных комнат).
		await pframes(1)
		var wave_label: Label = hud.get_node("%WaveLabel")
		var record_label: Label = hud.get_node("%RecordLabel")
		var want_room := "Комната %d" % depth
		var want_record := "Рекорд: %d" % (depth - 1)
		if not (wave_label.is_visible_in_tree() and wave_label.text == want_room and record_label.is_visible_in_tree() and record_label.text == want_record):
			hud_ok = false
			hud_bad.append("%d: «%s» %s, «%s» %s" % [depth, wave_label.text, wave_label.is_visible_in_tree(), record_label.text, record_label.is_visible_in_tree()])
		if is_boss_depth(depth) and window and not shot_doors.has("boss"):
			shot_doors["boss"] = true
			# Снимок, когда босс подошёл к герою (виден и в кадре камеры игры), но не дольше 10 с после появления.
			await wait_until(func(): return bosses.size() > 0, 60 * 20)
			await wait_until(boss_near, 60 * 10)
			await shot("05_boss_room_game")
			await overview_shot("05_boss_room_overview")
			# Камера над самим боссом, как следящая над героем: босс крупно, где бы он ни стоял.
			if boss != null and is_instance_valid(boss):
				print("  босс в %.1f м от героя" % flat(boss.global_position).distance_to(flat(hero.global_position)))
				await camera_shot("05_boss_room_boss", flat(boss.global_position), 12.0)
		await clear_room()
		var best: int = endless_probe.EndlessBest(session)
		if not (rc.State == 2 and flow.RoomsCleared == depth and best == depth):
			record_ok = false
			record_bad.append("%d: State %d, зачищено %d, рекорд %d" % [depth, rc.State, flow.RoomsCleared, best])
		choice = await finish_choices()
		choices_info.append(choice)
		choices_ok = choices_ok and choice[0] == choice[1]
		var opened := await wait_until(func(): return flow.OpenExits.size() > 0, 120)
		exits_ok = exits_ok and opened and doors_open() == room.Exits.size()
		var doors: int = doors_by_depth[depth - 1]
		if window and not shot_doors.has(doors):
			shot_doors[doors] = true
			var label: String = ["02", "03", "04"][doors - 2]
			print("  снимки doors%d: комната %d" % [doors, depth])
			await shot("%s_doors%d_game" % [label, doors])
			await overview_shot("%s_doors%d_overview" % [label, doors])
		before_exit.append([depth, world()])
		var side := first_exit()
		var walked := await walk_to_exit(side)
		walk_frames.append(walked)
		all_walked = all_walked and walked >= 0
		if walked < 0:
			stuck = "комната %d: герой не дошёл до двери %d (стоит в %s)" % [depth, side, hero.global_position]
			break
		var moved := await wait_until(func(): return flow.Depth == depth + 1 and not flow.IsTransitioning, 600)
		room_frames.append(Engine.get_physics_frames() - room_start)
		if not moved:
			stuck = "комната %d: переход в комнату %d не кончился" % [depth, depth + 1]
			break
	await wait_until(func(): return rc.State == 1 and rc.CurrentWave == rooms + 1, 600)
	print("  дверей по глубине: %s" % [doors_by_depth])
	print("  кадров ходьбы к двери: %s" % [walk_frames])
	print("  кадров на комнату: %s" % [room_frames])
	print("  выборов способности (сделано, с панелью): %s" % [choices_info])
	var nav_wait := []
	for e in entered:
		for w in waves:
			if w.depth == e.depth:
				nav_wait.append(w.frame - e.frame)
	print("  кадров от смены комнаты до волны (ожидание навигации): %s" % [nav_wait])
	print("  в мире, когда герой пошёл к двери: %s" % [before_exit])
	ok(stuck == "" and flow.Depth == rooms + 1 and rc.CurrentWave == rooms + 1 and flow.RoomsCleared == rooms and all_walked,
		"пройдено %d комнат, герой ногами вошёл в комнату %d %s" % [flow.RoomsCleared, flow.Depth, stuck])
	var doors_in_range := doors_by_depth.size() == rooms
	for d in doors_by_depth:
		doors_in_range = doors_in_range and d >= 2 and d <= 4
	ok(doors_in_range and rooms_from_pool and centered,
		"у каждой из %d комнат набора игры от 2 до 4 дверей, все по серединам стен: %s" % [rooms, doors_by_depth])
	if room_seed == 0:
		ok(false, "данные не дают 2, 3 и 4 двери в первых %d комнатах ни при одном зерне из 1..%d" % [rooms, MAX_SEED])
	else:
		ok(doors_by_depth.has(2) and doors_by_depth.has(3) and doors_by_depth.has(4),
			"среди %d комнат есть 2, 3 и 4 двери (зерно %d): %s" % [rooms, room_seed, doors_by_depth])
	ok(predicted.size() == rooms and doors_by_depth == predicted,
		"двери комнат совпали с пробой (то же зерно, тот же планировщик): заход %s, проба %s" % [doors_by_depth, predicted])
	var monotone := waves.size() == rooms + 1
	for i in range(1, waves.size()):
		monotone = monotone and waves[i].tier >= waves[i - 1].tier and waves[i].health >= waves[i - 1].health - 1e-5 \
			and waves[i].damage >= waves[i - 1].damage - 1e-5
	var growth: bool = monotone and waves[waves.size() - 1].health > waves[0].health
	var strength := []
	for w in waves:
		strength.append("%d:т%d/×%.2f/×%.2f" % [w.depth, w.tier, w.health, w.damage])
	ok(growth, "ступень и множители врагов не убывают по глубине и растут: %s" % [strength])
	var clean := entered.size() == rooms
	var dirty := []
	for e in entered:
		var w: Dictionary = e.world
		if w.enemies != 0 or w.projectiles != 0 or w.pickups != 0 or w.stray != 0:
			clean = false
			dirty.append(e)
	# Иначе чистота после перехода ничего не значит: перед уходом в мире должны лежать трупы или подборы.
	# Снарядов к уходу здесь нет (враги гибнут от урона сразу) — их очистку проверяет run/endless_flow.
	var had_litter := 0
	for b in before_exit:
		if b[1].enemies + b[1].pickups > 0:
			had_litter += 1
	ok(had_litter > 0, "перед уходом было что убирать (трупы или подборы) в %d из %d комнат" % [had_litter, before_exit.size()])
	ok(clean, "после каждого из %d переходов в мире нет врагов, снарядов и подборов прошлой комнаты %s" % [entered.size(), dirty])
	ok(hud_ok and waves.size() == rooms + 1, "в каждой комнате в HUD «Комната N» и «Рекорд: M» %s" % [hud_bad])
	ok(record_ok, "каждая комната зачищена, рекорд в профиле — на каждой зачистке %s" % [record_bad])
	ok(choices_ok and choices_info.size() == rooms + 1, "каждый выбор способности — с панелью на экране")
	ok(exits_ok, "после зачистки и выбора открыты все выходы каждой комнаты")
	# Комнаты босса среди пройденных (комната смерти rooms + 1 не в счёт: там бой не доводится до конца).
	var want_bosses := []
	for d in range(1, rooms + 1):
		if is_boss_depth(d):
			want_bosses.append(d)
	var got_bosses := bosses.filter(func(d): return d <= rooms)
	ok(got_bosses == want_bosses, "боссы появились ровно в комнатах босса (BossPeriod %d) %s: %s" % [boss_period, want_bosses, got_bosses])

	print("== 3. Смерть героя")
	keep_alive = false
	await frames(1)
	var guard := 0
	while rc.State != 4 and guard < 600:
		if not hero.IsDead:
			hero.Health.TakeDamage(100000000.0)
		await physics_frame
		guard += 1
	await pframes(3)
	var outcome_text: String = hud.get_node("%OutcomeWaveLabel").text
	var new_record: Label = hud.get_node("%NewRecordLabel")
	ok(rc.State == 4 and run_lost == 1 and run_won == 0 and hud.get_node("%OutcomePanel").visible
		and hud.get_node("%DefeatTitle").visible and outcome_text == "Пройдено комнат: %d, рекорд: %d" % [rooms, rooms],
		"заход кончен смертью, панель исхода: «%s»" % outcome_text)
	ok(new_record.is_visible_in_tree() and new_record.text == "Новый рекорд!", "на панели «%s» (видна: %s)" % [new_record.text, new_record.is_visible_in_tree()])
	ok(endless_probe.EndlessBest(session) == rooms, "рекорд в профиле: %d" % endless_probe.EndlessBest(session))
	await shot("06_outcome_record")

	print("== 4. Лагерь после захода")
	camp = await go(hud.get_node("%CampButton").pressed.emit)
	ok(camp.name == "CampScreen" and camp.SelectedMode == ENDLESS and camp.RecordText == "Рекорд: %d %s" % [rooms, rooms_word(rooms)],
		"лагерь: режим тот же, «%s»" % camp.RecordText)
	ok(file_best() == rooms, "рекорд в файле сохранения: %d" % file_best())
	ok(tier_probe.Highest(session) == 1 and file_highest() == 1 and camp.TierCount == 1,
		"ступени арены не открылись: в профиле %d, в файле %d, в списке %d" % [tier_probe.Highest(session), file_highest(), camp.TierCount])
	await shot("07_camp_record")

	print("== 5. Режим «Арена: 10 волн»")
	modes = camp.ModeSelect
	await pick_mode(camp, ARENA)
	ok(camp.SelectedMode == ARENA and modes.get_item_text(modes.selected) == "Арена: 10 волн" and camp.IsTierSelectVisible
		and camp.RecordText == "" and session.SelectedLevelId == ARENA_LEVEL and session.SelectedTier == 1,
		"выбран режим «%s»: ступени видны, рекорд скрыт, %s ступень %d" % [modes.get_item_text(modes.selected), session.SelectedLevelId, session.SelectedTier])
	main = await go(camp.get_node(ROW + "/Run").pressed.emit)
	bind_run(main)
	var arena: Node = sc.get_node("Stage").get_child(0) if sc.get_node("Stage").get_child_count() > 0 else null
	ok(main.name == "Main" and rc.Level.Id == ARENA_LEVEL and not rc.IsEndless and not flow.IsSetUp and rc.Tier == 1
		and rc.TotalWaves == 10 and arena != null and arena.name == "Arena01",
		"заход на арене: %s, ступень %d, волн %d, под Stage %s" % [rc.Level.Id, rc.Tier, rc.TotalWaves, arena.name if arena else "<нет>"])
	keep_alive = true
	await finish_choices()
	rc.StartNextWave()
	var wave1 := await wait_until(func(): return rc.State == 1 and rc.CurrentWave == 1, 120)
	await pframes(1)
	ok(wave1 and hud.get_node("%WaveLabel").text == "Волна 1 / 10" and hud.get_node("%TierLabel").visible,
		"началась волна 1: HUD «%s», «%s»" % [hud.get_node("%WaveLabel").text, hud.get_node("%TierLabel").text])
	keep_alive = false

	print("  время сценария: %.1f с" % ((Time.get_ticks_msec() - started_ms) / 1000.0))
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	node_added.disconnect(_on_node_added)
	release_moves()
	if FileAccess.file_exists(save_path()):
		DirAccess.remove_absolute(save_path())
	await pframes(10)
	quit(1 if failures > 0 else 0)
