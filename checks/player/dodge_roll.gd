extends SceneTree
# Шаг 13, этап 3: перекат лучника на ПКМ (DESIGN.md, 6.6) в тестовой сцене features/dev_tools/moves_test.tscn.
#   1. Стоя без прицела: рывок назад от взгляда, 4 м за 18 физических кадров (0,3 с), неуязвим во время и уязвим
#      сразу после, атака во время рывка отказывает, маска тела без слоя enemy только на время рывка, клип Dodge.
#   2. Перезарядка 2,5 с: нажатия раньше ничего не дают, следующий рывок ровно через 150 кадров после первого.
#   3. В сторону движения (WASD), стоя — от курсора (от точки прицела).
#   4. Стена останавливает рывок; тело врага (слой enemy) идти не даёт, а рывок проходит сквозь него; кончившийся
#      внутри врага рывок не застревает: физика выталкивает героя, он ходит дальше.
#   5. Смерть посреди рывка: рывок оборван, маска прежняя. Пауза дерева: таймеры стоят.
#   6. HUD: полоска переката видна, щита и барьера нет; отсчёт и «готов». Щит с мечом в руках не поднимается.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/player/dodge_roll.gd"
const Mouse := preload("res://checks/common/mouse.gd")
const ENEMY_LAYER := 4
const HERO_MASK := 5

var checks := 0
var failures := 0
var scene: Node
var hero: Node3D
var roll: Node
var hurtbox: Node
var hud: Node

# Кадры и позиции начала и конца последнего рывка (по сигналам Started и Ended).
var started := []   # [кадр, позиция, направление]
var ended := []     # [кадр, позиция]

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

func action(name: String, pressed: bool) -> void:
	var e := InputEventAction.new()
	e.action = name
	e.pressed = pressed
	Input.parse_input_event(e)

# Нажатие ПКМ (действие block): нажать и отпустить. Нажатие герой обрабатывает в ближайшем физическом кадре.
func tap_block() -> void:
	action("block", true)
	await physics_frame
	action("block", false)

func on_started(dir: Vector3) -> void:
	started = [Engine.get_physics_frames(), hero.global_position, dir]

func on_ended() -> void:
	ended = [Engine.get_physics_frames(), hero.global_position]

# Один рывок: нажать и дождаться конца. false — рывок не начался за 5 кадров.
func do_roll() -> bool:
	started = []
	ended = []
	await tap_block()
	for i in 5:
		if not started.is_empty():
			break
		await physics_frame
	if started.is_empty():
		return false
	for i in 60:
		if not ended.is_empty():
			break
		await physics_frame
	return not ended.is_empty()

func wait_ready(max_frames: int) -> void:
	for i in max_frames:
		if roll.CooldownLeft <= 0.0:
			return
		await physics_frame

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0.0, v.z)

# Тело с капсулой на слое enemy — неподвижный «враг» для проверок прохода (у выключенного скелета тела в физике нет).
func make_enemy_body(pos: Vector3) -> StaticBody3D:
	var body := StaticBody3D.new()
	body.collision_layer = ENEMY_LAYER
	body.collision_mask = 0
	var shape := CollisionShape3D.new()
	var capsule := CapsuleShape3D.new()
	capsule.radius = 0.5
	capsule.height = 2.2
	shape.shape = capsule
	shape.position = Vector3(0, 1.1, 0)
	body.add_child(shape)
	scene.add_child(body)
	body.global_position = pos
	return body

func place_hero(pos: Vector3) -> void:
	hero.global_position = pos
	hero.velocity = Vector3.ZERO
	hero.rotation = Vector3.ZERO
	await pframes(3)

func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file("res://features/dev_tools/moves_test.tscn")
	await pframes(5)
	scene = current_scene
	hero = scene.get_node("Hero")
	roll = hero.DodgeRoll
	hurtbox = hero.get_node("HurtboxComponent")
	hud = scene.get_node("HudRoot")
	var anim: AnimationTree = hero.get_node("AnimationTree")
	var probe = load("res://features/dev_tools/probes/MoveProbe.cs").new()
	scene.add_child(probe)
	roll.Started.connect(on_started)
	roll.Ended.connect(on_ended)
	scene.SelectMove(2)
	hero.set("_aimDeadZone", 100000.0)
	await place_hero(Vector3.ZERO)
	var def: Resource = load("res://data/moves/dodge_roll.tres")
	var dist: float = def.Distance
	var dur_frames := int(round(def.Duration * 60.0))
	var cd_frames := int(round(def.Cooldown * 60.0))

	print("== 1. Рывок стоя, без прицела")
	ok(hero.SecondaryMove == def and roll.Available and not hero.Shield.Available and not hero.Barrier.Available,
		"приём героя — перекат: перекат есть, щита и барьера нет")
	ok(probe.GuardType(hurtbox) == "Shield", "удары перехватывает щит (он не поднят и пропускает всё): %s" % probe.GuardType(hurtbox))
	ok(hud.get_node("%DodgeRollBar").visible and not hud.get_node("%ShieldBar").visible and not hud.get_node("%BarrierBar").visible,
		"HUD: видна полоска переката, полосок щита и барьера нет")
	ok(hero.collision_mask == HERO_MASK, "маска тела до рывка %d" % hero.collision_mask)
	var h0: float = hero.Health.Current
	var p0: Vector3 = hero.global_position
	started = []
	ended = []
	await tap_block()
	await pframes(2)
	ok(roll.IsRolling and hero.Health.IsInvulnerable and hero.collision_mask == HERO_MASK & ~ENEMY_LAYER,
		"во время рывка: неуязвим, маска без слоя enemy (%d)" % hero.collision_mask)
	ok(anim.get("parameters/Dodge/active") == true, "клип рывка играет (Dodge/active)")
	ok(hero.TryAttack() == false and not hero.Weapon.IsBusy, "атака во время рывка отказывает")
	hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1, -2))
	ok(hero.Health.Current == h0, "удар во время рывка не снял здоровье: %s → %s" % [h0, hero.Health.Current])
	ok(hud.get_node("%DodgeRollBar").ValueText.begins_with("Перекат:"), "HUD: отсчёт перезарядки «%s»" % hud.get_node("%DodgeRollBar").ValueText)
	for i in 60:
		if not ended.is_empty():
			break
		await physics_frame
	ok(not started.is_empty() and not ended.is_empty(), "рывок начался и кончился")
	if not started.is_empty() and not ended.is_empty():
		var frames_rolled: int = ended[0] - started[0] + 1
		var moved: Vector3 = flat(ended[1] - started[1])
		ok(frames_rolled == dur_frames, "рывок длился %d кадров (ждали %d = %s с)" % [frames_rolled, dur_frames, def.Duration])
		ok(absf(moved.length() - dist) < 0.05, "пройдено %.3f м (ждали %s)" % [moved.length(), dist])
		ok(moved.normalized().dot(Vector3(0, 0, 1)) > 0.99, "без прицела и движения — назад от взгляда: %s" % moved)
	else:
		ok(false, "длительность рывка")
		ok(false, "дальность рывка")
		ok(false, "направление рывка")
	await physics_frame
	ok(not roll.IsRolling and not hero.Health.IsInvulnerable and hero.collision_mask == HERO_MASK, "после рывка: уязвим, маска прежняя (%d)" % hero.collision_mask)
	var h1: float = hero.Health.Current
	hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1, -2))
	ok(is_equal_approx(hero.Health.Current, h1 - 10.0), "удар после рывка снял 10: %s → %s" % [h1, hero.Health.Current])
	ok(hero.TryAttack() == true, "после рывка атака снова идёт")
	await pframes(60)
	hero.Health.Restore()

	print("== 2. Перезарядка")
	await wait_ready(400)
	await place_hero(Vector3.ZERO)
	await do_roll()
	var first: int = started[0] if not started.is_empty() else -1
	var refused := 0
	var second := -1
	for i in cd_frames + 30:
		var n0: int = started[0] if not started.is_empty() else -1
		action("block", true)
		await physics_frame
		action("block", false)
		if not started.is_empty() and started[0] != n0 and started[0] != first:
			second = started[0]
			break
		refused += 1
	ok(second - first == cd_frames, "второй рывок через %d кадров после первого (ждали %d), отказов до него %d" % [second - first, cd_frames, refused])
	ok(refused > 100, "нажатия во время перезарядки ничего не дали (%d)" % refused)
	await pframes(30)

	print("== 3. В сторону движения и от курсора")
	await wait_ready(400)
	await place_hero(Vector3.ZERO)
	action("move_right", true)
	await pframes(2)
	var moved_ok := await do_roll()
	action("move_right", false)
	var mdir: Vector3 = started[2] if moved_ok else Vector3.ZERO
	var mmoved: Vector3 = flat(ended[1] - started[1]) if moved_ok else Vector3.ZERO
	ok(moved_ok and mdir.dot(Vector3.RIGHT) > 0.99 and absf(mmoved.length() - dist) < 0.05,
		"с зажатым «вправо» рывок вправо на %.3f м (направление %s)" % [mmoved.length(), mdir])
	await wait_ready(400)
	await place_hero(Vector3.ZERO)
	# Прицел включён: курсор на точке спереди справа, рывок стоя — от неё.
	hero.set("_aimDeadZone", 0.3)
	var cam: Camera3D = scene.get_viewport().get_camera_3d()
	var target: Vector3 = hero.global_position + Vector3(3, hero.AimPlaneHeight, -3)
	var mv := InputEventMouseMotion.new()
	mv.position = Mouse.to_window(root, cam.unproject_position(target))
	mv.global_position = mv.position
	Input.parse_input_event(mv)
	await pframes(3)
	var aim_ok: bool = hero.HasAim
	var expect: Vector3 = flat(hero.global_position - hero.AimPoint).normalized()
	var cursor_ok := await do_roll()
	var cdir: Vector3 = started[2] if cursor_ok else Vector3.ZERO
	ok(aim_ok and cursor_ok and cdir.dot(expect) > 0.99 and expect.dot(Vector3(-1, 0, 1).normalized()) > 0.95,
		"стоя рывок от курсора: направление %s, ждали %s" % [cdir, expect])
	hero.set("_aimDeadZone", 100000.0)
	await pframes(2)

	print("== 4. Стена и враги")
	# Стена: x от −6,5 до −5,5. Герой в −3 катится влево: встаёт у стены (центр не дальше −5,0 с допуском).
	await wait_ready(400)
	await place_hero(Vector3(-3, 0, 0))
	action("move_left", true)
	await pframes(1)
	var wall_ok := await do_roll()
	action("move_left", false)
	var wx: float = hero.global_position.x
	ok(wall_ok and wx > -5.1 and wx < -4.8, "стена остановила рывок: x = %.3f (стена с −5,5, радиус героя 0,5)" % wx)
	# Враг на пути: пешком не пройти.
	await wait_ready(400)
	await place_hero(Vector3(0, 0, 4))
	var enemy := make_enemy_body(Vector3(2, 0, 4))
	await pframes(2)
	action("move_right", true)
	await pframes(40)
	action("move_right", false)
	await pframes(2)
	ok(hero.global_position.x < 1.1, "пешком сквозь врага не пройти: x = %.3f" % hero.global_position.x)
	# Рывком — насквозь.
	await place_hero(Vector3(0, 0, 4))
	action("move_right", true)
	await pframes(1)
	var through_ok := await do_roll()
	action("move_right", false)
	# Рывок начался после кадра ходьбы, поэтому мерим от точки начала рывка: путь не короче дальности и за врагом.
	var tx: float = hero.global_position.x
	var troll: float = flat(ended[1] - started[1]).length() if through_ok else 0.0
	ok(through_ok and absf(troll - dist) < 0.05 and tx > 3.0, "рывок прошёл сквозь врага (центр x = 2): x = %.3f, путь рывка %.3f м (ждали %s)" % [tx, troll, dist])
	enemy.queue_free()
	await pframes(2)
	# Рывок кончился внутри врага: физика выталкивает героя, он не застревает.
	await wait_ready(400)
	await place_hero(Vector3(0, 0, 4))
	var inside := make_enemy_body(Vector3(dist, 0, 4))
	await pframes(2)
	action("move_right", true)
	await pframes(1)
	var inside_ok := await do_roll()
	action("move_right", false)
	var end_gap: float = flat(hero.global_position - inside.global_position).length()
	await pframes(10)
	var gap: float = flat(hero.global_position - inside.global_position).length()
	# Идти — прочь от врага: в сторону, куда физика вытолкнула героя.
	var before_walk: Vector3 = hero.global_position
	var away: String = "move_right" if hero.global_position.x >= inside.global_position.x else "move_left"
	action(away, true)
	await pframes(20)
	action(away, false)
	await pframes(2)
	var walked: float = flat(hero.global_position - before_walk).length()
	ok(inside_ok and end_gap < 0.9 and gap > 0.9, "конец рывка внутри врага (%.3f м между центрами), через 10 кадров вытолкнут (%.3f м)" % [end_gap, gap])
	ok(walked > 1.0, "после выталкивания герой ходит: %.3f м за 20 кадров" % walked)
	inside.queue_free()
	await pframes(2)

	print("== 5. Смерть и пауза")
	await wait_ready(400)
	await place_hero(Vector3.ZERO)
	await tap_block()
	await pframes(3)
	var was_rolling: bool = roll.IsRolling
	# Урон во время рывка не проходит (неуязвимость), поэтому смерть — сигналом Died, как от смертельного удара.
	hero.Health.emit_signal("Died")
	await pframes(1)
	ok(was_rolling and hero.IsDead and not roll.IsRolling and hero.collision_mask == HERO_MASK,
		"смерть посреди рывка: рывок оборван, маска прежняя (%d)" % hero.collision_mask)
	hero.Health.Restore()
	await pframes(2)
	await wait_ready(400)
	await place_hero(Vector3.ZERO)
	await tap_block()
	await pframes(3)
	var t0: float = roll.TimeLeft
	var c0: float = roll.CooldownLeft
	var x0: Vector3 = hero.global_position
	paused = true
	await pframes(20)
	var t1: float = roll.TimeLeft
	var c1: float = roll.CooldownLeft
	var x1: Vector3 = hero.global_position
	paused = false
	await pframes(30)
	ok(t0 > 0.0 and t1 == t0 and c1 == c0 and x1.is_equal_approx(x0), "на паузе рывок и перезарядка стоят: %.3f/%.3f → %.3f/%.3f" % [t0, c0, t1, c1])
	ok(not roll.IsRolling and roll.CooldownLeft < c0, "после паузы рывок дошёл, перезарядка идёт: %.3f" % roll.CooldownLeft)

	print("== 6. HUD и щит")
	await wait_ready(400)
	await pframes(2)
	ok(hud.get_node("%DodgeRollBar").ValueText == "Перекат готов", "HUD: «%s»" % hud.get_node("%DodgeRollBar").ValueText)
	ok(hero.Weapon.Def.Type == 1, "в руках меч (оружие ближнего боя)")
	action("block", true)
	await pframes(10)
	ok(not hero.Shield.IsRaised and not hero.Shield.Available, "с перекатом ПКМ щит не поднимает, хотя щит надет и в руках меч")
	action("block", false)
	await pframes(30)
	# Обратно на щит: всё как раньше.
	scene.SelectMove(1)
	await pframes(2)
	ok(hero.Shield.Available and not roll.Available and probe.GuardType(hurtbox) == "Shield" and hud.get_node("%ShieldBar").visible and not hud.get_node("%DodgeRollBar").visible,
		"приём «блок щитом»: щит доступен, переката нет, HUD — полоска щита")
	action("block", true)
	await pframes(10)
	ok(hero.Shield.IsRaised and not roll.IsRolling, "ПКМ поднимает щит и не катит")
	action("block", false)
	await pframes(5)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
