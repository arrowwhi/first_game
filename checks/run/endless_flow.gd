extends SceneTree

# Шаг 14, линия 14.C: надёжный переход между комнатами бесконечного режима на комнате-заглушке. Режим — первый
# аргумент после «--»:
#   rooms   — пять комнат подряд (уровень endless_stub, выбор через Session.TrySelectRun). Порядок одного перехода:
#             FadeRequested(true, t) → ввод заблокирован → через t с в одном кадре RoomLeaving, очистка мира,
#             новая комната, RoomEntered → рост итерации навигационной карты → FadeRequested(false, t) → блокировка
#             снята → WaveStarted. Герой в метрах от двери при открытии выходов сам не уходит, а стоящий в зоне двери —
#             уходит и не застревает. Враги второй комнаты доходят до героя. Перед уходом из третьей комнаты в мире
#             живые лучник и маг не из волны (их стрелы и удары по площади лежат в корне сцены), свежий труп, снаряд
#             героя в Projectiles, подборы в Pickups: в кадре смены всё это убрано, корни на месте. В конце герой
#             гибнет: подписки убранных врагов на его смерть сняты (ошибок нет).
#   death   — смерть героя на этапе перехода (второй аргумент): fade — посреди затемнения, leaving — в обработчике
#             RoomLeaving (до смены), entered — в обработчике RoomEntered (кадр смены), nav — при ожидании навигации,
#             fade_in — в обработчике снятия затемнения. Заход кончен, переход сброшен, затемнение снято ровно одним
#             FadeRequested(false) (смерть — сразу, 0 с), блокировка ввода осталась, волна новой комнаты не началась,
#             ошибок («волна комнаты не началась») нет.
#   pool    — исчерпанный пул способностей: набор из одной обычной способности с одним взятием. Когда выбора нет,
#             выходы открываются в кадре зачистки, заход идёт дальше.
#   boss    — комната босса (уровень endless_stub_boss, период босса 2): призванные держат волну, пока живы; после
#             босса заход идёт в комнату 3.
#   many    — 30 переходов на уровне endless_stub_quick (в манифесте с DOTNET_GCgen0size=0x4000): каждый раз мир
#             пуст после смены, число узлов и узлов-сирот не растёт.
# Уровни pool, boss и many не входят в список уровней главной сцены: сценарий создаёт main.tscn сам и до входа
# в дерево ставит уровень сцены по умолчанию (_defaultLevel), Session уровень не выбирает.
# Число проверок в каждом режиме не зависит от случая (стороны выходов, состав комнат).
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/run/endless_flow.gd" -- rooms

const SCENE := "res://app/main.tscn"
const LEVEL_STUB := "endless_stub"
const LEVEL_QUICK := "res://data/levels/endless/endless_stub_quick.tres"
const LEVEL_BOSS := "res://data/levels/endless/endless_stub_boss.tres"
const ARCHER := "res://features/enemies/archer/skeleton_archer.tscn"
const MAGE := "res://features/enemies/mage/skeleton_mage.tscn"
const MINION := "res://features/enemies/skeleton_minion/skeleton_minion.tscn"
const HERO_PROJECTILE := "res://features/weapons/projectiles/projectile.tscn"
const POTION := "res://features/items/pickups/health_potion_pickup.tscn"
const CRIT := "res://data/abilities/crit_chance.tres"
const OPPOSITE := {1: 3, 2: 4, 3: 1, 4: 2}
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
const DEATH_STAGES := ["fade", "leaving", "entered", "nav", "fade_in"]

var failures := 0
var checks := 0
var mode := ""
var stage_arg := ""

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var loot: Node
var spawner: Node
var session: Node

# Журнал сигналов перехода: [{kind, frame, ...}] в порядке прихода.
var events := []
var wave_enemies := []    # враги волн (EnemySpawned, не призванные)
var summoned := []        # призванные
var run_lost := 0
var run_won := 0
var cleared_frames := {}  # волна → кадр WaveCleared
var opened_frames := []   # кадры ExitsOpened
var at_leaving := {}      # что лежало в мире в кадре ухода (до очистки)
var at_entered := {}      # что лежит в мире в кадре входа (после очистки)
var kill_stage := ""      # на каком этапе убить героя (режим death)
var corpse = null         # свежий труп (режим rooms): лежит ли он в кадре ухода
var corpse_at_leaving := false
var hud: Node = null       # настоящий HUD главной сцены: затемнение ScreenFade (HudRoot.Fade)
var alpha_log := {}       # кадр физики → непрозрачность затемнения в конце кадра отрисовки
var death_alpha := -1.0   # непрозрачность в момент смерти (режим death)

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	mode = args[0] if args.size() > 0 else "rooms"
	stage_arg = args[1] if args.size() > 1 else ""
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
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

func frame() -> int:
	return Engine.get_physics_frames()

func nav_iteration() -> int:
	return NavigationServer3D.map_get_iteration_id(hero.get_world_3d().navigation_map)

# ---------- Мир ----------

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
		if not c.is_queued_for_deletion() and (c is Node3D) and (c.get_script() != null):
			var cls := String(c.get_script().resource_path)
			if cls.ends_with("Projectile.cs") or cls.ends_with("AreaStrike.cs") or cls.ends_with("HomingProjectile.cs"):
				n += 1
	return n

func world_snapshot() -> Dictionary:
	return {"enemies": children_of("Enemies"), "projectiles": children_of("Projectiles"), "pickups": children_of("Pickups"),
		"stray": stray_count(), "stage": sc.get_node("Stage").get_child_count(),
		"roots": is_instance_valid(sc.get_node_or_null("Enemies")) and is_instance_valid(sc.get_node_or_null("Projectiles")) and is_instance_valid(sc.get_node_or_null("Pickups"))}

# ---------- Обработчики ----------

func on_fade(to_black: bool, seconds: float) -> void:
	events.append({"kind": "fade", "to_black": to_black, "seconds": seconds, "frame": frame(), "locked": hero.IsInputLocked,
		"transitioning": flow.IsTransitioning})
	# Переход сброшен до этого сигнала (IsTransitioning уже false): убиваем на первом снятии затемнения.
	if kill_stage == "fade_in" and not to_black and not hero.IsDead:
		kill_hero()

func on_leaving(side: int) -> void:
	at_leaving = world_snapshot()
	corpse_at_leaving = corpse != null and is_instance_valid(corpse) and corpse.is_inside_tree()
	events.append({"kind": "leaving", "side": side, "frame": frame(), "iteration": nav_iteration(), "locked": hero.IsInputLocked,
		"phase": flow.TransitionPhaseId})
	if kill_stage == "leaving":
		kill_hero()

func on_entered(depth: int, entry: int) -> void:
	at_entered = world_snapshot()
	events.append({"kind": "entered", "depth": depth, "entry": entry, "frame": frame(), "locked": hero.IsInputLocked,
		"hero_at_entry": flat(hero.global_position).distance_to(flat(flow.CurrentRoom.GetEntryPoint(entry).global_position))})
	if kill_stage == "entered":
		kill_hero()

func on_wave_started(wave: int, total: int) -> void:
	events.append({"kind": "wave", "wave": wave, "frame": frame(), "iteration": nav_iteration(), "locked": hero.IsInputLocked,
		"transitioning": flow.IsTransitioning, "world": world_snapshot()})

func on_wave_cleared(wave: int, total: int) -> void:
	cleared_frames[wave] = frame()

func on_exits_opened() -> void:
	opened_frames.append(frame())

func on_spawned(enemy) -> void:
	if spawner.IsSummoned(enemy):
		summoned.append(enemy)
	else:
		wave_enemies.append(enemy)

func on_lost() -> void:
	run_lost += 1

func on_won() -> void:
	run_won += 1

# Каждая сцена грузится один раз и держится до конца сценария (CLAUDE.md, «Проверено на шаге 7»).
var _scenes := {}
func scene(path: String) -> PackedScene:
	if not _scenes.has(path):
		_scenes[path] = load(path)
	return _scenes[path]

func kill_hero() -> void:
	if hud != null:
		death_alpha = hud.Fade.Alpha
	hero.Health.TakeDamage(100000000.0)

func log_alpha() -> void:
	if hud != null and is_instance_valid(hud):
		alpha_log[frame()] = hud.Fade.Alpha

# Непрозрачность затемнения через n кадров физики после кадра f (последняя записанная к тому кадру).
func alpha_at(f: int) -> float:
	for back in 4:
		if alpha_log.has(f - back):
			return alpha_log[f - back]
	return -1.0

# ---------- Помощники ----------

func of_kind(kind: String) -> Array:
	var res := []
	for e in events:
		if e.kind == kind:
			res.append(e)
	return res

func alive(list: Array) -> Array:
	var res := []
	for e in list:
		if is_instance_valid(e) and not e.IsDead:
			res.append(e)
	return res

# Бот выбора: без «Запаса здоровья» и «Дополнительной жизни» (ломают бессмертие героя), из применяемых — не лечение.
func bot_pick() -> String:
	for a in rc.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life" and a.Id != "heal":
			return a.Id
	return rc.CurrentChoice[0].Id

func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(bot_pick())
		await frames(1)

# Убивает врагов волны (не призванных и не добавленных сценарием), пока волна идёт.
func clear_room() -> int:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive(wave_enemies):
			e.Health.TakeDamage(10000000.0)
		for e in alive(summoned):
			e.Health.TakeDamage(10000000.0)
		await physics_frame
		guard += 1
	return guard

func doors_open() -> int:
	var n := 0
	for side in [1, 2, 3, 4]:
		if flow.CurrentRoom.GetDoor(side).StateId == 2:
			n += 1
	return n

# Точка в inward метрах от стены двери внутрь, напротив середины проёма. Зона двери заходит на 1 м внутрь.
func door_point(side: int, inward: float) -> Vector3:
	var door: Node3D = flow.CurrentRoom.GetDoor(side)
	return flat(door.global_position) + INWARD[side] * inward

func keep_hero_alive() -> void:
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()

func connect_signals() -> void:
	rc.WaveStarted.connect(on_wave_started)
	rc.WaveCleared.connect(on_wave_cleared)
	rc.EnemySpawned.connect(on_spawned)
	rc.RunLost.connect(on_lost)
	rc.RunWon.connect(on_won)
	flow.FadeRequested.connect(on_fade)
	flow.RoomLeaving.connect(on_leaving)
	flow.RoomEntered.connect(on_entered)
	flow.ExitsOpened.connect(on_exits_opened)

func bind_nodes() -> void:
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	loot = sc.get_node("LootController")
	spawner = rc.get_node("WaveSpawner")
	hud = sc.get_node_or_null("HudRoot")
	if not process_frame.is_connected(log_alpha):
		process_frame.connect(log_alpha)

func save_path(name: String) -> void:
	var tmp := OS.get_environment("CHECKS_TMP")
	if tmp != "":
		session.SavePath = tmp.path_join(name)

# Главная сцена с выбором уровня через Session (уровень есть в списке Main).
func start_selected(level_id: String) -> void:
	ok(session.TrySelectRun(level_id, 1), "Session: выбран уровень %s" % level_id)
	change_scene_to_file(SCENE)
	await frames(6)
	sc = current_scene
	bind_nodes()

# Главная сцена с уровнем сцены по умолчанию: уровня нет в списке Main. До входа в дерево — закрытые [Export]-поля.
func start_custom(level_path: String, abilities_pool) -> void:
	var packed: PackedScene = scene(SCENE)
	sc = packed.instantiate()
	sc.set("_defaultLevel", load(level_path))
	sc.set("_endlessSeed", 4242)
	if abilities_pool != null:
		sc.get_node("Run/Abilities").set("_pool", abilities_pool)
	root.add_child(sc)
	# Враги кладут снаряды в текущую сцену (Enemy.AddToWorld): она должна быть Main, как в игре.
	current_scene = sc
	await frames(6)
	bind_nodes()

# Двери текущей комнаты открылись, герой входит в первый выход; ждём начала волны новой комнаты.
func go_next(limit: int = 240) -> bool:
	var depth: int = flow.Depth
	await wait_until(func(): return flow.OpenExits.size() > 0, 60)
	var side: int = flow.CurrentRoom.Exits[0]
	hero.global_position = door_point(side, 1.0)
	return await wait_until(func(): return flow.Depth == depth + 1 and rc.State == 1 and not flow.IsTransitioning, limit)

# ---------- Проверка одного перехода ----------

# Сигналы перехода в комнату depth: от FadeRequested(true) до WaveStarted.
func check_transition(depth: int, side: int, old_room) -> void:
	if of_kind("leaving").size() < depth - 1 or of_kind("entered").size() < depth - 1 or of_kind("wave").size() < depth \
			or of_kind("fade").size() < 2 * (depth - 1):
		ok(false, "комната %d: переход не прошёл целиком (сигналов: %d)" % [depth, events.size()])
		return
	var fades_out := []
	var fades_in := []
	for e in of_kind("fade"):
		if e.to_black:
			fades_out.append(e)
		else:
			fades_in.append(e)
	var fo: Dictionary = fades_out[depth - 2]
	var fi: Dictionary = fades_in[depth - 2]
	var l: Dictionary = of_kind("leaving")[depth - 2]
	var en: Dictionary = of_kind("entered")[depth - 2]
	var w: Dictionary = of_kind("wave")[depth - 1]
	var t_out: float = flow.FadeOutSeconds
	var t_in: float = flow.FadeInSeconds
	var out_frames := int(round(t_out * 60.0))
	ok(l.side == side and en.depth == depth and flow.Depth == depth and en.entry == OPPOSITE[side],
		"комната %d: вышли через %d, вошли с %d" % [depth, l.side, en.entry])
	ok(fo.seconds == t_out and fi.seconds == t_in and t_out > 0.0 and t_in > 0.0,
		"  затемнение %.2f с и снятие %.2f с — из данных потока" % [fo.seconds, fi.seconds])
	ok(fo.transitioning and not fo.locked, "  FadeRequested(true) — первым, до блокировки ввода")
	# HUD темнеет за t секунд: смена раньше — комната сменится на глазах. Допуск — кадр.
	ok(l.frame - fo.frame >= out_frames - 1 and en.frame - fo.frame >= out_frames - 1,
		"  смена не раньше %.2f с после FadeRequested(true): %d кадров, не меньше %d" % [t_out, l.frame - fo.frame, out_frames - 1])
	ok(l.frame - fo.frame == out_frames, "  смена через %.2f с затемнения: %d кадров (ждали %d)" % [t_out, l.frame - fo.frame, out_frames])
	ok(l.locked and en.locked and fi.locked, "  ввод заблокирован от затемнения до его снятия")
	ok(en.frame == l.frame and l.phase == 1, "  RoomLeaving и RoomEntered в одном кадре физики (%d)" % l.frame)
	ok(en.hero_at_entry < 0.05, "  герой на точке входа (%.3f м)" % en.hero_at_entry)
	# Настоящий HUD: затемнение растёт к смене, к смене почти чёрное; со снятием падает к 0 уже в бою.
	var a_start := alpha_at(fo.frame)
	var a_mid := alpha_at(fo.frame + out_frames / 2)
	var a_change := alpha_at(l.frame)
	var in_frames := int(round(t_in * 60.0))
	# Снятие затемнения идёт уже в бою: ждём его конца (переход в этот момент только что кончился).
	while frame() < fi.frame + in_frames + 4:
		await physics_frame
	var a_in_mid := alpha_at(fi.frame + in_frames / 2)
	var a_after := alpha_at(fi.frame + in_frames + 2)
	ok(a_start < 0.2 and a_mid > a_start and a_mid < a_change and a_change >= 0.9,
		"  HUD: затемнение растёт %.2f → %.2f → %.2f к смене" % [a_start, a_mid, a_change])
	ok(a_in_mid > 0.05 and a_in_mid < a_change and a_after <= 0.02,
		"  HUD: со снятием и волной падает %.2f → %.2f → %.2f" % [a_change, a_in_mid, a_after])
	ok(fi.frame > en.frame and w.iteration > l.iteration, "  снятие затемнения после роста итерации карты: %d → %d" % [l.iteration, w.iteration])
	ok(w.frame == fi.frame and w.wave == depth and not w.locked and not w.transitioning,
		"  в том же кадре блокировка снята и началась волна %d" % w.wave)
	var stage: Node3D = sc.get_node("Stage")
	ok(stage.get_child_count() == 1 and stage.get_child(0) == flow.CurrentRoom and not is_instance_valid(old_room),
		"  под Stage одна новая комната, старая освобождена")
	var ww: Dictionary = w.world
	ok(ww.enemies == 0 and ww.projectiles == 0 and ww.pickups == 0 and ww.stray == 0,
		"  к началу волны мир пуст: %s" % [ww])
	ok(doors_open() == 0 and flow.TransitionPhaseId == 0, "  в бою все двери закрыты, перехода нет")

# ---------- Режимы ----------

func run() -> void:
	root.size = Vector2i(1152, 648)
	session = root.get_node("Session")
	save_path("endless_flow_save.json")
	match mode:
		"rooms":
			await run_rooms()
		"death":
			await run_death()
		"pool":
			await run_pool()
		"boss":
			await run_boss()
		"many":
			await run_many()
		_:
			ok(false, "неизвестный режим %s" % mode)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

func run_rooms() -> void:
	await start_selected(LEVEL_STUB)
	keep_hero_alive()
	connect_signals()
	ok(flow.IsSetUp and flow.Depth == 1 and flow.TransitionPhaseId == 0, "поток: комната 1, перехода нет")
	await finish_choices()
	await wait_until(func(): return rc.State == 1, 10)
	ok(rc.State == 1 and rc.CurrentWave == 1, "волна 1 идёт")

	print("== Комната 1 → 2: герой в 4 м от двери при открытии сам не уходит")
	var room: Node = flow.CurrentRoom
	await clear_room()
	var side: int = room.Exits[0]
	hero.global_position = door_point(side, 4.0)
	await finish_choices()
	await wait_until(func(): return doors_open() > 0, 30)
	await frames(60)
	ok(doors_open() == room.Exits.size() and flow.Depth == 1 and not flow.IsTransitioning and of_kind("fade").is_empty(),
		"выходы открыты, герой в 4 м от двери: перехода нет (Depth %d)" % flow.Depth)
	hero.global_position = door_point(side, 1.0)
	var moved := await wait_until(func(): return flow.Depth == 2 and rc.State == 1 and not flow.IsTransitioning, 240)
	ok(moved, "герой вошёл в зону двери: комната 2")
	await check_transition(2, side, room)

	print("== Враги второй комнаты доходят до героя")
	var hp: float = hero.Health.Current
	var hit := await wait_until(func(): return hero.Health.Current < hp, 1800)
	var near := 99.0
	for e in alive(wave_enemies):
		near = minf(near, flat(e.global_position).distance_to(flat(hero.global_position)))
	ok(hit and near < 3.0, "враги дошли и ударили (ближайший в %.1f м)" % near)

	print("== Комната 2 → 3: герой в зоне двери при открытии уходит и не застревает")
	room = flow.CurrentRoom
	await clear_room()
	side = room.Exits[0]
	hero.global_position = door_point(side, 1.0)
	var fades_before := of_kind("fade").size()
	await frames(20)
	ok(flow.Depth == 2 and of_kind("fade").size() == fades_before, "до выбора способности дверь закрыта: герой в зоне не уходит")
	await finish_choices()
	var opened_at: int = frame()
	moved = await wait_until(func(): return flow.Depth == 3 and rc.State == 1 and not flow.IsTransitioning, 240)
	var fo: Dictionary = of_kind("fade")[fades_before] if of_kind("fade").size() > fades_before else {"to_black": false, "frame": 99999}
	ok(moved and fo.to_black and fo.frame - opened_at <= 5, "переход начался через %d кадров после открытия" % (fo.frame - opened_at))
	await check_transition(3, side, room)

	print("== Комната 3 → 4: очистка мира")
	room = flow.CurrentRoom
	# Лучник, маг и скелет не из волны: заход их не считает, волна кончится без них.
	var extras := []
	for path in [ARCHER, MAGE, MINION]:
		var e = scene(path).instantiate()
		e.Setup(hero)
		# Корень врагов стоит в начале координат: локальная позиция до входа в дерево — она же мировая.
		e.position = Vector3(-10 + extras.size() * 4.0, 0, -8)
		sc.get_node("Enemies").add_child(e)
		extras.append(e)
	await clear_room()
	await finish_choices()
	await wait_until(func(): return doors_open() > 0, 30)
	# Стрелы лучника и удары мага сами ложатся в корень сцены (Enemy.AddToWorld).
	var flying := await wait_until(func(): return stray_count() >= 1, 900)
	ok(flying, "враги кладут снаряды и удары по площади в корень сцены: %d" % stray_count())
	# Хвосты, которые точно лежат в кадре ухода: снаряд в корне сцены и в Projectiles, зелье мимо добычи.
	sc.add_child(scene(HERO_PROJECTILE).instantiate())
	sc.get_node("Projectiles").add_child(scene(HERO_PROJECTILE).instantiate())
	var potion = scene(POTION).instantiate()
	potion.position = Vector3(8, 0, 8)
	sc.get_node("Pickups").add_child(potion)
	# Свежий труп: скелет только что убит, клип смерти ещё идёт.
	corpse = extras[2]
	corpse.Health.TakeDamage(10000000.0)
	await frames(1)
	ok(is_instance_valid(corpse) and corpse.IsDead and corpse.is_inside_tree(), "труп скелета лежит (клип смерти идёт)")
	side = room.Exits[0]
	hero.global_position = door_point(side, 1.0)
	moved = await wait_until(func(): return flow.Depth == 4 and rc.State == 1 and not flow.IsTransitioning, 240)
	ok(moved, "комната 4")
	ok(at_leaving.enemies >= 3 and corpse_at_leaving and at_leaving.stray >= 1 and at_leaving.projectiles >= 1 and at_leaving.pickups >= 1,
		"в кадре ухода в мире хвосты прошлой комнаты (лучник, маг, труп): %s" % [at_leaving])
	ok(at_entered.enemies == 0 and at_entered.projectiles == 0 and at_entered.pickups == 0 and at_entered.stray == 0
		and at_entered.stage == 1 and at_entered.roots, "в кадре входа мир пуст, корни на месте: %s" % [at_entered])
	await frames(2)
	var freed := true
	for e in extras:
		freed = freed and not is_instance_valid(e)
	ok(freed and not is_instance_valid(potion), "лучник, маг, труп и зелье освобождены")
	await check_transition(4, side, room)

	print("== Комната 4 → 5")
	room = flow.CurrentRoom
	await clear_room()
	await finish_choices()
	side = room.Exits[0]
	moved = await go_next()
	ok(moved, "комната 5")
	await check_transition(5, side, room)
	ok(of_kind("leaving").size() == 4 and of_kind("entered").size() == 4 and of_kind("wave").size() == 5,
		"пять комнат подряд: уходов %d, входов %d, волн %d" % [of_kind("leaving").size(), of_kind("entered").size(), of_kind("wave").size()])

	print("== Смерть героя после очистки: подписки убранных врагов сняты")
	kill_hero()
	await frames(10)
	ok(rc.State == 4 and run_lost == 1 and run_won == 0, "заход кончен смертью (State %d)" % rc.State)

func run_death() -> void:
	if not DEATH_STAGES.has(stage_arg):
		ok(false, "неизвестный этап смерти «%s», нужен один из %s" % [stage_arg, DEATH_STAGES])
		return
	await start_selected(LEVEL_STUB)
	keep_hero_alive()
	connect_signals()
	print("== Смерть героя на этапе %s" % stage_arg)
	await finish_choices()
	await wait_until(func(): return rc.State == 1, 10)
	await clear_room()
	await finish_choices()
	await wait_until(func(): return doors_open() > 0, 30)
	var old_room: Node = flow.CurrentRoom
	if stage_arg in ["leaving", "entered", "fade_in"]:
		kill_stage = stage_arg
	hero.global_position = door_point(old_room.Exits[0], 1.0)
	match stage_arg:
		"fade":
			await wait_until(func(): return flow.TransitionPhaseId == 1, 60)
			await frames(5)
			ok(flow.TransitionPhaseId == 1 and of_kind("leaving").is_empty() and of_kind("fade").size() == 1,
				"посреди плавного затемнения: смены ещё не было, снятия тоже")
			kill_hero()
		"nav":
			# Сигнал physics_frame приходит до _physics_process узлов: поток ещё ждёт карту в этом кадре.
			await wait_until(func(): return flow.TransitionPhaseId == 2, 120)
			ok(flow.TransitionPhaseId == 2 and of_kind("entered").size() == 1, "ждём навигацию новой комнаты")
			kill_hero()
		_:
			ok(true, "смерть в обработчике сигнала перехода")
	await wait_until(func(): return rc.State == 4, 120)
	var fades := of_kind("fade")
	ok(rc.State == 4 and run_lost == 1 and hero.IsDead, "заход кончен смертью (State %d)" % rc.State)
	ok(not flow.IsTransitioning and flow.TransitionPhaseId == 0, "переход сброшен")
	var unfades := 0
	for f in fades:
		if not f.to_black:
			unfades += 1
	ok(fades.size() == 2 and fades[0].to_black and not fades[1].to_black and unfades == 1,
		"за переход одно затемнение и ровно одно его снятие, последним (снятий %d, всего %d)" % [unfades, fades.size()])
	# Смерть снимает затемнение сразу (0 с); в обработчике снятия затемнения она уже ничего не шлёт.
	var expected_seconds: float = flow.FadeInSeconds if stage_arg == "fade_in" else 0.0
	# Настоящий HUD: смерть снимает затемнение; посреди плавного затемнения экран не чёрный и не прозрачный.
	var a_end: float = hud.Fade.Alpha if hud != null else -1.0
	if stage_arg == "fade":
		ok(death_alpha > 0.05 and death_alpha < 0.95 and a_end == 0.0,
			"HUD: смерть посреди затемнения (%.2f) — экран сразу прозрачный (%.2f)" % [death_alpha, a_end])

	ok(fades.size() == 2 and fades[1].seconds == expected_seconds and fades[0].seconds == flow.FadeOutSeconds,
		"затемнение %.2f с, снятие %.2f с (ждали %.2f)" % [fades[0].seconds if fades.size() > 0 else -1.0,
			fades[1].seconds if fades.size() > 1 else -1.0, expected_seconds])
	ok(hero.IsInputLocked, "блокировка ввода мёртвого героя осталась")
	var expected_depth := 1 if stage_arg in ["fade", "leaving"] else 2
	ok(flow.Depth == expected_depth and sc.get_node("Stage").get_child_count() == 1,
		"комната %d (ждали %d), под Stage одна комната" % [flow.Depth, expected_depth])
	if expected_depth == 1:
		ok(flow.CurrentRoom == old_room and of_kind("entered").is_empty(), "смены не было: старая комната осталась")
	else:
		ok(flow.CurrentRoom != old_room and of_kind("entered").size() == 1, "смена прошла, новая комната стоит")
	await frames(180)
	if stage_arg != "fade":
		a_end = hud.Fade.Alpha if hud != null else -1.0
		ok(a_end <= 0.02, "HUD: после смерти затемнения нет (%.2f, в момент смерти %.2f)" % [a_end, death_alpha])
	ok(of_kind("wave").size() == 1 and rc.CurrentWave == 1 and spawner.PendingCount == 0,
		"волна новой комнаты не началась (волн %d, ждут появления %d)" % [of_kind("wave").size(), spawner.PendingCount])
	ok(of_kind("leaving").size() <= 1 and flow.Depth == expected_depth and rc.State == 4, "после смерти новых переходов нет")
	ok(run_won == 0, "RunWon не пришёл")

func run_pool() -> void:
	# Набор из одной обычной способности с одним взятием: перед волной 1 выбора нет (применяемых нет), после
	# комнаты 1 — выбор, дальше пул исчерпан.
	var crit = load(CRIT).duplicate()
	crit.MaxTakes = 1
	var pool = load("res://features/abilities/AbilityPoolDef.cs").new()
	pool.Id = "endless_flow_pool"
	pool.Abilities.append(crit)
	await start_custom(LEVEL_QUICK, pool)
	keep_hero_alive()
	connect_signals()
	ok(rc.Level.Id == "endless_stub_quick" and flow.IsSetUp, "уровень %s, поток настроен" % rc.Level.Id)
	await wait_until(func(): return rc.State == 1, 10)
	# WaveStarted(1) пришёл внутри StartRun (Main._Ready), до подписки сценария: смотрим состояние захода.
	ok(rc.State == 1 and rc.CurrentWave == 1 and not rc.IsChoosingAbility, "выбора перед волной 1 нет: волна 1 сразу")

	print("== Комната 1: выбор есть")
	await clear_room()
	ok(rc.State == 2 and rc.IsChoosingAbility and opened_frames.is_empty(), "после зачистки — выбор, двери закрыты")
	await finish_choices()
	await wait_until(func(): return opened_frames.size() == 1, 30)
	ok(opened_frames.size() == 1, "после выбора выходы открыты")
	ok(await go_next(), "комната 2")

	for depth in [2, 3]:
		print("== Комната %d: пул исчерпан" % depth)
		var before := opened_frames.size()
		await clear_room()
		ok(rc.State == 2 and not rc.IsChoosingAbility, "  после зачистки выбора нет")
		ok(opened_frames.size() == before + 1 and opened_frames[before] == cleared_frames.get(depth, -1),
			"  выходы открылись в кадре зачистки (зачистка %d, открытие %d)" % [cleared_frames.get(depth, -1), opened_frames[before] if opened_frames.size() > before else -1])
		ok(await go_next(), "  заход идёт дальше: комната %d, волна %d" % [flow.Depth, rc.CurrentWave])

func run_boss() -> void:
	await start_custom(LEVEL_BOSS, null)
	keep_hero_alive()
	connect_signals()
	ok(rc.Level.Id == "endless_stub_boss" and rc.Level.Endless.BossPeriod == 2, "уровень %s, период босса %d" % [rc.Level.Id, rc.Level.Endless.BossPeriod])
	await finish_choices()
	await wait_until(func(): return rc.State == 1, 10)
	await clear_room()
	await finish_choices()
	ok(await go_next(), "комната 2 — комната босса")

	print("== Комната 2: босс и призванные")
	var boss = null
	await wait_until(func():
		for e in wave_enemies:
			if is_instance_valid(e) and e.Def.IsBoss: return true
		return false, 600)
	for e in wave_enemies:
		if is_instance_valid(e) and e.Def.IsBoss: boss = e
	ok(boss != null, "босс появился")
	if boss == null:
		return
	var got_summons := await wait_until(func(): return alive(summoned).size() > 0, 60 * 20)
	ok(got_summons, "призванные появились: %d" % alive(summoned).size())
	boss.Health.TakeDamage(100000000.0)
	await frames(30)
	ok(rc.State == 1 and rc.EnemiesRemaining > 0 and not cleared_frames.has(2),
		"босс мёртв, призванные живы (%d): волна идёт, осталось %d" % [alive(summoned).size(), rc.EnemiesRemaining])
	await clear_room()
	ok(rc.State == 2 and cleared_frames.has(2) and flow.RoomsCleared == 2, "призванные убиты: комната босса зачищена")
	await finish_choices()

	print("== После босса заход идёт дальше")
	ok(await go_next(), "комната 3, волна %d" % rc.CurrentWave)
	var bosses := 0
	await frames(120)
	for e in wave_enemies:
		if is_instance_valid(e) and e.Def.IsBoss and not e.IsDead: bosses += 1
	ok(rc.CurrentWave == 3 and bosses == 0, "в комнате 3 босса нет")
	var w: Dictionary = of_kind("wave")[2]
	ok(w.world.enemies == 0 and w.world.stray == 0, "после комнаты босса мир пуст: %s" % [w.world])

func run_many() -> void:
	await start_custom(LEVEL_QUICK, null)
	keep_hero_alive()
	connect_signals()
	ok(rc.Level.Id == "endless_stub_quick", "уровень %s" % rc.Level.Id)
	await finish_choices()
	await wait_until(func(): return rc.State == 1, 10)
	var nodes := []
	var orphans := []
	var all_clean := true
	var all_moved := true
	var dirty := []
	for i in 30:
		await clear_room()
		await finish_choices()
		# Хвосты комнаты: добыча, снаряд героя, подбор мимо добычи.
		loot.DropFor("elite_warrior", Vector3(-8, 0, 6))
		sc.get_node("Projectiles").add_child(scene(HERO_PROJECTILE).instantiate())
		sc.add_child(scene(HERO_PROJECTILE).instantiate())
		sc.get_node("Pickups").add_child(scene(POTION).instantiate())
		await frames(2)
		var moved := await go_next()
		all_moved = all_moved and moved
		var w: Dictionary = of_kind("wave")[of_kind("wave").size() - 1]
		var ww: Dictionary = w.world
		if not (ww.enemies == 0 and ww.projectiles == 0 and ww.pickups == 0 and ww.stray == 0 and ww.stage == 1):
			all_clean = false
			dirty.append([i + 2, ww])
		nodes.append(Performance.get_monitor(Performance.OBJECT_NODE_COUNT))
		orphans.append(Performance.get_monitor(Performance.OBJECT_ORPHAN_NODE_COUNT))
	ok(all_moved and flow.Depth == 31 and of_kind("wave").size() == 31, "30 переходов подряд: комната %d" % flow.Depth)
	ok(all_clean, "после каждой смены мир пуст: %s" % [dirty])
	# Число узлов к началу волны: с 10-го перехода не растёт (раньше берутся способности, у части свои узлы).
	var tail := nodes.slice(9)
	ok(tail.max() - tail.min() <= 10 and nodes[nodes.size() - 1] <= nodes[9] + 10,
		"узлов к началу волны с 10-го перехода: %d…%d (последний %d)" % [tail.min(), tail.max(), nodes[nodes.size() - 1]])
	ok(orphans.max() == orphans.min(), "узлов-сирот не прибавляется: %s…%s" % [orphans.min(), orphans.max()])
	print("узлы: ", nodes)
	print("сироты: ", orphans)
