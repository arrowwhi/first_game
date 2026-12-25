extends SceneTree

# Контракт комнаты (PLAN.md, шаг 14, «Правила комнат») для каждой комнаты набора игры data/rooms/room_pool.tres
# и для постоянной заглушки room_stub.tscn. На каждой комнате:
#   - размер 30 × 26 м внутри (лучи по стенам, декорации лучи пропускают), пол на 0, все тела — world, маска 0;
#   - двери по серединам стен, точки входа в 3 м от двери внутрь, не меньше 10 точек появления и для каждой стороны
#     входа не меньше 6 точек дальше 10 м от точки входа;
#   - свободно 3 м вокруг каждой точки входа и 4 × 4 м перед каждой дверью; препятствия посреди комнаты видны
#     не выше 1,5 м, их формы — не ниже 2,5 м;
#   - навигационная сетка под радиус 0,75 м, свежая (перезапекание копии даёт ту же площадь), точки появления
#     и входа на ней (до препятствия не ближе радиуса агента), пути от входов к точкам появления, проёмы вне сетки;
#   - проходимость для элиты и босса: тело с капсулой из их сцен идёт move_and_slide по пути сетки от каждой точки
#     появления до каждой точки входа и до места перед каждой дверью (двери — как в конфигурации с четырьмя);
#   - конфигурации с 2, 3 и 4 дверями (вход с юга, запада, востока; выходы только на север, запад, восток): состояния
#     всех гнёзд, вид (стена, закрыта, открыта; низкое южное гнездо), заслонки и зоны, GetOpenExits после OpenExits;
#   - три состояния двери и зона, которая ловит героя только у открытой двери (в том числе героя, который уже стоял
#     в зоне при открытии), внешний упор проёма, неверные стороны Configure.
# Набор игры проверяется RoomPoolDef.Validate с весами числа выходов из endless_rules.tres.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s <этот файл>

const STUB := "res://features/arenas/room_stub.tscn"
const GAME_POOL := "res://data/rooms/room_pool.tres"
const RULES := "res://data/levels/endless/endless_rules.tres"
# Самые крупные враги: капсула тела (CharacterBody3D) берётся из их сцен.
const WALKERS := {
	"элита": "res://features/enemies/elite/elite_warrior.tscn",
	"босс": "res://features/enemies/boss/skeleton_boss.tscn",
}
const HALF_W := 15.0   # половина ширины внутри (X)
const HALF_D := 13.0   # половина глубины внутри (Z)
const WALL := 1.0      # толщина стены
const SIDES := [1, 2, 3, 4]   # DoorSide: север, восток, юг, запад
const SIDE_NAMES := {1: "север", 2: "восток", 3: "юг", 4: "запад"}
# Направление внутрь комнаты от двери каждой стороны.
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
# Конфигурации дверей: [вход, выходы]. Вход — юг, запад или восток, выходы — только север, запад, восток.
const CONFIGS := [
	[3, [1]], [4, [2]], [2, [1]],
	[3, [2, 4]], [4, [1, 2]], [2, [1, 4]],
	[3, [1, 2, 4]],
]
const FOUR_DOORS := [3, [1, 2, 4]]
const WALK_SPEED := 6.0        # м/с — быстрее врагов: проверяется геометрия, а не ИИ
const ARRIVE := 0.5            # м по горизонтали до цели
const STUCK_FRAMES := 60       # 1 с при 60 кадрах физики
const STUCK_EPS := 0.1         # м: сдвиг меньше — стоит на месте
const FRONT_DEPTH := 1.5       # м от внутренней грани стены: «место перед дверью»

var failures := 0
var checks := 0
var walkers := {}   # имя → {radius, height, offset}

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

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

func hdist(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()

# Луч по слою world; тела декораций пропускаются: лучи меряют стены, двери и пол.
var ray_exclude: Array[RID] = []
func ray(room: Node3D, from: Vector3, to: Vector3) -> Dictionary:
	var q := PhysicsRayQueryParameters3D.create(from, to, 1, ray_exclude)
	return room.get_world_3d().direct_space_state.intersect_ray(q)

func overlaps(room: Node3D, shape: Shape3D, at: Vector3) -> Array:
	var q := PhysicsShapeQueryParameters3D.new()
	q.shape = shape
	q.transform = Transform3D(Basis.IDENTITY, at)
	q.collision_mask = 1
	return room.get_world_3d().direct_space_state.intersect_shape(q, 8)

var entered := []
func on_exit_entered(side: int) -> void:
	entered.append(side)

func run() -> void:
	print("== Набор игры")
	var pool: Resource = load(GAME_POOL)
	var rules: Resource = load(RULES)
	var errors: Array = pool.Validate(rules.ExitCountWeights)
	ok(errors.is_empty(), "RoomPoolDef.Validate набора игры с весами выходов endless_rules: %s" % [errors])
	var scenes := []
	var ids := []
	for def in pool.Rooms:
		ids.append(def.Id)
		if def.Scene != null and not scenes.has(def.Scene):
			scenes.append(def.Scene)
	ok(not scenes.is_empty() and not ids.has("room_stub"), "в наборе игры есть комнаты, заглушки среди них нет: %s" % [ids])

	for kind in WALKERS:
		var enemy: Node = load(WALKERS[kind]).instantiate()
		var cs: CollisionShape3D = enemy.get_node("CollisionShape3D")
		var capsule := cs.shape as CapsuleShape3D
		walkers[kind] = {"radius": capsule.radius, "height": capsule.height, "offset": cs.position,
			"layer": (enemy as CollisionObject3D).collision_layer, "mask": (enemy as CollisionObject3D).collision_mask}
		enemy.free()
	print("  тела: %s" % [walkers])

	var stub: PackedScene = load(STUB)
	for packed in scenes + [stub]:
		await check_room(packed)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

func collect_bodies(n: Node, out: Array) -> void:
	if n is CollisionObject3D:
		out.append(n)
	for c in n.get_children():
		collect_bodies(c, out)

func mesh_top(n: Node) -> float:
	var top := -INF
	if n is MeshInstance3D and (n as MeshInstance3D).is_visible_in_tree() and (n as MeshInstance3D).mesh:
		var a: AABB = (n as MeshInstance3D).global_transform * (n as MeshInstance3D).mesh.get_aabb()
		top = a.end.y
	for c in n.get_children():
		top = maxf(top, mesh_top(c))
	return top

func check_room(packed: PackedScene) -> void:
	var room: Node3D = packed.instantiate()
	root.add_child(room)
	await frames(3)
	var label := String(room.name)
	print("==== Комната %s (%s)" % [label, packed.resource_path])

	var deco_bodies := []
	collect_bodies(room.get_node("Decorations"), deco_bodies)
	ray_exclude.clear()
	for b in deco_bodies:
		ray_exclude.append((b as CollisionObject3D).get_rid())

	print("== Сетка свежая")
	var region: NavigationRegion3D = room.get_node("NavigationRegion3D")
	var mesh := region.navigation_mesh
	# Перезапекание копии при закрытых дверях (так сцена и печётся). Старая сетка в карте не меняется.
	var copy: NavigationMesh = mesh.duplicate()
	var source := NavigationMeshSourceGeometryData3D.new()
	NavigationServer3D.parse_source_geometry_data(copy, source, region)
	NavigationServer3D.bake_from_source_geometry_data(copy, source)
	# Сравниваются сами вершины (в ячейках сетки: по горизонтали cell_size, по высоте cell_height) и число
	# многоугольников: сдвиг препятствия меняет их, даже когда площадь почти та же.
	var keys_scene := vertex_keys(mesh)
	var keys_fresh := vertex_keys(copy)
	var differ := 0
	for i in mini(keys_scene.size(), keys_fresh.size()):
		if keys_scene[i] != keys_fresh[i]:
			differ += 1
	ok(mesh.get_polygon_count() > 0 and keys_scene == keys_fresh and mesh.get_polygon_count() == copy.get_polygon_count(),
		"%s: сетка в сцене совпадает с перезапечённой: вершин %d и %d (несовпавших по ячейке %d), многоугольников %d и %d, площадь %.2f и %.2f м²"
		% [label, keys_scene.size(), keys_fresh.size(), differ, mesh.get_polygon_count(), copy.get_polygon_count(), mesh_area(mesh), mesh_area(copy)])

	print("== Корень, размеры, тела")
	ok(room.has_method("Configure") and room.has_signal("ExitEntered") and room.SpawnPoints != null, "%s: корень — Room" % label)
	# Лучи на высоте 1 м: по осям (через закрытые двери) и в стороне от дверей (по стенам).
	var hits := []
	for offset in [0.0, 8.0, -8.0]:
		for dir in [Vector3(1, 0, 0), Vector3(-1, 0, 0)]:
			var from := Vector3(0, 1, offset)
			var h := ray(room, from, from + dir * 40.0)
			hits.append(not h.is_empty() and absf(absf(h.position.x) - HALF_W) < 0.05)
		for dir in [Vector3(0, 0, 1), Vector3(0, 0, -1)]:
			var from := Vector3(offset, 1, 0)
			var h := ray(room, from, from + dir * 40.0)
			hits.append(not h.is_empty() and absf(absf(h.position.z) - HALF_D) < 0.05)
	ok(not hits.has(false), "%s: внутри 30 × 26 м: 12 лучей упираются в стены и двери на |x| = 15, |z| = 13 (%s)" % [label, hits])
	var floor_hit := ray(room, Vector3(0, 2, 0), Vector3(0, -2, 0))
	ok(not floor_hit.is_empty() and absf(floor_hit.position.y) < 0.05, "%s: пол на высоте 0: %s" % [label, floor_hit.get("position")])
	var bodies := []
	collect_bodies(room, bodies)
	var bad_bodies := []
	for b in bodies:
		if b is StaticBody3D and (b.collision_layer != 1 or b.collision_mask != 0):
			bad_bodies.append(String(room.get_path_to(b)))
		elif not (b is StaticBody3D) and not (b is Area3D):
			bad_bodies.append(String(room.get_path_to(b)))
	ok(bad_bodies.is_empty(), "%s: все тела — StaticBody3D на слое world с маской 0 (кроме зон дверей): %s" % [label, bad_bodies])

	print("== Препятствия")
	var high := []
	var low_shape := []
	for b in deco_bodies:
		if not (b is StaticBody3D):
			continue
		var top := -INF
		var x0 := INF
		var x1 := -INF
		var z0 := INF
		var z1 := -INF
		for c in b.get_children():
			if c is CollisionShape3D and c.shape is BoxShape3D:
				var a: AABB = (c as CollisionShape3D).global_transform * AABB(-c.shape.size / 2.0, c.shape.size)
				top = maxf(top, a.end.y)
				x0 = minf(x0, a.position.x)
				x1 = maxf(x1, a.end.x)
				z0 = minf(z0, a.position.z)
				z1 = maxf(z1, a.end.z)
		if top < 2.49:
			low_shape.append(String(b.name))
		# Камера смотрит с юга: препятствие закрывает от неё то, что лежит севернее. Выше 1,5 м (до 2,2 м) можно только
		# вплотную к северной стене — за ним только стена. У западной и восточной стен севернее препятствия лежит пол,
		# там может стоять герой, поэтому они, как и южная стена, проверяются как середина комнаты.
		var at_south := z1 >= HALF_D - 0.05
		var at_north := not at_south and z0 <= -HALF_D + 0.05
		var limit := 2.2 if at_north else 1.55
		var visual := mesh_top(b)
		if visual > limit:
			high.append("%s %.2f" % [b.name, visual])
	ok(low_shape.is_empty(), "%s: формы препятствий не ниже 2,5 м (перекрывают снаряды): %s" % [label, low_shape])
	ok(high.is_empty(), "%s: препятствия видны не выше 1,5 м, у северной стены не выше 2,2 м: %s" % [label, high])

	print("== Двери по серединам стен")
	var door_ok := []
	for side in SIDES:
		var door: Node3D = room.GetDoor(side)
		var p := door.global_position
		var inward: Vector3 = INWARD[side]
		var along := absf(p.x) if side in [1, 3] else absf(p.z)
		var across := absf(p.z) if side in [1, 3] else absf(p.x)
		var half := HALF_D if side in [1, 3] else HALF_W
		# Гнездо смотрит −Z наружу: его +Z (внутрь) совпадает с направлением внутрь комнаты.
		var faces_in := door.global_transform.basis.z.normalized().dot(inward) > 0.99
		door_ok.append(along < 0.01 and absf(across - (half + WALL / 2.0)) < 0.01 and faces_in)
	ok(not door_ok.has(false), "%s: четыре гнезда дверей в серединах стен, +Z гнезда смотрит внутрь: %s" % [label, door_ok])
	var lows := []
	for side in SIDES:
		var door: Node = room.GetDoor(side)
		var low: bool = door.Low
		var parts_ok: bool = door.get_node("WallMesh/High").visible == not low and door.get_node("WallMesh/Low").visible == low \
			and door.get_node("DoorMesh/High").visible == not low and door.get_node("DoorMesh/Low").visible == low \
			and door.get_node("OpenMesh/High").visible == not low and door.get_node("OpenMesh/Low").visible == low
		lows.append(low == (side == 3) and parts_ok)
	ok(not lows.has(false), "%s: южное гнездо низкое, остальные высокие, вид по высоте: %s" % [label, lows])
	var low_top := mesh_top(room.GetDoor(3))
	ok(low_top < 1.5, "%s: вид южного гнезда не выше 1,5 м: %.2f" % [label, low_top])

	print("== Точки входа")
	var entry_ok := []
	for side in SIDES:
		var door: Node3D = room.GetDoor(side)
		var entry: Node3D = room.GetEntryPoint(side)
		var inward: Vector3 = INWARD[side]
		# От внутренней грани стены (полтолщины от середины стены) — 3 м внутрь.
		var want := flat(door.global_position) + inward * (WALL / 2.0 + 3.0)
		entry_ok.append(entry != null and flat(entry.global_position).distance_to(want) < 0.01 and absf(entry.global_position.y) < 0.01)
	ok(not entry_ok.has(false), "%s: точка входа каждой стороны — в 3 м от двери внутрь, на полу: %s" % [label, entry_ok])
	# Свободно: цилиндр 2,95 м вокруг точки входа и коробка 4 × 4 м перед дверью (от грани стены внутрь).
	var free_entry := []
	var free_front := []
	var cyl := CylinderShape3D.new()
	cyl.radius = 2.95
	cyl.height = 2.0
	var front := BoxShape3D.new()
	front.size = Vector3(3.9, 2.0, 3.9)
	for side in SIDES:
		var door: Node3D = room.GetDoor(side)
		var entry: Node3D = room.GetEntryPoint(side)
		var inward: Vector3 = INWARD[side]
		free_entry.append(overlaps(room, cyl, entry.global_position + Vector3(0, 1.2, 0)).size())
		var centre := flat(door.global_position) + inward * (WALL / 2.0 + 2.0) + Vector3(0, 1.2, 0)
		free_front.append(overlaps(room, front, centre).size())
	ok(free_entry.max() == 0, "%s: вокруг каждой точки входа свободно 3 м (тел в круге, с, в, ю, з): %s" % [label, free_entry])
	ok(free_front.max() == 0, "%s: перед каждой дверью свободно 4 × 4 м (тел в коробке): %s" % [label, free_front])

	print("== Точки появления")
	var spawns: Array = room.GetSpawnPointList()
	ok(spawns.size() >= 10, "%s: точек появления не меньше 10: %d" % [label, spawns.size()])
	var far_counts := []
	for side in SIDES:
		var entry: Node3D = room.GetEntryPoint(side)
		var far := 0
		for s in spawns:
			if flat(s.global_position).distance_to(flat(entry.global_position)) > 10.0:
				far += 1
		far_counts.append(far)
	ok(far_counts.min() >= 6, "%s: для каждой стороны входа не меньше 6 точек дальше 10 м (с, в, ю, з): %s" % [label, far_counts])
	var inside := true
	for s in spawns:
		inside = inside and absf(s.global_position.x) < HALF_W - 0.75 and absf(s.global_position.z) < HALF_D - 0.75
	ok(inside, "%s: все точки появления внутри комнаты дальше радиуса агента от стен" % label)

	print("== Навигационная сетка")
	ok(mesh != null and is_equal_approx(mesh.agent_radius, 0.75) and mesh.get_polygon_count() > 0,
		"%s: сетка запечена под радиус 0,75 м: радиус %s, многоугольников %d" % [label, mesh.agent_radius, mesh.get_polygon_count()])
	var map := room.get_world_3d().navigation_map
	var waited := await wait_room_in_map(map, region, room.GetEntryPoint(3).global_position)
	ok(waited >= 0, "%s: сетка комнаты попала в карту навигации (в карте только её регион, итерация после него, точка входа юг на сетке): кадров %d из %d"
		% [label, waited, MAP_WAIT_FRAMES])
	var spawn_off := []
	for p in spawns:
		var c := NavigationServer3D.map_get_closest_point(map, p.global_position)
		if hdist(c, p.global_position) >= 0.1:
			spawn_off.append("%s %.2f" % [p.name, hdist(c, p.global_position)])
	ok(spawn_off.is_empty(), "%s: точки появления на сетке, препятствий ближе радиуса агента нет: %s" % [label, spawn_off])
	var entry_off := []
	for side in SIDES:
		var p: Node3D = room.GetEntryPoint(side)
		var c := NavigationServer3D.map_get_closest_point(map, p.global_position)
		if hdist(c, p.global_position) >= 0.1:
			entry_off.append(SIDE_NAMES[side])
	ok(entry_off.is_empty(), "%s: точки входа на сетке: %s" % [label, entry_off])
	var paths := 0
	var paths_ok := 0
	for side in SIDES:
		var entry: Node3D = room.GetEntryPoint(side)
		for s in spawns:
			paths += 1
			var path := NavigationServer3D.map_get_path(map, entry.global_position, s.global_position, true)
			if path.size() > 0 and hdist(path[path.size() - 1], s.global_position) < 0.1:
				paths_ok += 1
	ok(paths_ok == paths, "%s: путь от каждой точки входа к каждой точке появления: %d из %d" % [label, paths_ok, paths])
	var outside := true
	for side in SIDES:
		var door: Node3D = room.GetDoor(side)
		var c := NavigationServer3D.map_get_closest_point(map, door.global_position)
		outside = outside and hdist(c, door.global_position) > 0.9
	ok(outside, "%s: сетка не заходит в проёмы дверей: враги по ней из комнаты не уходят" % label)

	print("== Проходимость для элиты и босса")
	room.Configure(FOUR_DOORS[0], FOUR_DOORS[1])
	await frames(3)
	var targets := []
	for side in SIDES:
		targets.append([room.GetEntryPoint(side).name, room.GetEntryPoint(side).global_position])
	for side in SIDES:
		var door: Node3D = room.GetDoor(side)
		var inward: Vector3 = INWARD[side]
		targets.append(["перед дверью %s" % SIDE_NAMES[side], flat(door.global_position) + inward * (WALL / 2.0 + FRONT_DEPTH)])
	for kind in walkers:
		var body := make_walker(walkers[kind])
		var legs := 0
		var bad := []
		for s in spawns:
			for t in targets:
				legs += 1
				var res: String = await walk(body, map, s.global_position, t[1])
				if res != "":
					bad.append("%s → %s: %s" % [s.name, t[0], res])
		body.queue_free()
		await frames(1)
		ok(bad.is_empty(), "%s: %s (радиус %.2f, высота %.1f) проходит %d путей от точек появления к точкам входа и к дверям: %s"
			% [label, kind, walkers[kind].radius, walkers[kind].height, legs, bad])

	print("== Конфигурации дверей")
	for cfg in CONFIGS:
		await check_config(room, cfg[0], cfg[1])

	print("== Двери: стена, закрыта, открыта")
	entered.clear()
	room.ExitEntered.connect(on_exit_entered)
	room.Configure(3, [1, 2])
	await frames(2)
	var states := []
	for side in SIDES:
		states.append(room.GetDoor(side).StateId)
	ok(states == [1, 1, 1, 0], "%s: Configure(юг, [север, восток]): двери закрыты, запад — стена: %s" % [label, states])
	ok(room.Entry == 3 and room.Exits == [1, 2] and not room.ExitsOpen and room.GetOpenExits().is_empty(), "%s: вход 3, выходы [1, 2], закрыты" % label)
	var blocked := true
	for side in SIDES:
		var d: Node = room.GetDoor(side)
		blocked = blocked and not d.BlockerShape.disabled and not d.Zone.monitoring
	ok(blocked, "%s: закрытые двери и стена: заслонка включена, зона выключена" % label)
	var wall_door: Node3D = room.GetDoor(4)
	ok(wall_door.get_node("WallMesh").visible and not wall_door.get_node("DoorMesh").visible
		and room.GetDoor(1).get_node("DoorMesh").visible and not room.GetDoor(1).get_node("WallMesh").visible,
		"%s: у стены виден меш стены, у закрытой двери — меш двери" % label)

	# Тело на слое hero вплотную к закрытой северной двери (в метре от стены внутрь) и тело на слое enemy у восточной.
	var hero_body := make_body(2, Vector3(0, 1.2, -HALF_D + 1.0))
	var enemy_body := make_body(4, Vector3(HALF_W - 1.0, 1.2, 0))
	await frames(10)
	ok(entered.is_empty(), "%s: у закрытой двери герой в зоне не ловится: %s" % [label, entered])

	room.OpenExits()
	ok(room.GetDoor(1).StateId == 2 and room.GetDoor(2).StateId == 2 and room.GetDoor(3).StateId == 1 and room.GetDoor(4).StateId == 0,
		"%s: OpenExits: выходы открыты сразу, вход закрыт, стена осталась стеной" % label)
	ok(not room.GetDoor(1).BlockerShape.disabled, "%s: форма заслонки меняется отложенно: в кадре открытия ещё включена" % label)
	ok(room.GetOpenExits().size() == 2 and room.ExitsOpen, "%s: GetOpenExits: две двери" % label)
	await frames(10)
	ok(room.GetDoor(1).BlockerShape.disabled and room.GetDoor(1).Zone.monitoring and room.GetDoor(2).Zone.monitoring
		and not room.GetDoor(3).BlockerShape.disabled, "%s: через кадр: заслонки выходов выключены, зоны включены, вход закрыт" % label)
	ok(entered == [1], "%s: герой, стоявший в зоне при открытии, пойман один раз, тело врага не ловится: %s" % [label, entered])

	hero_body.global_position = Vector3(0, 1.2, 0)
	await frames(5)
	hero_body.global_position = Vector3(0, 1.2, -HALF_D - 0.3)
	await frames(10)
	ok(entered == [1], "%s: повторный вход за то же открытие не сообщается: %s" % [label, entered])
	var stop := ray(room, Vector3(0, 1, 0), Vector3(0, 1, -40))
	ok(not stop.is_empty() and stop.position.z < -HALF_D - WALL / 2.0 and stop.position.z > -HALF_D - WALL - 0.3,
		"%s: открытый проём упирается во внешний упор у края пола: %s" % [label, stop.get("position")])

	room.CloseExits()
	await frames(3)
	ok(room.GetDoor(1).StateId == 1 and not room.GetDoor(1).BlockerShape.disabled and not room.GetDoor(1).Zone.monitoring
		and not room.ExitsOpen, "%s: CloseExits: заслонка и зона как у закрытой двери" % label)
	room.OpenExits()
	await frames(10)
	ok(entered == [1, 1], "%s: новое открытие — новый вход героя, стоящего в проёме: %s" % [label, entered])

	print("== Неверные стороны")
	room.Configure(1, [1, 2, 7, 2])
	ok(room.Entry == 1 and room.Exits == [2], "%s: выход на стороне входа, неизвестная сторона и повтор пропущены: %s" % [label, room.Exits])
	room.Configure(9, [1])
	ok(room.Entry == 1 and room.Exits == [2], "%s: неверный вход: двери не изменены" % label)

	hero_body.queue_free()
	enemy_body.queue_free()
	room.queue_free()
	await frames(3)

# Одна конфигурация: состояния и вид всех гнёзд до и после OpenExits, заслонки, зоны и GetOpenExits.
func check_config(room: Node3D, entry: int, exits: Array) -> void:
	var label := "%s: вход %s, выходы %s (дверей %d)" % [room.name, SIDE_NAMES[entry], exits.map(func(s): return SIDE_NAMES[s]), exits.size() + 1]
	room.Configure(entry, exits)
	await frames(2)
	var want_closed := []
	var want_open := []
	for side in SIDES:
		var closed := 1 if side == entry or exits.has(side) else 0
		want_closed.append(closed)
		want_open.append(2 if exits.has(side) else closed)
	ok(door_states(room) == want_closed and door_looks(room) == want_closed and room.GetOpenExits().is_empty(),
		"%s: до открытия состояния и вид %s, %s" % [label, door_states(room), door_looks(room)])
	room.OpenExits()
	await frames(3)
	var want_doors := []
	for side in exits:
		want_doors.append(room.GetDoor(side))
	var open_exits: Array = room.GetOpenExits()
	var physics_ok := true
	for side in SIDES:
		var d: Node = room.GetDoor(side)
		var is_exit := exits.has(side)
		physics_ok = physics_ok and d.BlockerShape.disabled == is_exit and d.Zone.monitoring == is_exit
	ok(door_states(room) == want_open and door_looks(room) == want_open and open_exits == want_doors and physics_ok,
		"%s: после OpenExits состояния и вид %s, %s; GetOpenExits — двери выходов (%d); заслонки и зоны только у выходов"
		% [label, door_states(room), door_looks(room), open_exits.size()])
	room.CloseExits()
	await frames(2)

func door_states(room: Node3D) -> Array:
	var r := []
	for side in SIDES:
		r.append(room.GetDoor(side).StateId)
	return r

# Какой вид гнезда виден: 0 — стена, 1 — закрытая дверь, 2 — открытая; −1 — видно не ровно одно.
func door_looks(room: Node3D) -> Array:
	var r := []
	for side in SIDES:
		var d: Node = room.GetDoor(side)
		var vis := [d.get_node("WallMesh").visible, d.get_node("DoorMesh").visible, d.get_node("OpenMesh").visible]
		r.append(vis.find(true) if vis.count(true) == 1 else -1)
	return r

# Ждёт, пока в общей карте навигации останется только регион этой комнаты, карта пересчитается после его
# появления и точка-проба окажется на сетке. Итерации карты мало: удаление прошлой комнаты тоже её поднимает,
# и рост мог прийти раньше, чем в карту попала сетка новой. Возвращает число кадров или −1.
const MAP_WAIT_FRAMES := 300
func wait_room_in_map(map: RID, region: NavigationRegion3D, probe: Vector3) -> int:
	var seen_iteration := -1
	for i in MAP_WAIT_FRAMES:
		var regions := NavigationServer3D.map_get_regions(map)
		if regions.size() == 1 and regions[0] == region.get_rid():
			var iteration := NavigationServer3D.map_get_iteration_id(map)
			if seen_iteration < 0:
				seen_iteration = iteration
			elif iteration > seen_iteration and hdist(NavigationServer3D.map_get_closest_point(map, probe), probe) < 0.1:
				return i
		await physics_frame
	return -1

# Вершины сетки в ячейках (x и z — в cell_size, y — в cell_height), по возрастанию.
func vertex_keys(m: NavigationMesh) -> Array:
	var keys := []
	for v in m.get_vertices():
		keys.append(Vector3i(roundi(v.x / m.cell_size), roundi(v.y / m.cell_height), roundi(v.z / m.cell_size)))
	keys.sort()
	return keys

func mesh_area(m: NavigationMesh) -> float:
	var verts := m.get_vertices()
	var total := 0.0
	for i in m.get_polygon_count():
		var poly := m.get_polygon(i)
		for k in range(1, poly.size() - 1):
			var a := verts[poly[0]]
			var b := verts[poly[k]]
			var c := verts[poly[k + 1]]
			total += absf((b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z)) / 2.0
	return total

# Тело врага без ИИ: капсула тела из сцены, слой и маска врага.
func make_walker(info: Dictionary) -> CharacterBody3D:
	var body := CharacterBody3D.new()
	body.collision_layer = info.layer
	body.collision_mask = info.mask
	var shape := CollisionShape3D.new()
	var capsule := CapsuleShape3D.new()
	capsule.radius = info.radius
	capsule.height = info.height
	shape.shape = capsule
	shape.position = info.offset
	body.add_child(shape)
	root.add_child(body)
	return body

# Ведёт тело по пути сетки move_and_slide. Пусто — дошло; иначе причина.
func walk(body: CharacterBody3D, map: RID, from: Vector3, to: Vector3) -> String:
	var path := NavigationServer3D.map_get_path(map, from, to, true)
	if path.is_empty():
		return "пути нет"
	body.global_position = from + Vector3(0, 0.05, 0)
	body.velocity = Vector3.ZERO
	var idx := 0
	var anchor := body.global_position
	var still := 0
	var length := 0.0
	for i in range(1, path.size()):
		length += hdist(path[i - 1], path[i])
	var limit := int(length / WALK_SPEED * 60.0 * 2.0) + 120
	for frame in limit:
		await physics_frame
		while idx < path.size() and hdist(body.global_position, path[idx]) < 0.15:
			idx += 1
		if idx >= path.size():
			break
		var dir := flat(path[idx] - body.global_position).normalized()
		var vy := 0.0 if body.is_on_floor() else body.velocity.y - 9.8 / 60.0
		body.velocity = dir * WALK_SPEED + Vector3(0, vy, 0)
		body.move_and_slide()
		if hdist(body.global_position, anchor) > STUCK_EPS:
			anchor = body.global_position
			still = 0
		else:
			still += 1
			if still > STUCK_FRAMES:
				return "застряло в (%.1f, %.1f)" % [body.global_position.x, body.global_position.z]
	var d := hdist(body.global_position, to)
	if d > ARRIVE:
		return "не дошло: %.2f м до цели, в (%.1f, %.1f)" % [d, body.global_position.x, body.global_position.z]
	return ""

func make_body(layer: int, pos: Vector3) -> CharacterBody3D:
	var body := CharacterBody3D.new()
	body.collision_layer = layer
	body.collision_mask = 0
	var shape := CollisionShape3D.new()
	var capsule := CapsuleShape3D.new()
	capsule.radius = 0.5
	capsule.height = 2.4
	shape.shape = capsule
	body.add_child(shape)
	root.add_child(body)
	body.global_position = pos
	return body
