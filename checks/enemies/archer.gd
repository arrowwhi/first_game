extends SceneTree
# Проверки скелета-стрелка (шаг 7) на archer_test.tscn. Запуск:
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
# Пороги с запасом: обход соседей в движке многопоточный.
const Mouse := preload("res://checks/common/mouse.gd")

var fails := 0
var checks := 0
var scene: Node3D
var hero: CharacterBody3D
var archer_scene: PackedScene
var taken := []     # [damage, source]
var blocked := []   # [absorbed, source]
var spawned := []   # снаряды, появившиеся в сцене
var DEF

const EMPTY := Vector2(576, 560)

func ok(cond: bool, msg: String, detail = "") -> void:
	checks += 1
	if not cond:
		fails += 1
	print(("PASS " if cond else "FAIL ") + msg + ("" if str(detail) == "" else "  [" + str(detail) + "]"))

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func mouse_right(pressed: bool) -> void:
	var mv := InputEventMouseMotion.new()
	mv.position = Mouse.to_window(root, EMPTY)
	mv.global_position = mv.position
	Input.parse_input_event(mv)
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_RIGHT
	ev.button_mask = MOUSE_BUTTON_MASK_RIGHT if pressed else 0
	ev.pressed = pressed
	ev.position = Mouse.to_window(root, EMPTY)
	ev.global_position = ev.position
	Input.parse_input_event(ev)

func _initialize() -> void:
	run.call_deferred()

func load_scene(hero_pos: Vector3) -> void:
	change_scene_to_file("res://features/dev_tools/archer_test.tscn")
	await frames(3)
	scene = current_scene
	scene.set("_logStates", false)
	hero = scene.get_node("Hero")
	hero.set("_aimDeadZone", 100000.0)
	archer_scene = load("res://features/enemies/archer/skeleton_archer.tscn")
	DEF = load("res://data/enemies/skeleton_archer.tres")
	for a in scene.get_node("Archers").get_children():
		a.free()
	hero.global_position = hero_pos
	hero.rotation = Vector3.ZERO
	taken.clear(); blocked.clear(); spawned.clear()
	var hb = hero.get_node("HurtboxComponent")
	hb.HitTaken.connect(func(d, s): taken.append([d, s]))
	hb.HitBlocked.connect(func(a, s): blocked.append([a, s]))
	scene.child_entered_tree.connect(func(n): if n.name.begins_with("Projectile"): spawned.append(n))
	await frames(2)

func spawn(pos: Vector3) -> Node3D:
	var a: Node3D = archer_scene.instantiate()
	a.Setup(hero)
	scene.get_node("Archers").add_child(a, true)
	a.global_position = pos
	return a

func st(a) -> String:
	if not is_instance_valid(a) or a.StateMachine.Current == null:
		return "-"
	return str(a.StateMachine.Current.name)

func phase(a) -> int:
	return a.StateMachine.Current.Phase if st(a) == "RangedAttack" else -1

func hdist(a: Node3D, b: Node3D) -> float:
	var d = a.global_position - b.global_position
	d.y = 0
	return d.length()

func live_projectiles() -> Array:
	var res := []
	for p in spawned:
		if is_instance_valid(p) and not p.IsFinished:
			res.append(p)
	return res

func run() -> void:
	root.size = Vector2i(1152, 648)
	await scenario_a()
	await scenario_b()
	await scenario_c()
	await scenario_c5()
	await scenario_e()
	await scenario_f()
	await scenario_g()
	await scenario_h()
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)

# ---------- a) дистанция ----------
func scenario_a() -> void:
	print("--- a) дистанция")
	await load_scene(Vector3(0, 0, 4))
	var a = spawn(Vector3(0, 0, -12))
	var seen := {}
	for i in 60 * 9:
		seen[st(a)] = true
		await physics_frame
	var d = hdist(a, hero)
	ok(d >= DEF.PreferredRange - 1.0 and d <= DEF.PreferredRange + 0.5 + 0.3, "a1: подошёл и держит дистанцию около PreferredRange", "%.2f м, состояния %s" % [d, seen.keys()])
	ok(seen.has("KeepDistance") and seen.has("RangedAttack") and spawned.size() >= 2, "a1: из стойки стреляет", "стрел %d" % spawned.size())
	hero.Health.Restore()

	# Герой подошёл ближе MinRange: стрелок отходит.
	var dir = (a.global_position - hero.global_position); dir.y = 0; dir = dir.normalized()
	hero.global_position = a.global_position - dir * 3.0
	await frames(1)
	var d0 = hdist(a, hero)
	var shots0 = spawned.size()
	var close_shots := 0
	var maxd = d0
	for i in 60 * 4:
		if spawned.size() > shots0 and hdist(a, hero) < DEF.MinRange - 0.2:
			close_shots += 1
		shots0 = spawned.size()
		maxd = max(maxd, hdist(a, hero))
		await physics_frame
	ok(maxd >= DEF.MinRange - 0.1 and maxd - d0 >= 0.8, "a2: ближе MinRange — отходит до MinRange", "%.2f → макс %.2f м" % [d0, maxd])
	ok(close_shots == 0, "a2: отходя на свободном месте, не стреляет вблизи", "выстрелов ближе MinRange %d" % close_shots)
	hero.Health.Restore()

	# Зажат в угол: стреляет вблизи.
	await load_scene(Vector3(11.5, 0, -11.5))
	a = spawn(Vector3(14.0, 0, -14.0))
	var shot_close := false
	var hit_close := false
	for i in 60 * 6:
		if spawned.size() > 0 and hdist(a, hero) < DEF.MinRange:
			shot_close = true
		if taken.size() > 0:
			hit_close = true
			break
		await physics_frame
	ok(shot_close and hit_close, "a3: зажатый в углу стреляет вблизи и попадает", "дистанция %.2f, стрел %d, попаданий %d, стрелок у (%.1f, %.1f)" % [hdist(a, hero), spawned.size(), taken.size(), a.global_position.x, a.global_position.z])

# ---------- b) прямая, промах, попадание, d) о стену ----------
func scenario_b() -> void:
	print("--- b) прямая стрела, промах, попадание; d) гаснет о стену")
	await load_scene(Vector3(0, 0, 4))
	var a = spawn(Vector3(0, 0, -4))
	# Во время замаха герой шагает в сторону: стрела должна лететь туда, где он был в конце замаха.
	ok(await wait_until(func(): return phase(a) == 0, 600), "b0: стрелок начал замах")
	await frames(10)
	hero.global_position = Vector3(1.0, 0, 4)
	ok(await wait_until(func(): return spawned.size() > 0, 120), "b1: стрела вылетела в конце замаха")
	var p: Node3D = spawned[0]
	var hero_at_release = hero.global_position
	var start = p.global_position
	var y0 = start.y
	var max_dy := 0.0
	var max_dev := 0.0
	var dir = hero_at_release - start; dir.y = 0; dir = dir.normalized()
	var n0 = taken.size()
	var h0 = hero.Health.Current
	while is_instance_valid(p) and not p.IsFinished:
		var off = p.global_position - start
		max_dy = max(max_dy, abs(p.global_position.y - y0))
		var flat = Vector3(off.x, 0, off.z)
		max_dev = max(max_dev, (flat - dir * flat.dot(dir)).length())
		await physics_frame
	ok(abs(y0 - (a.global_position.y + 1.2)) < 0.01, "b1: стрела летит на высоте линии огня (ось стрелка + 1,2 м)", "высота %.3f, стрелок %.3f" % [y0, a.global_position.y])
	ok(max_dy < 0.001 and max_dev < 0.02, "b1: стрела летит по прямой по горизонтали в точку героя на конец замаха", "dy %.4f, отклонение %.4f м" % [max_dy, max_dev])
	await frames(2)
	var dmg = h0 - hero.Health.Current
	ok(taken.size() == n0 + 1 and is_equal_approx(dmg, DEF.AttackDamage), "b2: неподвижный герой получает урон AttackDamage", "урон %.2f, ожидалось %.2f" % [dmg, DEF.AttackDamage])

	# Промах: после вылета герой шагает в сторону.
	hero.Health.Restore()
	var shots = spawned.size()
	ok(await wait_until(func(): return spawned.size() > shots, 60 * 6), "b3: следующая стрела")
	var p2: Node3D = spawned[spawned.size() - 1]
	var expired := [false]
	p2.Expired.connect(func(): expired[0] = true)
	hero.global_position += Vector3(2.0, 0, 0)
	var n1 = taken.size()
	var last = p2.global_position
	while is_instance_valid(p2) and not p2.IsFinished:
		last = p2.global_position
		await physics_frame
	ok(taken.size() == n1, "b3: герой шагнул в сторону после вылета — промах", "попаданий %d" % (taken.size() - n1))
	ok(expired[0] and abs(last.z - 15.0) < 0.6, "d: стрела гаснет о стену (южная стена z = 15)", "последняя позиция %s, Expired %s" % [last, expired[0]])

# ---------- c) колонна ----------
func scenario_c() -> void:
	print("--- c) колонна между стрелком и героем")
	# Колонна 1,5 × 1,5 в (5, −3). Стрелок и герой по разные стороны на 7 м: полоса держания дистанции.
	await load_scene(Vector3(5, 0, 0.5))
	var a = spawn(Vector3(5, 0, -6.5))
	var seen := {}
	var blocked_shots := 0
	var reposition_at := -1
	var first_shot_at := -1
	var shots0 := 0
	var space = scene.get_world_3d().direct_space_state
	for i in 60 * 10:
		var s = st(a)
		seen[s] = true
		if s == "Reposition" and reposition_at < 0:
			reposition_at = i
		if spawned.size() > shots0:
			shots0 = spawned.size()
			if first_shot_at < 0:
				first_shot_at = i
			# В момент выстрела линия огня открыта: луч от стрелка до героя на высоте стрелы не задевает стену.
			var p: Node3D = spawned[spawned.size() - 1]
			var from = p.global_position
			var to = Vector3(hero.global_position.x, from.y, hero.global_position.z)
			var q = PhysicsRayQueryParameters3D.create(from, to, 1)
			if not space.intersect_ray(q).is_empty():
				blocked_shots += 1
		if taken.size() > 0:
			break
		await physics_frame
	ok(reposition_at >= 0, "c1: цель за колонной — стрелок уходит в Reposition", "кадр %d, состояния %s" % [reposition_at, seen.keys()])
	ok(blocked_shots == 0, "c2: в колонну не стреляет", "выстрелов в закрытую цель %d" % blocked_shots)
	ok(first_shot_at > reposition_at and taken.size() > 0, "c3: вышел на линию огня, выстрелил и попал", "выстрел на кадре %d, попаданий %d, стрелок у (%.1f, %.1f)" % [first_shot_at, taken.size(), a.global_position.x, a.global_position.z])

	# Цель далеко за колонной: из погони тоже не стреляет в колонну, а обходит.
	await load_scene(Vector3(5, 0, 0.5))
	a = spawn(Vector3(5, 0, -12.0))
	blocked_shots = 0
	shots0 = 0
	for i in 60 * 10:
		if spawned.size() > shots0:
			shots0 = spawned.size()
			var p: Node3D = spawned[spawned.size() - 1]
			var from = p.global_position
			var q = PhysicsRayQueryParameters3D.create(from, Vector3(hero.global_position.x, from.y, hero.global_position.z), 1)
			var hit = space.intersect_ray(q)
			if not hit.is_empty():
				blocked_shots += 1
				print("   DEBUG blocked: снаряд %s, стрелок %s, герой %s, точка %s, кадр %d, состояние %s" % [from, a.global_position, hero.global_position, hit.position, i, st(a)])
		if taken.size() > 0:
			break
		await physics_frame
	ok(blocked_shots == 0 and taken.size() > 0, "c4: из погони за колонной — не стреляет в колонну, обходит и попадает", "в колонну %d, попаданий %d" % [blocked_shots, taken.size()])

func scenario_c5() -> void:
	# Дёрганье: герой стоит за колонной 12 с, считаем входы в Reposition и выстрелы.
	await load_scene(Vector3(5, 0, 0.5))
	var a = spawn(Vector3(5, 0, -6.5))
	var entries := 0
	var prev := ""
	for i in 60 * 12:
		var s = st(a)
		if s == "Reposition" and prev != "Reposition":
			entries += 1
		prev = s
		hero.Health.Restore()
		await physics_frame
	ok(entries <= 3 and spawned.size() >= 3, "c5: за 12 с у колонны стрелок не мечется и стреляет", "входов в Reposition %d, стрел %d, стрелок у (%.1f, %.1f), до героя %.1f" % [entries, spawned.size(), a.global_position.x, a.global_position.z, hdist(a, hero)])

# ---------- e) щит ----------
func scenario_e() -> void:
	print("--- e) щит героя спереди и сзади")
	await load_scene(Vector3(0, 0, 4))
	var shield = hero.Shield
	# Щит доступен только с мечом в руках: при стартовой паре меч + лук меч в слоте 0, но проверяем явно.
	if hero.Weapon == null or hero.Weapon.Def.Type != 1:   # WeaponType.Melee = 1
		hero.SwapWeapon()
		await frames(2)
	ok(hero.Weapon != null and hero.Weapon.Def.Type == 1 and shield.Available, "e0: в руках меч, щит доступен", "слот %d" % hero.ActiveSlot)
	mouse_right(true)
	await frames(2)
	hero.rotation = Vector3.ZERO   # взгляд на −Z, на стрелка
	var a = spawn(Vector3(0, 0, -4))
	var absorbed := [0]
	ok(shield.IsRaised, "e0: щит поднят")
	var h0 = hero.Health.Current
	var d0 = shield.Durability
	ok(await wait_until(func(): return spawned.size() > 0, 600), "e1: стрела вылетела")
	spawned[0].Absorbed.connect(func(_t, _a): absorbed[0] += 1)
	await wait_until(func(): return blocked.size() + taken.size() > 0, 120)
	await frames(2)
	ok(blocked.size() == 1 and taken.size() == 0 and hero.Health.Current == h0 and shield.Durability < d0 and absorbed[0] == 1,
		"e1: щит спереди поглощает стрелу (Absorbed, урона нет)", "blocked %d taken %d здоровье %s→%s прочность %s→%s" % [blocked.size(), taken.size(), h0, hero.Health.Current, d0, shield.Durability])
	ok(not is_instance_valid(spawned[0]) or spawned[0].IsFinished, "e1: стрела погасла о щит")

	# Сзади: герой отвернулся, щит поднят — урон проходит.
	hero.rotation = Vector3(0, PI, 0)
	await frames(1)
	h0 = hero.Health.Current
	d0 = shield.Durability
	var shots = spawned.size()
	blocked.clear(); taken.clear()
	ok(await wait_until(func(): return spawned.size() > shots, 60 * 6), "e2: следующая стрела")
	await wait_until(func(): return blocked.size() + taken.size() > 0, 120)
	await frames(2)
	ok(shield.IsRaised and taken.size() == 1 and blocked.size() == 0 and is_equal_approx(h0 - hero.Health.Current, DEF.AttackDamage) and shield.Durability == d0,
		"e2: щит сзади не спасает, урон AttackDamage", "taken %d blocked %d здоровье %s→%s прочность %s→%s" % [taken.size(), blocked.size(), h0, hero.Health.Current, d0, shield.Durability])
	mouse_right(false)
	await frames(2)

# ---------- f) смерть в каждом состоянии, смерть и удаление цели в замахе ----------
func kill_in(name: String, setup: Callable, reach: Callable, limit: int) -> void:
	await load_scene(Vector3(0, 0, 4))
	var a = setup.call()
	var reached = await wait_until(func(): return reach.call(a), limit)
	var died := [0]
	a.Died.connect(func(): died[0] += 1)
	var shots = spawned.size()
	var state_before = st(a)
	a.get_node("HealthComponent").TakeDamage(1000.0)
	await frames(1)
	var dead_ok = is_instance_valid(a) and st(a) == "Dead" and not a.Hitbox.monitoring
	await frames(60 * 3)
	ok(reached and died[0] == 1 and dead_ok and not is_instance_valid(a) and spawned.size() == shots,
		"f: смерть в %s" % name, "дошёл %s (%s), Died %d, Dead %s, удалён %s, новых стрел %d" % [reached, state_before, died[0], dead_ok, not is_instance_valid(a), spawned.size() - shots])

func scenario_f() -> void:
	print("--- f) смерть стрелка в каждом состоянии")
	await kill_in("Idle", func():
		hero.Health.TakeDamage(1000.0)
		return spawn(Vector3(0, 0, -6)), func(a): return st(a) == "Idle", 30)
	await kill_in("Chase", func(): return spawn(Vector3(0, 0, -12)), func(a): return st(a) == "Chase", 60)
	await kill_in("KeepDistance", func(): return spawn(Vector3(0, 0, -4)), func(a): return st(a) == "KeepDistance", 600)
	await kill_in("Reposition", func():
		hero.global_position = Vector3(5, 0, 0.5)
		return spawn(Vector3(5, 0, -6.5)), func(a): return st(a) == "Reposition", 600)
	await kill_in("RangedAttack (замах)", func(): return spawn(Vector3(0, 0, -4)), func(a): return phase(a) == 0 and a.StateMachine.Current.PhaseTime > 0.3, 600)
	await kill_in("RangedAttack (восстановление)", func(): return spawn(Vector3(0, 0, -4)), func(a): return phase(a) == 2, 600)
	await kill_in("HitStun", func(): return spawn(Vector3(0, 0, -4)), func(a):
		if st(a) == "KeepDistance":
			a.get_node("HurtboxComponent").TakeHit(1.0, hero.global_position)
		return st(a) == "HitStun", 600)

	print("--- f) цель умерла или удалена посреди замаха")
	await load_scene(Vector3(0, 0, 4))
	var a = spawn(Vector3(0, 0, -4))
	await wait_until(func(): return phase(a) == 0 and a.StateMachine.Current.PhaseTime > 0.3, 600)
	hero.Health.TakeDamage(1000.0)
	var s_after = st(a)
	await frames(60 * 2)
	ok(s_after == "Idle" and spawned.size() == 0 and st(a) == "Idle", "f: цель умерла в замахе — сразу Idle, стрела не вылетела", "состояние %s, стрел %d" % [s_after, spawned.size()])

	await load_scene(Vector3(0, 0, 4))
	a = spawn(Vector3(0, 0, -4))
	await wait_until(func(): return phase(a) == 0 and a.StateMachine.Current.PhaseTime > 0.3, 600)
	# Следящая камера сцены смотрит на героя: её убираем вместе с ним, иначе ошибки камеры, а не стрелка.
	scene.get_node("FollowCamera").queue_free()
	hero.queue_free()
	await frames(60 * 2)
	ok(st(a) == "Idle" and spawned.size() == 0, "f: цель удалена в замахе — Idle, стрела не вылетела", "состояние %s, стрел %d" % [st(a), spawned.size()])

	# Выключенный (ProcessMode = Disabled) посреди замаха стрелок стрелу не выпускает.
	await load_scene(Vector3(0, 0, 4))
	a = spawn(Vector3(0, 0, -4))
	await wait_until(func(): return phase(a) == 0 and a.StateMachine.Current.PhaseTime > 0.3, 600)
	a.process_mode = Node.PROCESS_MODE_DISABLED
	await frames(60 * 2)
	ok(spawned.size() == 0, "f: выключенный в замахе стрелок не стреляет", "стрел %d" % spawned.size())
	a.process_mode = Node.PROCESS_MODE_INHERIT
	ok(await wait_until(func(): return spawned.size() > 0, 120), "f: включённый снова — достреливает замах")

# ---------- g) смерть стрелка при летящей стреле ----------
func scenario_g() -> void:
	print("--- g) смерть стрелка, пока стрела летит")
	for variant in ["смерть", "смерть и немедленное удаление узла"]:
		await load_scene(Vector3(0, 0, 4))
		var a = spawn(Vector3(0, 0, -4))
		await wait_until(func(): return spawned.size() > 0, 600)
		var p = spawned[0]
		var h0 = hero.Health.Current
		a.get_node("HealthComponent").TakeDamage(1000.0)
		if variant != "смерть":
			a.free()
		await wait_until(func(): return not is_instance_valid(p) or p.IsFinished, 180)
		await frames(2)
		ok(taken.size() == 1 and is_equal_approx(h0 - hero.Health.Current, DEF.AttackDamage), "g: %s — стрела долетает и бьёт на AttackDamage" % variant, "попаданий %d, урон %.2f" % [taken.size(), h0 - hero.Health.Current])

# ---------- h) несколько стрелков ----------
func scenario_h() -> void:
	print("--- h) три стрелка рядом")
	await load_scene(Vector3(0, 0, 4))
	var arr = [spawn(Vector3(-0.6, 0, -10)), spawn(Vector3(0, 0, -10)), spawn(Vector3(0.6, 0, -10))]
	var min_d := 100.0
	for i in 60 * 10:
		if i > 60 * 2:
			for x in 3:
				for y in range(x + 1, 3):
					min_d = min(min_d, hdist(arr[x], arr[y]))
		hero.Health.Restore()
		await physics_frame
	var dists = []
	for e in arr:
		dists.append("%.1f" % hdist(e, hero))
	ok(min_d >= 0.8, "h: стрелки не стоят друг в друге (наименьшее расстояние между центрами после 2 с)", "%.2f м, до героя %s" % [min_d, dists])
