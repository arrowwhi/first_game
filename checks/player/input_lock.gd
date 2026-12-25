extends SceneTree
# Шаг 14, линия 14.F1: Hero.SetInputLocked(bool) и Hero.IsInputLocked — блокировка управления на время перехода
# между комнатами. Тестовая сцена приёмов features/dev_tools/moves_test.tscn.
#   1. Бег: зажатое «вправо» не двигает, скорость по X и Z — ноль, гравитация работает; после снятия бег сразу идёт
#      по зажатой клавише.
#   2. Атака: идущий замах прерван; нажатие во время блокировки не бьёт ни тогда, ни после снятия (нужно новое).
#   3. Смена оружия: во время блокировки не работает, после снятия — по новому нажатию.
#   4. Прицел: герой не поворачивается ни к точке мира, ни к курсору.
#   5. Щит: поднятый опускается; зажатая ПКМ не поднимает его ни во время, ни после снятия, новое нажатие — поднимает.
#   6. Перекат: идущий рывок оборван (маска тела прежняя, скорость ноль), новый во время блокировки не начинается.
#   7. Барьер: поднятый остаётся и гаснет по времени, новый во время блокировки не поднимается.
#   8. Смерть и оживление при блокировке: блокировка остаётся, после снятия управление обычное.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/player/input_lock.gd"
const HERO_MASK := 5

var checks := 0
var failures := 0
var scene: Node
var hero: CharacterBody3D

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

func tap(name: String) -> void:
	action(name, true)
	await physics_frame
	action(name, false)
	await physics_frame

func place_hero(pos: Vector3) -> void:
	hero.global_position = pos
	hero.velocity = Vector3.ZERO
	hero.rotation = Vector3.ZERO
	await pframes(3)

func flat_speed() -> float:
	return Vector2(hero.velocity.x, hero.velocity.z).length()

# Замах кончился, и прошла задержка до следующего удара (у меча меньше секунды; снаружи её не видно).
func wait_weapon_ready() -> void:
	for i in 300:
		if not hero.Weapon.IsBusy:
			break
		await physics_frame
	await pframes(90)

func wait_move_ready(node: Node) -> void:
	for i in 600:
		if node.CooldownLeft <= 0.0 and not ("IsActive" in node and node.IsActive):
			return
		await physics_frame

func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file("res://features/dev_tools/moves_test.tscn")
	await pframes(5)
	scene = current_scene
	hero = scene.get_node("Hero")
	# Курсор не поворачивает героя (мёртвая зона прицела больше сцены), кроме части 4.
	hero.set("_aimDeadZone", 100000.0)
	scene.SelectMove(1)
	await place_hero(Vector3.ZERO)

	print("== 1. Бег и гравитация")
	ok(not hero.IsInputLocked, "по умолчанию управление не заблокировано")
	action("move_right", true)
	await pframes(10)
	var ran: float = hero.velocity.x
	hero.SetInputLocked(true)
	ok(hero.IsInputLocked and flat_speed() == 0.0, "блокировка сразу гасит скорость по X и Z (была %.2f м/с)" % ran)
	var x0: float = hero.global_position.x
	await pframes(20)
	ok(ran > 1.0 and flat_speed() == 0.0 and absf(hero.global_position.x - x0) < 1e-4,
		"с зажатым «вправо» герой стоит: скорость %.3f, сдвиг %.5f м" % [flat_speed(), hero.global_position.x - x0])
	hero.global_position.y = 2.0
	await pframes(20)
	ok(hero.global_position.y < 1.9 and absf(hero.global_position.x - x0) < 1e-4, "гравитация работает: высота %.3f" % hero.global_position.y)
	await pframes(40)
	hero.SetInputLocked(true)
	hero.SetInputLocked(false)
	ok(not hero.IsInputLocked, "повторная блокировка ничего не ломает, снятие — снимает")
	await pframes(5)
	ok(hero.velocity.x > 1.0, "после снятия бег сразу идёт по зажатой клавише: %.2f м/с" % hero.velocity.x)
	action("move_right", false)
	await place_hero(Vector3.ZERO)

	print("== 2. Атака")
	await wait_weapon_ready()
	action("attack", true)
	await pframes(2)
	var swung: bool = hero.Weapon.IsBusy
	hero.SetInputLocked(true)
	ok(swung and not hero.Weapon.IsBusy, "блокировка прервала идущий замах")
	action("attack", false)
	await wait_weapon_ready()
	action("attack", true)
	await pframes(20)
	ok(not hero.Weapon.IsBusy and hero.TryAttack() == false, "нажатие во время блокировки не бьёт, TryAttack отказывает")
	hero.SetInputLocked(false)
	await pframes(20)
	ok(not hero.Weapon.IsBusy, "кнопка, зажатая во время блокировки, после снятия не бьёт")
	action("attack", false)
	await physics_frame
	await tap("attack")
	ok(hero.Weapon.IsBusy, "новое нажатие после снятия бьёт")
	await wait_weapon_ready()

	print("== 3. Смена оружия")
	var slot: int = hero.ActiveSlot
	ok(hero.GetWeapon(1 - slot) != null, "во втором слоте есть оружие")
	hero.SetInputLocked(true)
	await tap("swap_weapon")
	ok(hero.ActiveSlot == slot, "во время блокировки смена оружия не работает (слот %d)" % hero.ActiveSlot)
	hero.SetInputLocked(false)
	await tap("swap_weapon")
	ok(hero.ActiveSlot == 1 - slot, "после снятия смена оружия работает (слот %d)" % hero.ActiveSlot)
	await tap("swap_weapon")
	await wait_weapon_ready()

	print("== 4. Прицел")
	await place_hero(Vector3.ZERO)
	hero.SetInputLocked(true)
	hero.set("_aimDeadZone", 0.3)
	var rot0: float = hero.rotation.y
	hero.AimAtWorldPoint(hero.global_position + Vector3(5, 0, 0))
	var rot_world: float = hero.rotation.y
	await pframes(10)
	ok(rot_world == rot0 and hero.rotation.y == rot0, "во время блокировки прицел не поворачивает: %.3f → %.3f" % [rot0, hero.rotation.y])
	hero.SetInputLocked(false)
	hero.AimAtWorldPoint(hero.global_position + Vector3(5, 0, 0))
	ok(absf(hero.rotation.y - (-PI / 2.0)) < 0.01, "после снятия прицел снова поворачивает: %.3f" % hero.rotation.y)
	hero.set("_aimDeadZone", 100000.0)
	await place_hero(Vector3.ZERO)

	print("== 5. Щит")
	action("block", true)
	await pframes(3)
	var raised: bool = hero.Shield.IsRaised
	hero.SetInputLocked(true)
	await physics_frame
	ok(raised and not hero.Shield.IsRaised, "поднятый щит опускается в ближайшем кадре")
	await pframes(10)
	ok(not hero.Shield.IsRaised, "зажатая ПКМ во время блокировки щит не поднимает")
	hero.SetInputLocked(false)
	await pframes(10)
	ok(not hero.Shield.IsRaised, "после снятия зажатая с блокировки ПКМ щит не поднимает")
	action("block", false)
	await physics_frame
	action("block", true)
	await pframes(3)
	ok(hero.Shield.IsRaised, "новое нажатие поднимает щит")
	action("block", false)
	await pframes(3)
	ok(not hero.Shield.IsRaised, "отпущенная ПКМ опускает щит")

	print("== 6. Перекат")
	scene.SelectMove(2)
	var roll: Node = hero.DodgeRoll
	await wait_move_ready(roll)
	await place_hero(Vector3.ZERO)
	await tap("block")
	var rolling: bool = roll.IsRolling
	var masked: bool = hero.collision_mask != HERO_MASK
	hero.SetInputLocked(true)
	ok(rolling and masked and not roll.IsRolling and hero.collision_mask == HERO_MASK and flat_speed() == 0.0,
		"идущий рывок оборван: маска прежняя (%d), скорость %.3f" % [hero.collision_mask, flat_speed()])
	var rx: Vector3 = hero.global_position
	await pframes(10)
	ok(Vector2(hero.global_position.x - rx.x, hero.global_position.z - rx.z).length() < 1e-4, "после обрыва герой стоит")
	await wait_move_ready(roll)
	await tap("block")
	ok(not roll.IsRolling and roll.CooldownLeft == 0.0, "во время блокировки рывок не начинается (перезарядка прошла)")
	hero.SetInputLocked(false)
	await tap("block")
	ok(roll.IsRolling, "после снятия ПКМ катит")
	await wait_move_ready(roll)

	print("== 7. Барьер")
	scene.SelectMove(3)
	var barrier: Node = hero.Barrier
	var def: Resource = load("res://data/moves/barrier.tres")
	await wait_move_ready(barrier)
	hero.Mana.Refill()
	await tap("block")
	var active: bool = barrier.IsActive
	hero.SetInputLocked(true)
	await pframes(5)
	ok(active and barrier.IsActive, "поднятый барьер при блокировке остаётся (%.2f с)" % barrier.TimeLeft)
	await pframes(int(round(def.Duration * 60.0)))
	ok(not barrier.IsActive, "барьер погас по времени во время блокировки")
	await wait_move_ready(barrier)
	hero.Mana.Refill()
	await tap("block")
	ok(not barrier.IsActive, "во время блокировки барьер не поднимается (перезарядка прошла, мана полная)")
	hero.SetInputLocked(false)
	await tap("block")
	ok(barrier.IsActive, "после снятия ПКМ поднимает барьер")
	await wait_move_ready(barrier)
	scene.SelectMove(1)
	await pframes(2)

	print("== 8. Смерть и оживление")
	await place_hero(Vector3.ZERO)
	hero.SetInputLocked(true)
	hero.Health.TakeDamage(100000.0)
	await pframes(2)
	ok(hero.IsDead and hero.IsInputLocked, "смерть при блокировке: герой мёртв, блокировка на месте")
	hero.Health.Restore()
	await pframes(2)
	ok(not hero.IsDead and hero.IsInputLocked, "оживление блокировку не снимает")
	action("move_right", true)
	await pframes(5)
	ok(flat_speed() == 0.0, "ожившего героя с блокировкой клавиши не двигают")
	hero.SetInputLocked(false)
	await pframes(5)
	ok(hero.velocity.x > 1.0, "после снятия ожившим героем снова управляют: %.2f м/с" % hero.velocity.x)
	action("move_right", false)
	await pframes(5)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
