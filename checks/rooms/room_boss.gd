extends SceneTree

# Бой с боссом в настоящей комнате набора игры («Зал склепа»): дойдут ли босс и его призванные до героя по сетке
# комнаты, не застревая у дверей и декораций.
# Уровень собирается в сценарии: копия data/levels/endless/endless_stub_boss.tres (правила stub_boss_rules: босс
# каждые 2 комнаты, комната 2 — один босс) с набором комнат игры data/rooms/room_pool.tres. Главная сцена создаётся
# сценарием с этим уровнем по умолчанию, как в run/endless_flow (режим boss). Файлы данных не меняются.
# Комната 1 зачищается, герой входит в выход; в комнате 2 появляется босс, затем призванные. Герой (бессмертный,
# ввод заблокирован) по очереди стоит: у южной точки входа, у точки входа комнаты, перед каждой дверью выхода (в 2 м
# от стены), за двумя гробницами. На каждой стоянке:
#   - «дошёл» — враг подошёл к герою по горизонтали не дальше REACH м или упёрся в толпу у героя (вплотную к
#     дошедшему врагу);
#   - «застрял» — враг жив, все последние STUCK_FRAMES кадров (2 с) в погоне (состояние Chase/BossChase), дальше
#     REACH от героя и сдвинулся меньше чем на 0,2 м. Приёмы босса (рывок, удар по площади, призыв) и удар — не
#     погоня: отсчёт начинается заново. Где застрял: у стены или декорации (тело слоя world рядом с капсулой) —
#     провал; в толпе (вплотную другой враг, в том числе зажат между декорацией и соседом) — записывается в журнал,
#     это поведение толпы, а не комнаты; на открытом месте — провал.
# Стоянка кончается, когда до героя дошли все живые враги (не раньше чем через 2 с), или по пределу PHASE_FRAMES.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/rooms/room_boss.gd"

const SCENE := "res://app/main.tscn"
const LEVEL_BOSS := "res://data/levels/endless/endless_stub_boss.tres"
const GAME_POOL := "res://data/rooms/room_pool.tres"
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
const SIDE_NAMES := {1: "север", 2: "восток", 3: "юг", 4: "запад"}
const REACH := 4.0
const STUCK_FRAMES := 120
const STUCK_MOVE := 0.2
const MIN_PHASE_FRAMES := 120
const PHASE_FRAMES := 60 * 25

var failures := 0
var checks := 0

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var spawner: Node
var wave_enemies := []
var summoned := []

func _initialize() -> void:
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

func hdist(a: Vector3, b: Vector3) -> float:
	return flat(a).distance_to(flat(b))

func on_spawned(enemy) -> void:
	if spawner.IsSummoned(enemy):
		summoned.append(enemy)
	else:
		wave_enemies.append(enemy)

func alive(list: Array) -> Array:
	var res := []
	for e in list:
		if is_instance_valid(e) and not e.IsDead:
			res.append(e)
	return res

func bot_pick() -> String:
	for a in rc.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life" and a.Id != "heal":
			return a.Id
	return rc.CurrentChoice[0].Id

func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(bot_pick())
		await frames(1)

func clear_room() -> void:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive(wave_enemies) + alive(summoned):
			e.Health.TakeDamage(10000000.0)
		await physics_frame
		guard += 1

func in_chase(e) -> bool:
	var state = e.StateMachine.Current
	return state != null and String(state.name).ends_with("Chase")

func enemy_name(e) -> String:
	return ("босс" if e.Def.IsBoss else "призванный") + "#%d" % (e.get_instance_id() % 1000)

# Где стоит застрявший враг: у тела слоя world (стена, декорация, заслонка двери), вплотную к другому врагу или на
# открытом месте. Шар на высоте 1,2 м радиусом капсулы + 0,3 м пола не касается.
func stuck_place(e) -> String:
	var radius: float = (e.get_node("CollisionShape3D").shape as CapsuleShape3D).radius
	var q := PhysicsShapeQueryParameters3D.new()
	var ball := SphereShape3D.new()
	ball.radius = radius + 0.3
	q.shape = ball
	q.transform = Transform3D(Basis(), flat(e.global_position) + Vector3(0, 1.2, 0))
	q.collision_mask = 1
	var at_world: bool = not e.get_world_3d().direct_space_state.intersect_shape(q, 4).is_empty()
	var in_crowd := false
	for o in alive(wave_enemies) + alive(summoned):
		if o != e:
			var r2: float = (o.get_node("CollisionShape3D").shape as CapsuleShape3D).radius
			if hdist(o.global_position, e.global_position) <= radius + r2 + 0.3:
				in_crowd = true
	if in_crowd:
		return "в толпе" + (" у декорации" if at_world else "")
	return "у стены или декорации" if at_world else "на открытом месте"

# Толпа у героя: враг вплотную (радиусы капсул + 0,3 м) к дошедшему тоже дошёл — дальше его не пускают тела
# соседей, а не комната. У стены вокруг героя помещается полкольца, и босс с призванными встают вторым рядом.
func mark_crowd(reached: Dictionary, by_crowd: Dictionary) -> void:
	var grew := true
	while grew:
		grew = false
		for e in alive(wave_enemies) + alive(summoned):
			if reached.has(e):
				continue
			var r: float = (e.get_node("CollisionShape3D").shape as CapsuleShape3D).radius
			for o in reached:
				if is_instance_valid(o) and not o.IsDead:
					var r2: float = (o.get_node("CollisionShape3D").shape as CapsuleShape3D).radius
					if hdist(o.global_position, e.global_position) <= r + r2 + 0.3:
						reached[e] = true
						by_crowd[e] = true
						grew = true
						break

# Одна стоянка героя: следит за всеми живыми врагами, пока все не дойдут или не выйдет предел.
func stand(label: String, at: Vector3) -> Dictionary:
	hero.SetInputLocked(true)
	hero.global_position = at
	hero.velocity = Vector3.ZERO
	var reached := {}
	var by_crowd := {}
	var tracked := {}
	var history := {}     # враг → позиции за последние кадры
	var stuck := []
	var crowd := []
	var f := 0
	while f < PHASE_FRAMES:
		await physics_frame
		f += 1
		var all_reached := true
		var any := false
		mark_crowd(reached, by_crowd)
		for e in alive(wave_enemies) + alive(summoned):
			any = true
			tracked[e] = true
			var p: Vector3 = e.global_position
			var d := hdist(p, hero.global_position)
			if d <= REACH:
				reached[e] = true
			if not reached.has(e):
				all_reached = false
			var h: Array = history.get(e, [])
			if not in_chase(e):
				h.clear()
			h.append(p)
			if h.size() > STUCK_FRAMES:
				h.pop_front()
			history[e] = h
			if in_chase(e) and d > REACH and h.size() == STUCK_FRAMES and hdist(h[0], p) < STUCK_MOVE:
				var where := stuck_place(e)
				var line := "%s в (%.1f, %.1f), до героя %.1f м, %s" % [enemy_name(e), p.x, p.z, d, where]
				if where.begins_with("в толпе"):
					crowd.append(line)
				else:
					stuck.append(line)
				h.clear()
		if any and all_reached and f >= MIN_PHASE_FRAMES:
			break
		if rc.State != 1:
			break
	var missed := []
	for e in alive(wave_enemies) + alive(summoned):
		if not reached.has(e):
			missed.append("%s в (%.1f, %.1f)" % [enemy_name(e), e.global_position.x, e.global_position.z])
	var res := {"label": label, "tracked": tracked.size(), "reached": reached.size(), "missed": missed,
		"stuck": stuck, "crowd": crowd, "by_crowd": by_crowd.size(), "seconds": f / 60.0}
	print("  %s (%.1f, %.1f): врагов %d, дошли %d (из них упёрлись в толпу у героя %d) за %.1f с, не дошли %s, застревания %s, задержки в толпе %s"
		% [label, at.x, at.z, res.tracked, res.reached, res.by_crowd, res.seconds, missed, stuck, crowd])
	return res

func run() -> void:
	var level: Resource = load(LEVEL_BOSS).duplicate()
	level.Id = "room_boss_check"
	level.Rooms = load(GAME_POOL)
	var errors: Array = level.Rooms.Validate(level.Endless.ExitCountWeights)
	ok(errors.is_empty() and level.Endless.BossPeriod == 2, "уровень проверки: набор игры, период босса %d, Validate %s" % [level.Endless.BossPeriod, errors])

	sc = load(SCENE).instantiate()
	sc.set("_defaultLevel", level)
	sc.set("_endlessSeed", 4242)
	root.add_child(sc)
	current_scene = sc
	await frames(6)
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	spawner = rc.get_node("WaveSpawner")
	hero.Health.SetMaxHealth(1000000000.0)
	hero.Health.Restore()
	rc.EnemySpawned.connect(on_spawned)

	await finish_choices()
	await wait_until(func(): return rc.State == 1, 60)
	await clear_room()
	await finish_choices()
	await wait_until(func(): return flow.OpenExits.size() > 0, 60)
	var exit_side: int = flow.CurrentRoom.Exits[0]
	hero.global_position = flat(flow.CurrentRoom.GetDoor(exit_side).global_position) + INWARD[exit_side] * 1.0
	var moved := await wait_until(func(): return flow.Depth == 2 and rc.State == 1 and not flow.IsTransitioning, 240)
	var room: Node3D = flow.CurrentRoom
	ok(moved and room.scene_file_path == "res://features/arenas/crypt_hall.tscn",
		"комната 2 (комната босса) — «Зал склепа»: %s, вход %s" % [room.scene_file_path, SIDE_NAMES.get(room.Entry, "?")])

	var boss_seen := await wait_until(func():
		for e in alive(wave_enemies):
			if e.Def.IsBoss: return true
		return false, 600)
	ok(boss_seen, "босс появился в «Зале склепа»")
	if not boss_seen:
		print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
		quit(1)
		return
	# Босс на сетке комнаты: ближайшая точка карты навигации — под ним.
	var boss = alive(wave_enemies).filter(func(e): return e.Def.IsBoss)[0]
	var map: RID = room.get_world_3d().navigation_map
	var c := NavigationServer3D.map_get_closest_point(map, boss.global_position)
	ok(hdist(c, boss.global_position) < 0.3, "босс стоит на сетке комнаты: до сетки %.2f м" % hdist(c, boss.global_position))

	var spots := [["у южного входа", room.GetEntryPoint(3).global_position]]
	if room.Entry != 3:
		spots.append(["у точки входа (%s)" % SIDE_NAMES[room.Entry], room.GetEntryPoint(room.Entry).global_position])
	for side in room.Exits:
		spots.append(["перед дверью выхода (%s)" % SIDE_NAMES[side], flat(room.GetDoor(side).global_position) + INWARD[side] * 2.0])
	spots.append(["за гробницей с северо-запада", Vector3(-8.5, 0, -6.6)])
	spots.append(["за гробницей с юго-востока", Vector3(8.5, 0, 6.6)])

	var results := []
	for s in spots:
		results.append(await stand(s[0], s[1]))
		if rc.State != 1:
			break

	var summons_total := summoned.size()
	var total_reached := 0
	var total_tracked := 0
	var missed := []
	var stuck := []
	var crowd := []
	for r in results:
		total_reached += r.reached
		total_tracked += r.tracked
		if not r.missed.is_empty():
			missed.append("%s: %s" % [r.label, r.missed])
		if not r.stuck.is_empty():
			stuck.append("%s: %s" % [r.label, r.stuck])
		crowd.append_array(r.crowd)
	ok(results.size() == spots.size(), "бой шёл на всех %d стоянках (волна не кончилась раньше): %d" % [spots.size(), results.size()])
	ok(summons_total > 0, "босс призывал: призванных за бой %d" % summons_total)
	ok(missed.is_empty(), "до героя на каждой стоянке дошли все живые враги (%d из %d): %s" % [total_reached, total_tracked, missed])
	ok(stuck.is_empty(), "никто не застрял в погоне дальше %.0f м от героя у стен, дверей и декораций: %s" % [REACH, stuck])
	print("  задержек в толпе (не провал): %d %s" % [crowd.size(), crowd])

	await clear_room()
	ok(rc.State == 2, "комната босса зачищена, заход идёт дальше")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
