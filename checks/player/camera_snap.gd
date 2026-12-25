extends SceneTree
# Шаг 14, линия 14.F1: FollowCamera.SnapToTarget() — камера встаёт на цель сразу, без плавного доезда
# (переход между комнатами). Песочница добычи features/items/pickups/pickup_sandbox.tscn: камера следит за героем.
#   1. Устоявшаяся камера стоит на смещении из своих настроек (наклон 55°, расстояние 14 м).
#   2. Героя перенесли: за кадр камера не доезжает; SnapToTarget — сразу на смещении от нового места.
#   3. Дальше камера следует как обычно, плавно.
#   4. Тряска не сбрасывается: сила та же сразу после вызова и гаснет дальше как обычно, картинка сдвинута,
#      а узел камеры — ровно на месте.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/player/camera_snap.gd"

const SANDBOX := "res://features/items/pickups/pickup_sandbox.tscn"

var checks := 0
var failures := 0
var hero: Node3D
var cam: Camera3D
var offset := Vector3.ZERO

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func pframes(n: int) -> void:
	for i in n:
		await physics_frame

func _initialize() -> void:
	run.call_deferred()

# Насколько камера не доехала до своего места над героем.
func lag() -> float:
	return (cam.global_position - (hero.global_position + offset)).length()

func move_hero(by: Vector3) -> void:
	hero.global_position += by
	hero.velocity = Vector3.ZERO

func run() -> void:
	root.size = Vector2i(1152, 648)
	var scene: Node = load(SANDBOX).instantiate()
	root.add_child(scene)
	current_scene = scene
	await pframes(3)
	hero = scene.get_node("Hero")
	cam = scene.get_node("FollowCamera")
	var pitch := deg_to_rad(float(cam.get("_pitchDegrees")))
	var distance: float = cam.get("_distance")
	offset = Vector3(0, sin(pitch), cos(pitch)) * distance
	await pframes(120)

	print("== 1. Устоявшаяся камера")
	ok(lag() < 0.01, "камера на смещении %s от героя (не доехала %.4f м)" % [offset, lag()])

	print("== 2. Перенос героя и SnapToTarget")
	move_hero(Vector3(8, 0, -6))
	await physics_frame
	var lag_after_move := lag()
	ok(lag_after_move > 3.0, "за кадр после переноса на 10 м камера не доехала: %.3f м" % lag_after_move)
	cam.SnapToTarget()
	ok(cam.global_position.is_equal_approx(hero.global_position + offset), "SnapToTarget: камера сразу на месте (%.6f м)" % lag())
	await physics_frame
	# Допуск 5 см: за кадр герой мог чуть опуститься гравитацией, камера догоняет его плавно.
	ok(lag() < 0.05, "в следующем кадре камера на месте: %.6f м" % lag())

	print("== 3. Дальше — плавно, как обычно")
	move_hero(Vector3(-2, 0, 0))
	await physics_frame
	var partial := lag()
	await pframes(60)
	ok(partial > 0.5 and partial < 2.0 and lag() < 0.01, "за кадр камера прошла часть пути (не доехала %.3f м), за секунду доехала (%.4f м)" % [partial, lag()])

	print("== 4. Тряска не сбрасывается")
	cam.AddShake(0.8)
	await process_frame
	await process_frame
	var t0: float = cam.Trauma
	ok(t0 > 0.0 and cam.ShakeOffset.length() > 0.0, "тряска идёт: сила %.3f, сдвиг картинки %.4f м" % [t0, cam.ShakeOffset.length()])
	move_hero(Vector3(6, 0, 5))
	cam.SnapToTarget()
	ok(cam.Trauma == t0 and cam.ShakeEnabled, "сразу после SnapToTarget сила та же: %.3f" % cam.Trauma)
	ok(cam.global_position.is_equal_approx(hero.global_position + offset), "узел камеры ровно на месте, тряска — только в картинке")
	await process_frame
	await process_frame
	ok(cam.Trauma > 0.0 and cam.Trauma < t0 and cam.ShakeOffset.length() > 0.0,
		"тряска продолжается и гаснет как обычно: сила %.3f, сдвиг %.4f м" % [cam.Trauma, cam.ShakeOffset.length()])
	await pframes(120)
	ok(cam.Trauma == 0.0 and cam.ShakeOffset == Vector3.ZERO and lag() < 0.01, "тряска погасла, камера на месте")

	current_scene = null
	scene.queue_free()
	await pframes(3)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
