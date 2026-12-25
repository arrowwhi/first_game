extends SceneTree

# Снимки комнат набора игры в настоящем окне (только checks/run.sh --window): комната data/rooms/room_pool.tres,
# герой (features/player/hero.tscn) и следящая камера, как в главной сцене (наклон 55°, 14 м). Физика и ввод героя
# выключены: окно ловит клавиатуру пользователя, герой стоит там, куда его поставили.
# Снимки PNG — в CHECKS_TMP/room_shots/ (имя файла — по имени комнаты):
#   doors2/doors3/doors4      — 2, 3 и 4 двери, выходы открыты, герой на южной точке входа (вид игры);
#   overview_doors2/3/4       — те же конфигурации с высокой камеры: вся комната в кадре;
#   south_wall                — герой вплотную к южной стене у двери: низкая стена его не закрывает;
#   side_open                 — герой у открытой восточной двери;
#   three_states              — вид игры из северо-восточной четверти: открытая северная и закрытая восточная дверь;
#   overview_three_states     — та же конфигурация с высокой камеры: глухая стена (запад, низкая на юге), закрытая
#                               (восток) и открытая (север) дверь в одном кадре.
# Проверки — что каждый снимок записан и не однотонный; что на нём видно, сверяется глазами.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono --path . --fixed-fps 60 -s "$PWD/checks/rooms/room_shots.gd"

const POOL := "res://data/rooms/room_pool.tres"
const HERO := "res://features/player/hero.tscn"
const CAMERA := "res://features/player/follow_camera.tscn"
const SIZE := Vector2i(1152, 648)
# Камера обзора: тот же наклон 55°, что у следящей, но дальше — вся комната 30 × 26 м в кадре.
const OVERVIEW_PITCH := 55.0
const OVERVIEW_DISTANCE := 34.0
const OVERVIEW_TARGET := Vector3(0, 0, 0.5)

var checks := 0
var failures := 0
var shots_dir := ""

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

func _initialize() -> void:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	shots_dir = dir.path_join("room_shots")
	DirAccess.make_dir_recursive_absolute(shots_dir)
	run.call_deferred()

var drawn := false
func _on_drawn() -> void:
	drawn = true

# Снимок окна: ждём отрисовку кадра с пределом (окно под другими окнами macOS может не рисовать).
func shot(name: String) -> void:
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
	var image := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	var err := image.save_png(path)
	# Однотонный кадр (окно не нарисовано) — провал: сравниваются яркости в сетке точек.
	var lo := 1.0
	var hi := 0.0
	for gx in 16:
		for gy in 9:
			var c := image.get_pixel(int((gx + 0.5) * image.get_width() / 16.0), int((gy + 0.5) * image.get_height() / 9.0))
			lo = minf(lo, c.get_luminance())
			hi = maxf(hi, c.get_luminance())
	ok(err == OK and FileAccess.file_exists(path) and hi - lo > 0.1, "снимок %s записан (%dx%d, яркость %.2f…%.2f)" % [path, image.get_width(), image.get_height(), lo, hi])

func run() -> void:
	if DisplayServer.get_name() == "headless":
		ok(false, "сценарий снимков нужен с окном (checks/run.sh --window)")
		print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
		quit(1)
		return
	DisplayServer.window_set_size(SIZE)
	await frames(3)

	var pool: Resource = load(POOL)
	var hero_scene: PackedScene = load(HERO)
	var camera_scene: PackedScene = load(CAMERA)
	for def in pool.Rooms:
		await shoot_room(def.Scene, def.Id, hero_scene, camera_scene)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

func shoot_room(room_scene: PackedScene, id: String, hero_scene: PackedScene, camera_scene: PackedScene) -> void:
	var holder := Node3D.new()
	root.add_child(holder)
	var room: Node3D = room_scene.instantiate()
	holder.add_child(room)
	var hero: Node3D = hero_scene.instantiate()
	holder.add_child(hero)
	# Без физики и ввода: герой не идёт от клавиш пользователя и не падает (стоит на полу по y = 0).
	hero.set_physics_process(false)
	hero.set_process_unhandled_input(false)
	hero.set_process_input(false)
	var cam: Camera3D = camera_scene.instantiate()
	cam.set("_target", hero)
	holder.add_child(cam)
	var overview := Camera3D.new()
	overview.fov = 50.0
	holder.add_child(overview)
	var pitch := deg_to_rad(OVERVIEW_PITCH)
	overview.position = OVERVIEW_TARGET + Vector3(0, sin(pitch), cos(pitch)) * OVERVIEW_DISTANCE
	overview.look_at(OVERVIEW_TARGET, Vector3.UP)
	await frames(5)

	print("== Комната %s" % id)
	var entry_south: Vector3 = room.GetEntryPoint(3).global_position
	for cfg in [[2, [1]], [3, [2, 4]], [4, [1, 2, 4]]]:
		var count: int = cfg[0]
		room.Configure(3, cfg[1])
		room.OpenExits()
		await place(hero, cam, entry_south, PI)
		await shot("%s_doors%d" % [id, count])
		overview.make_current()
		await shot("%s_overview_doors%d" % [id, count])
		cam.make_current()

	room.Configure(3, [1, 2])
	room.OpenExits()
	await place(hero, cam, Vector3(1.2, 0, 12.45), 0.0)
	await shot("%s_south_wall" % id)

	room.Configure(3, [1, 2, 4])
	room.OpenExits()
	await place(hero, cam, Vector3(12.6, 0, 1.2), PI / 2.0)
	await shot("%s_side_open" % id)

	# Восток — закрытый вход, север — открытый выход, запад и юг — глухая стена. Камера игры видит север и восток
	# (обе двери — высокие), обзор — все четыре гнезда.
	room.Configure(2, [1])
	room.OpenExits()
	await place(hero, cam, Vector3(8.5, 0, -2.2), -PI / 4.0)
	await shot("%s_three_states" % id)
	overview.make_current()
	await shot("%s_overview_three_states" % id)
	cam.make_current()

	holder.queue_free()
	await frames(3)

# Ставит героя (поворот вокруг Y: 0 — лицом на север) и камеру на него без доезда.
func place(hero: Node3D, cam: Node, at: Vector3, yaw: float) -> void:
	hero.global_position = at
	hero.rotation = Vector3(0, yaw, 0)
	cam.SnapToTarget()
	await frames(4)
