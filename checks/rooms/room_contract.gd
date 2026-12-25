extends SceneTree

# Контракт комнаты (PLAN.md, шаг 14, «Правила комнат») на постоянной заглушке room_stub.tscn: размер 30 × 26 м внутри,
# двери по серединам стен, точки входа в 3 м от двери внутрь, не меньше 10 точек появления и для каждой стороны входа
# не меньше 6 точек дальше 10 м от точки входа, навигационная сетка под радиус агента 0,75 м с путями от каждой точки
# входа к каждой точке появления, три состояния двери и зона, которая ловит героя только у открытой двери
# (в том числе героя, который уже стоял в зоне при открытии).
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s <этот файл>

const SCENE := "res://features/arenas/room_stub.tscn"
const HALF_W := 15.0   # половина ширины внутри (X)
const HALF_D := 13.0   # половина глубины внутри (Z)
const WALL := 1.0      # толщина стены
const SIDES := [1, 2, 3, 4]   # DoorSide: север, восток, юг, запад
const SIDE_NAMES := {1: "север", 2: "восток", 3: "юг", 4: "запад"}
# Направление внутрь комнаты от двери каждой стороны.
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}

var failures := 0
var checks := 0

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

func ray(room: Node3D, from: Vector3, to: Vector3) -> Dictionary:
	var q := PhysicsRayQueryParameters3D.create(from, to, 1)
	return room.get_world_3d().direct_space_state.intersect_ray(q)

var entered := []
func on_exit_entered(side: int) -> void:
	entered.append(side)

func run() -> void:
	var room: Node3D = load(SCENE).instantiate()
	root.add_child(room)
	await frames(3)

	print("== Корень и размеры")
	ok(room.has_method("Configure") and room.has_signal("ExitEntered") and room.SpawnPoints != null, "корень заглушки — Room")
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
	ok(not hits.has(false), "внутри 30 × 26 м: 12 лучей упираются в стены и двери на |x| = 15, |z| = 13 (%s)" % [hits])
	var floor_hit := ray(room, Vector3(0, 2, 0), Vector3(0, -2, 0))
	ok(not floor_hit.is_empty() and absf(floor_hit.position.y) < 0.05, "пол на высоте 0: %s" % [floor_hit.get("position")])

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
	ok(not door_ok.has(false), "четыре гнезда дверей в серединах стен, +Z гнезда смотрит внутрь: %s" % [door_ok])

	print("== Точки входа")
	var entry_ok := []
	for side in SIDES:
		var door: Node3D = room.GetDoor(side)
		var entry: Node3D = room.GetEntryPoint(side)
		var inward: Vector3 = INWARD[side]
		# От внутренней грани стены (полтолщины от середины стены) — 3 м внутрь.
		var want := flat(door.global_position) + inward * (WALL / 2.0 + 3.0)
		entry_ok.append(entry != null and flat(entry.global_position).distance_to(want) < 0.01 and absf(entry.global_position.y) < 0.01)
	ok(not entry_ok.has(false), "точка входа каждой стороны — в 3 м от двери внутрь, на полу: %s" % [entry_ok])

	print("== Точки появления")
	var spawns: Array = room.GetSpawnPointList()
	ok(spawns.size() >= 10, "точек появления не меньше 10: %d" % spawns.size())
	var far_counts := []
	for side in SIDES:
		var entry: Node3D = room.GetEntryPoint(side)
		var far := 0
		for s in spawns:
			if flat(s.global_position).distance_to(flat(entry.global_position)) > 10.0:
				far += 1
		far_counts.append(far)
	ok(far_counts.min() >= 6, "для каждой стороны входа не меньше 6 точек дальше 10 м (с, в, ю, з): %s" % [far_counts])
	var inside := true
	for s in spawns:
		inside = inside and absf(s.global_position.x) < HALF_W - 0.75 and absf(s.global_position.z) < HALF_D - 0.75
	ok(inside, "все точки появления внутри комнаты дальше радиуса агента от стен")

	print("== Навигационная сетка")
	var region: NavigationRegion3D = room.get_node("NavigationRegion3D")
	var mesh := region.navigation_mesh
	ok(mesh != null and is_equal_approx(mesh.agent_radius, 0.75) and mesh.get_polygon_count() > 0,
		"сетка запечена под радиус 0,75 м: радиус %s, многоугольников %d" % [mesh.agent_radius if mesh else -1.0, mesh.get_polygon_count() if mesh else 0])
	var map := room.get_world_3d().navigation_map
	for i in 120:
		if NavigationServer3D.map_get_iteration_id(map) > 0:
			break
		await physics_frame
	await frames(2)
	var on_mesh := true
	for p in spawns + [room.GetEntryPoint(1), room.GetEntryPoint(2), room.GetEntryPoint(3), room.GetEntryPoint(4)]:
		var c := NavigationServer3D.map_get_closest_point(map, p.global_position)
		on_mesh = on_mesh and flat(c).distance_to(flat(p.global_position)) < 0.1
	ok(on_mesh, "точки появления и входа лежат на сетке")
	var paths := 0
	var paths_ok := 0
	for side in SIDES:
		var entry: Node3D = room.GetEntryPoint(side)
		for s in spawns:
			paths += 1
			var path := NavigationServer3D.map_get_path(map, entry.global_position, s.global_position, true)
			if path.size() > 0 and flat(path[path.size() - 1]).distance_to(flat(s.global_position)) < 0.1:
				paths_ok += 1
	ok(paths_ok == paths, "путь от каждой точки входа к каждой точке появления: %d из %d" % [paths_ok, paths])
	var outside := true
	for side in SIDES:
		var door: Node3D = room.GetDoor(side)
		var c := NavigationServer3D.map_get_closest_point(map, door.global_position)
		outside = outside and flat(c).distance_to(flat(door.global_position)) > 0.9
	ok(outside, "сетка не заходит в проёмы дверей: враги по ней из комнаты не уходят")

	print("== Двери: стена, закрыта, открыта")
	room.ExitEntered.connect(on_exit_entered)
	room.Configure(3, [1, 2])
	await frames(2)
	var states := []
	for side in SIDES:
		states.append(room.GetDoor(side).StateId)
	ok(states == [1, 1, 1, 0], "Configure(юг, [север, восток]): двери закрыты, запад — стена: %s" % [states])
	ok(room.Entry == 3 and room.Exits == [1, 2] and not room.ExitsOpen and room.GetOpenExits().is_empty(), "вход 3, выходы [1, 2], закрыты")
	var blocked := true
	for side in SIDES:
		var d: Node = room.GetDoor(side)
		blocked = blocked and not d.BlockerShape.disabled and not d.Zone.monitoring
	ok(blocked, "закрытые двери и стена: заслонка включена, зона выключена")
	var wall_door: Node3D = room.GetDoor(4)
	ok(wall_door.get_node("WallMesh").visible and not wall_door.get_node("DoorMesh").visible
		and room.GetDoor(1).get_node("DoorMesh").visible and not room.GetDoor(1).get_node("WallMesh").visible,
		"у стены виден меш стены, у закрытой двери — меш двери")

	# Тело на слое hero вплотную к закрытой северной двери (в метре от стены внутрь) и тело на слое enemy у восточной.
	var hero_body := make_body(2, Vector3(0, 1.2, -HALF_D + 1.0))
	var enemy_body := make_body(4, Vector3(HALF_W - 1.0, 1.2, 0))
	await frames(10)
	ok(entered.is_empty(), "у закрытой двери герой в зоне не ловится: %s" % [entered])

	room.OpenExits()
	ok(room.GetDoor(1).StateId == 2 and room.GetDoor(2).StateId == 2 and room.GetDoor(3).StateId == 1 and room.GetDoor(4).StateId == 0,
		"OpenExits: выходы открыты сразу, вход закрыт, стена осталась стеной")
	ok(not room.GetDoor(1).BlockerShape.disabled, "форма заслонки меняется отложенно: в кадре открытия ещё включена")
	ok(room.GetOpenExits().size() == 2 and room.ExitsOpen, "GetOpenExits: две двери")
	await frames(10)
	ok(room.GetDoor(1).BlockerShape.disabled and room.GetDoor(1).Zone.monitoring and room.GetDoor(2).Zone.monitoring
		and not room.GetDoor(3).BlockerShape.disabled, "через кадр: заслонки выходов выключены, зоны включены, вход закрыт")
	ok(entered == [1], "герой, стоявший в зоне при открытии, пойман один раз, тело врага не ловится: %s" % [entered])

	hero_body.global_position = Vector3(0, 1.2, 0)
	await frames(5)
	hero_body.global_position = Vector3(0, 1.2, -HALF_D - 0.3)
	await frames(10)
	ok(entered == [1], "повторный вход за то же открытие не сообщается: %s" % [entered])
	var stop := ray(room, Vector3(0, 1, 0), Vector3(0, 1, -40))
	ok(not stop.is_empty() and stop.position.z < -HALF_D - WALL / 2.0 and stop.position.z > -HALF_D - WALL - 0.3,
		"открытый проём упирается во внешний упор у края пола: %s" % [stop.get("position")])

	room.CloseExits()
	await frames(3)
	ok(room.GetDoor(1).StateId == 1 and not room.GetDoor(1).BlockerShape.disabled and not room.GetDoor(1).Zone.monitoring
		and not room.ExitsOpen, "CloseExits: заслонка и зона как у закрытой двери")
	room.OpenExits()
	await frames(10)
	ok(entered == [1, 1], "новое открытие — новый вход героя, стоящего в проёме: %s" % [entered])

	print("== Неверные стороны")
	room.Configure(1, [1, 2, 7, 2])
	ok(room.Entry == 1 and room.Exits == [2], "выход на стороне входа, неизвестная сторона и повтор пропущены: %s" % [room.Exits])
	room.Configure(9, [1])
	ok(room.Entry == 1 and room.Exits == [2], "неверный вход: двери не изменены")

	hero_body.queue_free()
	enemy_body.queue_free()
	room.queue_free()
	await frames(2)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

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
