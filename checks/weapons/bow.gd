extends SceneTree
# Проверка лука (шаг 5) на features/dev_tools/ranged_test.tscn без окна.
# Окно по умолчанию 1280×720, не равно базе интерфейса 1152×648: прицел мышью идёт через растяжение
# (canvas_items + expand). Ключ --size=<Ш>x<В> задаёт другой размер окна (16:9 крупнее, 4:3).
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --size=1920x1080]
const Mouse := preload("res://checks/common/mouse.gd")

var fails := 0
var checks := 0
var scene: Node
var hero: Node
var weapon: Node
var projectiles: Node
var target_a: Node
var target_b: Node
var target_far: Node
var frame := 0

var starts := []        # кадры AttackStarted
var ends := []          # кадры AttackEnded
var spawned := []       # [кадр, снаряд, позиция]
var proj_hits := []     # [цель, урон, крит] из Projectile.Hit
var weapon_hits := []   # из Weapon.HitLanded
var dealt := []         # из Hero.DamageDealt
var expired := []       # [кадр, позиция]

const AIM_H := 1.2
var last_sp := Vector2(640, 360)

func check(name: String, ok: bool, detail := "") -> void:
	checks += 1
	print(("PASS " if ok else "FAIL ") + name + ("" if detail == "" else "  [" + detail + "]"))
	if not ok:
		fails += 1

func frames(n: int) -> void:
	for i in n:
		await physics_frame
	await process_frame

func _on_physics() -> void:
	frame += 1

func aim_screen(world: Vector3) -> void:
	var cam: Camera3D = root.get_camera_3d()
	var p := Vector3(world.x, hero.global_position.y + AIM_H, world.z)
	var sp := cam.unproject_position(p)
	last_sp = sp
	var ev := InputEventMouseMotion.new()
	ev.position = Mouse.to_window(root, sp)
	ev.global_position = ev.position
	Input.parse_input_event(ev)

# Держит прицел на точке n кадров (камера едет за героем, экранную точку пересчитываем).
func hold_aim(world: Vector3, n: int) -> void:
	for i in n:
		aim_screen(world)
		await physics_frame
	await process_frame

func lmb(pressed: bool) -> void:
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_LEFT
	ev.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
	ev.pressed = pressed
	ev.position = Mouse.to_window(root, last_sp)
	ev.global_position = ev.position
	Input.parse_input_event(ev)

func expected(base: float, power: float, armor: float, crit: bool) -> float:
	var d := base * (1.0 + power)
	if crit:
		d *= 2.0
	return d * 100.0 / (100.0 + max(armor, 0.0))

func clear_log() -> void:
	starts.clear(); ends.clear(); spawned.clear(); proj_hits.clear(); weapon_hits.clear(); dealt.clear(); expired.clear()

func wait_no_projectiles(limit := 120) -> void:
	for i in limit:
		if projectiles.get_child_count() == 0:
			break
		await physics_frame
	await frames(2)

func wait_ready() -> void:
	# Конец текущего цикла лука: TryAttack снова возможен.
	for i in 200:
		if not weapon.IsBusy:
			break
		await physics_frame
	await frames(45)

func face(world: Vector3) -> void:
	await hold_aim(world, 20)

func heal_hero() -> void:
	hero.Health.Restore()

func _on_child(n: Node) -> void:
	if n.get_class() == "Node3D" and n.has_signal("Hit"):
		spawned.append([frame, n, Vector3.ZERO])
		var idx := spawned.size() - 1
		n.connect("Hit", func(t, d, c): proj_hits.append([t, d, c]))
		n.connect("Expired", func(): expired.append([frame, n.global_position]))
		# Позиция после Launch: в том же кадре, после AddChild
		(func(): if is_instance_valid(n): spawned[idx][2] = n.global_position).call_deferred()

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	physics_frame.connect(_on_physics)
	var size := Vector2i(1280, 720)
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--size="):
			var wh := arg.substr(7).split("x")
			size = Vector2i(int(wh[0]), int(wh[1]))
	root.size = size
	print("окно ", root.size)
	var packed: PackedScene = load("res://features/dev_tools/ranged_weapon_test.tscn")
	scene = packed.instantiate()
	scene._spawnOnReady = false
	root.add_child(scene)
	current_scene = scene
	hero = scene.get_node("Hero")
	weapon = hero.Weapon
	projectiles = scene.get_node("Projectiles")
	target_a = scene.get_node("TargetA")
	target_b = scene.get_node("TargetB")
	target_far = scene.get_node("TargetFar")
	projectiles.child_entered_tree.connect(_on_child)
	weapon.connect("AttackStarted", func(): starts.append(frame))
	weapon.connect("AttackEnded", func(): ends.append(frame))
	weapon.connect("HitLanded", func(t, d, c): weapon_hits.append([t, d, c]))
	hero.connect("DamageDealt", func(t, d, c): dealt.append([t, d, c]))
	await frames(10)

	# --- сборка сцены
	check("сцена: оружие героя — RangedWeapon", weapon.name == "Weapon1" and weapon.get_script().resource_path.ends_with("RangedWeapon.cs"), str(weapon.name))
	check("сцена: Def = bow.tres", weapon.Def != null and weapon.Def.Id == "bow" and weapon.Def.Type == 2, str(weapon.Def.Id if weapon.Def else null))
	check("сцена: ProjectileParent = Projectiles", weapon.ProjectileParent == projectiles)
	check("сцена: Damage/Range из bow.tres", is_equal_approx(weapon.Damage, 16.0) and is_equal_approx(weapon.Range, 18.0), "%s %s" % [weapon.Damage, weapon.Range])
	var tree: AnimationTree = hero.get_node("AnimationTree")
	var clip = tree.tree_root.get_node("AttackClip")
	check("сцена: клип атаки = 1H_Ranged_Shoot", clip.animation == &"1H_Ranged_Shoot", str(clip.animation))
	check("сцена: меч на месте, но не текущее оружие", hero.GetWeapon(1) != null and hero.GetWeapon(1).Def.Id == "sword" and hero.GetWeapon(1) != weapon)

	# --- прицел мышью без окна
	await face(target_a.global_position)
	var fwd: Vector3 = -hero.global_basis.z
	var to_a: Vector3 = (target_a.global_position - hero.global_position)
	to_a.y = 0
	var ang := rad_to_deg(fwd.angle_to(to_a.normalized()))
	check("прицел: мышь без окна поворачивает героя к мишени A", ang < 1.0, "%.2f°" % ang)

	# --- a) урон по формуле с Ловкостью
	var armor_a: float = target_a.get_node("StatsComponent").GetStat(14)
	for agi in [0.0, 10.0, 25.0]:
		hero.Stats.SetPrimaryBase(2, agi)
		await frames(2)
		var power: float = hero.Stats.GetStat(19)
		clear_log()
		var hp0: float = target_a.get_node("HealthComponent").Current
		await face(target_a.global_position)
		var ok_try: bool = hero.TryAttack()
		await frames(60)
		await wait_no_projectiles()
		var hp1: float = target_a.get_node("HealthComponent").Current
		var got := hp0 - hp1
		var crit: bool = proj_hits.size() == 1 and proj_hits[0][2]
		var exp := expected(16.0, power, armor_a, crit)
		check("a: Ловкость %d → RangedPower %.2f, урон %.3f (ждали %.3f%s)" % [agi, power, got, exp, ", крит" if crit else ""],
			ok_try and proj_hits.size() == 1 and abs(got - exp) < 0.01 and proj_hits[0][0] == target_a.get_node("HurtboxComponent"))
		await wait_ready()
	hero.Stats.SetPrimaryBase(2, 0.0)
	await frames(2)

	# --- b) стена гасит стрелу
	clear_log()
	var hp_b0: float = target_b.get_node("HealthComponent").Current
	await face(target_b.global_position)
	hero.TryAttack()
	await frames(60)
	await wait_no_projectiles()
	var hp_b1: float = target_b.get_node("HealthComponent").Current
	check("b: мишень B за стеной цела", is_equal_approx(hp_b0, hp_b1), "%s → %s" % [hp_b0, hp_b1])
	check("b: снаряд погас (Expired) о стену на её грани x≈3,8", expired.size() == 1 and abs(expired[0][1].x - 3.8) < 0.05, str(expired))
	check("b: снаряд удалён", spawned.size() == 1 and not is_instance_valid(spawned[0][1]) and projectiles.get_child_count() == 0)
	await wait_ready()

	# b2) тонкая стена вплотную: точка вылета за стеной, стрела всё равно гаснет
	var thin := StaticBody3D.new()
	thin.collision_layer = 1
	thin.collision_mask = 0
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(0.1, 2.5, 3.0)
	cs.shape = box
	thin.add_child(cs)
	scene.add_child(thin)
	thin.global_position = Vector3(-10.0, 1.25, 6.0)
	target_b.global_position = Vector3(-7.0, 0.0, 6.0)
	hero.global_position = Vector3(-10.6, 0.0, 6.0)  # капсула 0,5: грань тела x=-10,1, стена -10,05…-9,95, точка вылета x≈-9,8
	await face(target_b.global_position)
	clear_log()
	var hp_t0: float = target_b.get_node("HealthComponent").Current
	hero.TryAttack()
	await frames(60)
	await wait_no_projectiles()
	var muzzle_x: float = weapon.get_node("Muzzle").global_position.x
	check("b2: точка вылета за тонкой стеной (x=%.2f > -9,95)" % muzzle_x, muzzle_x > -9.95)
	check("b2: стрела у тонкой стены вплотную гаснет, мишень за ней цела",
		is_equal_approx(hp_t0, target_b.get_node("HealthComponent").Current) and expired.size() == 1 and proj_hits.is_empty(),
		"hp %s→%s, expired %s" % [hp_t0, target_b.get_node("HealthComponent").Current, str(expired)])
	thin.queue_free()
	target_b.global_position = Vector3(7.0, 0.0, 0.0)
	hero.global_position = Vector3.ZERO
	await frames(30)
	await wait_ready()

	# --- c) темп и скорость атаки: TryAttack каждый кадр
	for agi in [0.0, 50.0]:
		hero.Stats.SetPrimaryBase(2, agi)
		await frames(2)
		var mult: float = hero.Stats.GetStat(16)
		check("c: Ловкость %d → множитель скорости атаки оружия %.2f" % [agi, mult], is_equal_approx(weapon.AttackSpeed, mult), str(weapon.AttackSpeed))
		await face(target_a.global_position + Vector3(3, 0, 0))
		clear_log()
		for i in 200:
			aim_screen(target_a.global_position + Vector3(3, 0, 0))
			hero.TryAttack()
			await physics_frame
		await frames(1)
		var cycle := 1.0 / (1.5 * mult) * 60.0
		var intervals := []
		for i in range(1, starts.size()):
			intervals.append(starts[i] - starts[i - 1])
		# Таймер идёт по кадрам: интервал — ближайшее целое число кадров не меньше расчётного.
		# Первый интервал на кадр длиннее: первый TryAttack цикла вызван из простоя, до шага физики, и записан кадром раньше.
		var want := ceili(cycle - 0.001)
		var ok := starts.size() >= 3
		for i in intervals.size():
			if intervals[i] != want and not (i == 0 and intervals[i] == want + 1):
				ok = false
		check("c: интервал выстрелов %d кадров (расчёт 1/(1,5×%.2f) с = %.2f кадра), выстрелов %d" % [want, mult, cycle, starts.size()], ok, str(intervals))
		var rel_ok := spawned.size() == starts.size() or spawned.size() == starts.size() - 1
		var draw := 0.2 / mult * 60.0
		for i in min(spawned.size(), starts.size()):
			if abs((spawned[i][0] - starts[i]) - draw) > 1.01:
				rel_ok = false
		check("c: стрела вылетает через натяжение %.2f шага (счёт кадров скрипта, старт записан кадром раньше)" % draw, rel_ok,
			str(spawned.map(func(s): return s[0])) + " / " + str(starts))
		var end_ok := true
		for i in min(ends.size(), starts.size()):
			if abs((ends[i] - starts[i]) - draw) > 1.01:
				end_ok = false
		check("c: AttackEnded в кадре вылета стрелы (конец натяжения)", end_ok and ends.size() >= starts.size() - 1, str(ends) + " / " + str(starts))
		await wait_no_projectiles(200)
		await wait_ready()
	hero.Stats.SetPrimaryBase(2, 0.0)
	await frames(2)

	# --- c2) темп в кадрах движка (Engine.get_physics_frames), удержание ЛКМ, циклы кратные кадру
	var pf_starts := []
	var pf_spawns := []
	var on_s := func(): pf_starts.append(Engine.get_physics_frames())
	var on_c := func(n): pf_spawns.append(Engine.get_physics_frames())
	weapon.connect("AttackStarted", on_s)
	projectiles.child_entered_tree.connect(on_c)
	for m: float in [1.0, 4.0 / 3.0, 10.0 / 9.0, 0.8]:
		weapon.AttackSpeed = m
		pf_starts.clear(); pf_spawns.clear()
		lmb(true)
		await hold_aim(target_a.global_position + Vector3(-3, 0, 0), 260)
		lmb(false)
		await hold_aim(target_a.global_position + Vector3(-3, 0, 0), 80)
		var want_cycle := roundi(60.0 / (1.5 * m))
		var want_draw := ceili(12.0 / m - 0.001) - 1
		var ivs2 := []
		for i in range(1, pf_starts.size()): ivs2.append(pf_starts[i] - pf_starts[i - 1])
		var drs := []
		for i in min(pf_spawns.size(), pf_starts.size()): drs.append(pf_spawns[i] - pf_starts[i])
		check("c2: множитель %.4f — интервал ровно %d кадров" % [m, want_cycle], ivs2.size() >= 3 and ivs2.all(func(v): return v == want_cycle), str(ivs2))
		check("c2: множитель %.4f — стрела через %d кадров после кадра AttackStarted" % [m, want_draw], drs.size() >= 3 and drs.all(func(v): return v == want_draw), str(drs))
		await wait_no_projectiles(200)
		await wait_ready()
	weapon.disconnect("AttackStarted", on_s)
	projectiles.child_entered_tree.disconnect(on_c)
	hero.Stats.SetPrimaryBase(2, 1.0)
	hero.Stats.SetPrimaryBase(2, 0.0)
	await frames(2)

	# --- d) удержание ЛКМ
	await face(target_a.global_position + Vector3(-3, 0, 0))
	clear_log()
	var f0 := frame
	lmb(true)
	await hold_aim(target_a.global_position + Vector3(-3, 0, 0), 150)
	lmb(false)
	var f1 := frame
	await hold_aim(target_a.global_position + Vector3(-3, 0, 0), 90)
	var after := starts.filter(func(s): return s > f1 + 1)
	var ivs := []
	for i in range(1, starts.size()):
		ivs.append(starts[i] - starts[i - 1])
	var ok_d := starts.size() >= 3 and after.is_empty()
	for iv in ivs:
		if abs(iv - 40.0) > 1.01:
			ok_d = false
	check("d: удержание ЛКМ 2,5 с даёт серию (%d выстрелов, интервалы %s кадров), после отпускания выстрелов нет" % [starts.size(), str(ivs)], ok_d, "первый на кадре +%d" % (starts[0] - f0 if starts.size() > 0 else -1))
	await wait_no_projectiles(200)
	await wait_ready()

	# --- e) Cancel и Enabled=false посреди натяжения
	for mode in ["Cancel", "Enabled=false"]:
		clear_log()
		await face(target_a.global_position)
		var hp_e0: float = target_a.get_node("HealthComponent").Current
		var ok_start: bool = hero.TryAttack()
		await frames(5)
		var busy_before: bool = weapon.IsBusy
		if mode == "Cancel":
			weapon.Cancel()
		else:
			weapon.Enabled = false
		var ended_now := ends.size()
		var retry: bool = weapon.TryAttackAt(target_a.global_position, target_a.global_position)
		await frames(60)
		check("e: %s посреди натяжения — стрела не вылетела, AttackEnded один раз, урона нет" % mode,
			ok_start and busy_before and spawned.is_empty() and ended_now == 1 and ends.size() == 1 and not weapon.IsBusy
			and is_equal_approx(hp_e0, target_a.get_node("HealthComponent").Current),
			"spawned %d ends %s" % [spawned.size(), str(ends)])
		check("e: %s — сразу после прерывания новый выстрел не начинается (цикл не сброшен)" % mode, not retry)
		if mode != "Cancel":
			weapon.Enabled = true
		await frames(2)
		clear_log()
		var ok_again: bool = hero.TryAttack()
		await frames(60)
		await wait_no_projectiles()
		check("e: %s — после конца цикла лук снова стреляет" % mode, ok_again and spawned.size() == 1 and proj_hits.size() == 1)
		await wait_ready()
	# Cancel без выстрела ничего не шлёт
	clear_log()
	weapon.Cancel()
	await frames(2)
	check("e: Cancel без выстрела — без AttackEnded", ends.is_empty())

	# --- f) зерно крита и g) сигналы на каждое попадание
	hero.Stats.SetPrimaryBase(2, 50.0)  # быстрее: цикл 0,44 с
	await frames(2)
	var hp_a: Node = target_a.get_node("HealthComponent")
	hp_a.SetMaxHealth(100000.0)
	hp_a.Restore()
	var runs := []
	for r in 2:
		hp_a.Restore()
		clear_log()
		weapon.SetCritSeed(777)
		await face(target_a.global_position)
		for i in 60 * 30:
			aim_screen(target_a.global_position)
			hero.TryAttack()
			await physics_frame
			if starts.size() >= 60 and not weapon.IsBusy:
				break
		await wait_no_projectiles(200)
		runs.append([proj_hits.map(func(h): return [snapped(h[1], 0.0001), h[2]]), weapon_hits.size(), dealt.size(), proj_hits.size(), starts.size()])
	var crits: int = runs[0][0].filter(func(h): return h[1]).size()
	check("f: два прогона по %d выстрелов с зерном 777 совпадают (критов %d)" % [runs[0][4], crits], runs[0][0] == runs[1][0] and runs[0][0].size() >= 60 and crits > 0, "%d / %d попаданий" % [runs[0][0].size(), runs[1][0].size()])
	hp_a.Restore()
	clear_log()
	weapon.SetCritSeed(778)
	for i in 60 * 30:
		aim_screen(target_a.global_position)
		hero.TryAttack()
		await physics_frame
		if starts.size() >= 60 and not weapon.IsBusy:
			break
	await wait_no_projectiles(200)
	var other = proj_hits.map(func(h): return [snapped(h[1], 0.0001), h[2]])
	check("f: другое зерно даёт другую последовательность", other != runs[0][0])
	for r in runs:
		check("g: HitLanded %d, DamageDealt %d на %d попаданий" % [r[1], r[2], r[3]], r[1] == r[3] and r[2] == r[3] and r[3] == r[4])
	var same_args := true
	for i in proj_hits.size():
		if weapon_hits[i][1] != proj_hits[i][1] or dealt[i][1] != proj_hits[i][1] or weapon_hits[i][0] != proj_hits[i][0]:
			same_args = false
	check("g: аргументы HitLanded и DamageDealt совпадают с Projectile.Hit", same_args and proj_hits.size() == dealt.size())
	hero.Stats.SetPrimaryBase(2, 0.0)
	await frames(2)
	await wait_ready()

	# --- дальность: мишень C в 20 м за спиной не задета, стрела проходит ровно 18 м
	clear_log()
	var hp_c0: float = target_far.get_node("HealthComponent").Current
	await face(target_far.global_position)
	hero.TryAttack()
	await frames(80)
	await wait_no_projectiles()
	var travelled := 0.0
	if expired.size() == 1 and spawned.size() == 1:
		travelled = Vector2(expired[0][1].x - spawned[0][2].x, expired[0][1].z - spawned[0][2].z).length()
	check("дальность: стрела исчезла, пройдя %.2f м (Range 18), мишень в 20 м цела" % travelled,
		expired.size() == 1 and abs(travelled - 18.0) < 0.05 and is_equal_approx(hp_c0, target_far.get_node("HealthComponent").Current))
	await wait_ready()

	# --- точка вылета
	clear_log()
	await face(target_a.global_position)
	hero.TryAttack()
	await frames(20)
	var m_exp: Vector3 = hero.global_transform * Vector3(0.27, 1.0, -0.8)
	check("вылет: стрела стартует из Muzzle (%.2f; %.2f; %.2f), у правой руки" % [m_exp.x, m_exp.y, m_exp.z],
		spawned.size() == 1 and spawned[0][2].distance_to(m_exp) < 0.02, str(spawned[0][2]) if spawned.size() > 0 else "нет")
	await wait_no_projectiles()
	await wait_ready()

	# --- h) лук убивает скелета
	heal_hero()
	hero.global_position = Vector3.ZERO
	await frames(10)
	clear_log()
	var sk = scene.SpawnSkeleton(Vector3(-6, 0, -12))
	var died := [false]
	sk.connect("Died", func(): died[0] = true)
	await frames(5)
	var sk_hp0: float = sk.Health.MaxHealth
	var sk_armor: float = sk.Stats.GetStat(14)
	lmb(true)
	var t0 := frame
	for i in 600:
		if died[0]:
			break
		if is_instance_valid(sk):
			aim_screen(sk.global_position)
		await physics_frame
	lmb(false)
	var sk_hurtbox: Node = sk.get_node("HurtboxComponent") if is_instance_valid(sk) else null
	var on_sk := proj_hits.filter(func(h): return h[0] == sk_hurtbox)
	var exp_hit := expected(16.0, 0.0, sk_armor, false)
	var dmg_ok := true
	for h in proj_hits:
		if abs(h[1] - expected(16.0, 0.0, sk_armor, h[2])) > 0.01:
			dmg_ok = false
	check("h: лук убил скелета (HP %d, броня %d) за %d попаданий, %.2f с от первого нажатия" % [sk_hp0, sk_armor, on_sk.size(), (frame - t0) / 60.0], died[0] and on_sk.size() == proj_hits.size(), "всего попаданий %d" % proj_hits.size())
	check("h: урон по скелету = %.2f за попадание (без крита)" % exp_hit, dmg_ok and proj_hits.size() >= 2, str(proj_hits.map(func(h): return [snapped(h[1], 0.01), h[2]])))
	check("h: DamageDealt на каждое попадание по скелету", dealt.size() == proj_hits.size())
	await frames(30)

	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
