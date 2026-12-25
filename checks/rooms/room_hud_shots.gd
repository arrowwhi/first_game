extends SceneTree

# HUD комнат над настоящими комнатами набора игры: настоящий бесконечный заход (app/main.tscn, уровень endless —
# набор data/rooms/room_pool.tres), камера игры, окно 1152×648 (только checks/run.sh --window).
# Комната зачищается, способность выбирается ботом (как в hud/rooms_hud), по ExitsOpened проверяется:
#   - маркер HUD над каждой открытой дверью (север, восток, запад) встаёт на саму дверь: остриё маркера — внутри
#     проекции проёма (±1,5 м вдоль стены, от пола до верха стены 4 м), когда герой в 5 или в 3 м от двери. Если HUD
#     прижал маркер к верхнему полю стрелок (_topMargin) и тот лёг ниже проёма — это расхождение HUD, оно пишется
#     в журнал с путём снимка;
#   - подсказка внизу экрана («Двери открыты») не ложится на героя у южного входа и на южную дверь.
# Стороны выходов случайны, поэтому заход идёт из комнаты в комнату, пока не откроются все три стороны (не больше
# MAX_ROOMS комнат); проверки собраны по всем дверям, их число от случая не зависит.
# Снимки — CHECKS_TMP/room_hud_shots/: <комната>_entry_south.png (герой у южного входа, подсказка видна) и
# <комната>_marker_<сторона>_<5|3>m.png (герой в 5 или 3 м от открытой двери, маркер над ней).
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono --path . --fixed-fps 60 -s "$PWD/checks/rooms/room_hud_shots.gd"

const SCENE := "res://app/main.tscn"
const LEVEL := "endless"
const MAX_ROOMS := 8
const SIZE := Vector2i(1152, 648)
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
# Вдоль стены двери: у северной и южной — ось X, у восточной и западной — ось Z.
const ALONG := {1: Vector3(1, 0, 0), 2: Vector3(0, 0, 1), 3: Vector3(1, 0, 0), 4: Vector3(0, 0, 1)}
const SIDE_NAMES := {1: "north", 2: "east", 3: "south", 4: "west"}
const DOOR_HALF := 1.5
const WALL_TOP := 4.0

var failures := 0
var checks := 0
var shots_dir := ""

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var hud: CanvasLayer
var camera: Camera3D
var exits_opened := 0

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

func pframes(n: int) -> void:
	for i in n:
		await process_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

var drawn := false
func _on_drawn() -> void:
	drawn = true

func shot(name: String) -> String:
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
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("  снимок ", path)
	return path

func on_exits_opened() -> void:
	exits_opened += 1

func alive_enemies() -> Array:
	var res := []
	for e in sc.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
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
		for e in alive_enemies():
			e.get_node("HealthComponent").TakeDamage(1000000.0)
		await physics_frame
		guard += 1

# Ставит героя и камеру без доезда; ввод героя заблокирован (окно ловит клавиатуру пользователя).
func place_hero(p: Vector3) -> void:
	hero.SetInputLocked(true)
	hero.global_position = p
	hero.velocity = Vector3.ZERO
	await frames(1)
	camera.SnapToTarget()
	await pframes(3)

func open_sides() -> Array:
	var res := []
	for side in [1, 2, 4]:
		if flow.CurrentRoom.GetDoor(side).StateId == 2:
			res.append(side)
	return res

# Комната зачищена и способность выбрана: ждём ExitsOpened.
func to_open_exits(expected: int) -> bool:
	await wait_until(func(): return rc.State == 1 and rc.EnemiesTotal > 0, 120)
	await clear_room()
	await finish_choices()
	var opened := await wait_until(func(): return exits_opened == expected, 60)
	await pframes(2)
	return opened

# Верхний предел острия маркера у OffscreenArrows: _topMargin + длина маркера (как в hud/rooms_hud).
func marker_top() -> float:
	var arrows: Control = hud.ExitArrows
	return float(arrows.get("_topMargin")) + float(arrows.get("_arrowLength")) * float(arrows.get("_markerScale"))

# Проекция проёма двери на экран: прямоугольник по углам (±1,5 м вдоль стены, от пола до верха стены).
func door_rect(door: Node3D, side: int) -> Rect2:
	var base := flat(door.global_position)
	var rect := Rect2(camera.unproject_position(base), Vector2.ZERO)
	for a in [-DOOR_HALF, DOOR_HALF]:
		for h in [0.0, WALL_TOP]:
			rect = rect.expand(camera.unproject_position(base + ALONG[side] * a + Vector3.UP * h))
	return rect

func run() -> void:
	if DisplayServer.get_name() == "headless":
		ok(false, "сценарий снимков нужен с окном (checks/run.sh --window)")
		print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
		quit(1)
		return
	var tmp := OS.get_environment("CHECKS_TMP")
	shots_dir = (tmp if tmp != "" else OS.get_cache_dir().path_join("game_checks")).path_join("room_hud_shots")
	DirAccess.make_dir_recursive_absolute(shots_dir)
	DisplayServer.window_set_size(SIZE)
	await pframes(3)

	var session: Node = root.get_node("Session")
	if tmp != "":
		session.SavePath = tmp.path_join("room_hud_shots_save.json")
	ok(session.TrySelectRun(LEVEL, 1), "Session: выбран уровень %s (набор игры)" % LEVEL)
	change_scene_to_file(SCENE)
	await frames(6)
	sc = current_scene
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	hud = sc.get_node("HudRoot")
	camera = sc.get_node("FollowCamera")
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	flow.ExitsOpened.connect(on_exits_opened)
	await finish_choices()

	var room_paths := []
	var seen := {}
	var marker_info := []
	var markers_ok := true
	var hud_clamped := []
	var hint_info := ""
	var hint_ok := false
	var shots := []
	var depth := 1
	while depth <= MAX_ROOMS:
		var opened := await to_open_exits(depth)
		var room: Node3D = flow.CurrentRoom
		var rid := String(room.name)
		room_paths.append(room.scene_file_path)
		if not opened:
			ok(false, "комната %d (%s): выходы не открылись" % [depth, rid])
			break

		# Первая комната — вход с юга: герой у южной точки входа, подсказка видна внизу.
		if depth == 1:
			var entry: Vector3 = room.GetEntryPoint(3).global_position
			await place_hero(entry)
			var hint: Control = hud.get_node("%DoorsHint")
			var hint_rect := hint.get_global_rect()
			var hero_rect := Rect2(camera.unproject_position(hero.global_position), Vector2.ZERO)
			hero_rect = hero_rect.expand(camera.unproject_position(hero.global_position + Vector3.UP * 2.4))
			hero_rect = hero_rect.grow_individual(30, 0, 30, 0)
			var south := door_rect(room.GetDoor(3), 3)
			hint_ok = hud.DoorsHintVisible and not hint_rect.intersects(hero_rect) and not hint_rect.intersects(south)
			hint_info = "подсказка «%s» %s, герой %s, южная дверь %s" % [hint.text, hint_rect, hero_rect, south]
			shots.append(await shot("%s_entry_south" % rid.to_snake_case()))

		for side in open_sides():
			if seen.has(side):
				continue
			seen[side] = true
			var door: Node3D = room.GetDoor(side)
			# Герой в 5 и в 3 м от двери: дальше дверь выше в кадре, и HUD может прижать маркер к полю стрелок.
			var side_ok := false
			for dist in [5.0, 3.0]:
				await place_hero(flat(door.global_position) + INWARD[side] * dist)
				var rect := door_rect(door, side)
				var nearest := Vector2(1e9, 1e9)
				for m in hud.ExitArrows.MarkerPoints:
					if m.distance_to(rect.get_center()) < nearest.distance_to(rect.get_center()):
						nearest = m
				var on_door := rect.grow(2.0).has_point(nearest)
				var clamped := absf(nearest.y - marker_top()) < 0.5
				side_ok = side_ok or on_door
				var name := "%s_marker_%s_%dm" % [rid.to_snake_case(), SIDE_NAMES[side], int(dist)]
				var path := await shot(name)
				shots.append(path)
				marker_info.append("%s, %d м: маркер %s, проём %s%s" % [SIDE_NAMES[side], int(dist), nearest, rect, ", прижат HUD к верхнему полю" if clamped else ""])
				if not on_door and clamped and nearest.x >= rect.position.x and nearest.x <= rect.end.x:
					hud_clamped.append("%s, %d м: маркер прижат к y = %.1f (поле стрелок HUD), проём кончается на y = %.1f — %s"
						% [SIDE_NAMES[side], int(dist), nearest.y, rect.end.y, path])
			markers_ok = markers_ok and side_ok

		if seen.size() == 3 or depth == MAX_ROOMS:
			break
		# Дальше — через первый открытый выход.
		var exit_side: int = open_sides()[0]
		var door: Node3D = room.GetDoor(exit_side)
		hero.SetInputLocked(false)
		hero.global_position = flat(door.global_position) + INWARD[exit_side] * 1.0
		await wait_until(func(): return flow.Depth == depth + 1, 120)
		depth += 1
		await finish_choices()

	ok(hint_ok, "у южного входа подсказка не ложится на героя и на южную дверь: %s" % hint_info)
	ok(seen.size() == 3, "открывались все три стороны выходов за %d комнат: %s" % [depth, seen.keys()])
	ok(markers_ok and marker_info.size() == seen.size() * 2, "маркер HUD над каждой открытой дверью — на самом проёме (с 5 или с 3 м): %s" % [marker_info])
	print("  расхождения из-за HUD (маркер прижат к верхнему полю стрелок, не провал): %s" % [hud_clamped])
	var game_paths := []
	for def in load("res://data/rooms/room_pool.tres").Rooms:
		game_paths.append(def.Scene.resource_path)
	var from_pool := not room_paths.is_empty()
	for path in room_paths:
		from_pool = from_pool and game_paths.has(path)
	ok(from_pool, "комнаты захода — из набора игры: %s" % [room_paths])
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
