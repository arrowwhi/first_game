extends SceneTree

var scene: Node
var hero: Node
var weapon: Node
var staff: Resource
var meteor: Resource
var passes := 0
var fails := 0

var hits := []      # [target, damage, crit] из Weapon.HitLanded текущего оружия
var dealt := []     # то же из Hero.DamageDealt
var started := 0
var ended := 0
var frame := 0

const NAMES := ["TargetA", "TargetB", "TargetC", "TargetD", "TargetM", "TargetW"]

func _initialize() -> void:
	run()

func check(cond: bool, msg: String) -> void:
	if cond:
		passes += 1
		print("PASS ", msg)
	else:
		fails += 1
		print("FAIL ", msg)

func near(a: float, b: float, eps := 0.01) -> bool:
	return absf(a - b) <= eps

func frames(n: int) -> void:
	for i in n:
		await physics_frame
		frame += 1

func tgt(name: String) -> Node3D:
	return scene.get_node(name)

func hp(name: String) -> float:
	return scene.get_node(name + "/HealthComponent").Current

func hurtbox(name: String) -> Node:
	return scene.get_node(name + "/HurtboxComponent")

func park() -> void:
	var i := 0
	for n in NAMES:
		if scene.has_node(n):
			tgt(n).global_position = Vector3(200 + i * 10, 0, 200)
		i += 1

func clear_signals() -> void:
	hits.clear()
	dealt.clear()
	started = 0
	ended = 0

func expected(base: float, crit: bool, target_stats: Node) -> float:
	var mp: float = hero.Stats.GetStat(20)
	var armor: float = target_stats.GetStat(14)
	var v := base * (1.0 + mp) * 100.0 / (100.0 + armor)
	return v * 2.0 if crit else v

# Пересечение луча камеры через точку с полом Y = 0 (камера перспективная): независимый расчёт для сверки.
func floor_under(p: Vector3) -> Vector3:
	var cam: Camera3D = root.get_viewport().get_camera_3d()
	var o := cam.global_position
	var d := p - o
	var t := -o.y / d.y
	var hit := o + d * t
	return Vector3(hit.x, 0, hit.z)

# Точка на плоскости груди (Y = 1,2), которую камера видит там же, где точку пола.
func chest_over(floor_p: Vector3) -> Vector3:
	var cam: Camera3D = root.get_viewport().get_camera_3d()
	var o := cam.global_position
	return o + (floor_p - o) * ((o.y - 1.2) / o.y)

func projectiles() -> Array:
	var out := []
	for c in scene.get_children():
		var s = c.get_script()
		if s != null and s.resource_path.ends_with("HomingProjectile.cs") and not c.is_queued_for_deletion():
			out.append(c)
	return out

func strikes() -> Array:
	var out := []
	for c in scene.get_children():
		var s = c.get_script()
		if s != null and s.resource_path.ends_with("AreaStrike.cs") and not c.is_queued_for_deletion():
			out.append(c)
	return out

# Правка под слоты: WeaponAim из GDScript не виден, атака оружием — TryAttackAt(точка прицела, точка пола под ней).
func att(point: Vector3) -> bool:
	return weapon.TryAttackAt(point, Vector3(point.x, 0, point.z))

# Правка под слоты: посох в руках героя меняется сменой слота, а не Setup того же узла.
func use_weapon() -> void:
	weapon = hero.Weapon

# Атака и ожидание выпуска: возвращает новый снаряд (или null).
func fire_homing(point: Vector3) -> Node:
	var before := projectiles()
	var ok: bool = att(point)
	if not ok:
		return null
	for i in 40:
		await frames(1)
		var now := projectiles()
		for p in now:
			if not before.has(p):
				return p
	return null

func wait_cooldown() -> void:
	for i in 300:
		if weapon.CooldownLeft <= 0.0 and not weapon.IsBusy:
			return
		await frames(1)

func run() -> void:
	staff = load("res://data/weapons/staff.tres")
	meteor = load("res://data/weapons/meteor_staff.tres")
	scene = load("res://features/dev_tools/magic_weapon_test.tscn").instantiate()
	root.add_child(scene)
	await frames(5)
	hero = scene.get_node("Hero")
	weapon = hero.Weapon
	scene.MoverEnabled = false

	# Оба посоха в слотах героя: сигналы с обоих, в руках всегда один.
	for w in [hero.GetWeapon(0), hero.GetWeapon(1)]:
		w.connect("HitLanded", func(t, d, c): hits.append([t, d, c]))
		w.connect("AttackStarted", func(): started += 1)
		w.connect("AttackEnded", func(): ended += 1)
	hero.connect("DamageDealt", func(t, d, c): dealt.append([t, d, c]))

	check(weapon.name == "Weapon1" and weapon.get_script().resource_path.ends_with("MagicWeapon.cs") and hero.GetWeapon(1).Def == meteor, "герой держит посох слота 1, в слоте 2 meteor_staff (сцена кладёт их через SetWeaponInSlot)")
	check(weapon.Def == staff and weapon.Form == 0, "в начале посох staff, форма Homing")
	check(near(hero.Stats.GetStat(20), 0.2, 0.0001), "Интеллект 10 даёт MagicPower 0.2")
	check(near(weapon.Damage, 18.0) and near(weapon.Range, 18.0), "урон и дальность staff из .tres")

	# --- 1. Урон наводящегося снаряда по формуле ---
	park()
	tgt("TargetA").global_position = Vector3(0, 0, -6)
	await frames(3)
	clear_signals()
	weapon.SetCritSeed(1)
	var hp0 := hp("TargetA")
	var p := await fire_homing(Vector3(0, 1.2, -6))
	check(p != null, "наводящийся снаряд выпущен после каста")
	check(started == 1 and ended == 1, "AttackStarted и AttackEnded по одному на атаку")
	await frames(60)
	check(hits.size() == 1, "один HitLanded на попадание снаряда (%d)" % hits.size())
	check(dealt.size() == 1, "один Hero.DamageDealt на попадание снаряда (%d)" % dealt.size())
	if hits.size() == 1:
		var exp := expected(18.0, hits[0][2], scene.get_node("TargetA/StatsComponent"))
		check(near(hits[0][1], exp), "урон снаряда %.4f = формуле с Интеллектом %.4f (крит %s)" % [hits[0][1], exp, hits[0][2]])
		check(near(hp0 - hp("TargetA"), hits[0][1]), "здоровье мишени снизилось ровно на урон")
		check(hits[0][0] == hurtbox("TargetA"), "попадание по зоне мишени A")
		check(dealt[0][1] == hits[0][1] and dealt[0][0] == hits[0][0], "DamageDealt с теми же аргументами")

	# --- 2. Доворот к движущейся цели ---
	await wait_cooldown()
	park()
	var m := tgt("TargetM")
	m.global_position = Vector3(3, 0, -7)
	await frames(3)
	clear_signals()
	var mhp := hp("TargetM")
	var p2 := await fire_homing(Vector3(0, 1.2, -7))
	var max_x := 0.0
	var got_target := false
	for i in 120:
		m.global_position += Vector3(3.0 / 60.0, 0, 0)
		await frames(1)
		if is_instance_valid(p2):
			max_x = maxf(max_x, p2.global_position.x)
			if p2.Target == hurtbox("TargetM"):
				got_target = true
		if hits.size() > 0:
			break
	check(got_target, "снаряд выбрал целью движущуюся мишень")
	check(max_x > 1.5, "снаряд довернул в сторону цели (x до %.2f)" % max_x)
	check(hits.size() == 1 and hits[0][0] == hurtbox("TargetM"), "снаряд догнал движущуюся мишень (смещалась на 3 м/с)")
	check(hp("TargetM") < mhp, "мишень M получила урон")

	# --- 3. Стена ---
	await wait_cooldown()
	park()
	var wall: Vector3 = scene.get_node("Wall").global_position
	tgt("TargetW").global_position = Vector3(wall.x + 2.5, 0, wall.z)
	await frames(3)
	clear_signals()
	var whp := hp("TargetW")
	var expired_at := [null]
	var p3 := await fire_homing(Vector3(wall.x + 2.5, 1.2, wall.z))
	p3.connect("Expired", func(): expired_at[0] = p3.global_position)
	await frames(90)
	check(expired_at[0] != null, "снаряд в стену погас (Expired)")
	if expired_at[0] != null:
		check(near(expired_at[0].x, wall.x - 0.2, 0.05), "погас на грани стены x = %.3f (грань %.1f)" % [expired_at[0].x, wall.x - 0.2])
	check(hp("TargetW") == whp and hits.size() == 0, "мишень за стеной цела")

	# --- 4. Без целей: прямо и по дальности ---
	await wait_cooldown()
	park()
	await frames(3)
	clear_signals()
	var exp4 := [null]
	var p4 := await fire_homing(Vector3(-10, 1.2, 10))
	var start4: Vector3 = p4.global_position
	var dir4: Vector3 = p4.Direction
	var max_dev := 0.0
	p4.connect("Expired", func(): exp4[0] = [p4.global_position, p4.Traveled])
	for i in 150:
		await frames(1)
		if is_instance_valid(p4) and not p4.is_queued_for_deletion():
			max_dev = maxf(max_dev, (p4.Direction - dir4).length())
		if exp4[0] != null:
			break
	check(exp4[0] != null, "без целей снаряд гаснет сам")
	if exp4[0] != null:
		var flown: float = (exp4[0][0] - start4).length()
		# Снаряд выходит с первого кадра после каста: путь до первого шага уже учтён в Traveled.
		check(near(exp4[0][1], 18.0, 0.01), "погас на дальности Range: путь %.3f" % exp4[0][1])
		check(max_dev < 0.001, "без целей направление не менялось (отклонение %.5f)" % max_dev)
		check(flown <= 18.01, "по прямой от точки наблюдения %.3f м ≤ 18" % flown)
	check(hits.size() == 0, "без целей попаданий нет")

	# --- 5. Цель умерла в полёте (скелет) ---
	await wait_cooldown()
	park()
	await frames(3)
	clear_signals()
	var s1 := scene.get_node("Skeleton1")
	var s2 := scene.get_node("Skeleton2")
	var s1hb := s1.get_node("HurtboxComponent")
	var s2hp: float = s2.get_node("HealthComponent").Current
	var p5 := await fire_homing(s1.global_position + Vector3(0, 1.2, 0))
	await frames(8)
	check(is_instance_valid(p5) and p5.Target == s1hb, "снаряд навёлся на скелет 1")
	s1.get_node("HealthComponent").TakeDamage(1000.0)
	await frames(3)
	check(is_instance_valid(p5) and p5.Target != s1hb, "после смерти скелета 1 снаряд его бросил")
	for i in 120:
		await frames(1)
		if not is_instance_valid(p5):
			break
	check(not is_instance_valid(p5), "снаряд долетел до конца без ошибок")
	var s2hp_after: float = s2.get_node("HealthComponent").Current if is_instance_valid(s2) else -1.0
	print("     скелет 2: %.2f -> %.2f, попаданий %d" % [s2hp, s2hp_after, hits.size()])
	check(hits.size() <= 1, "не больше одного попадания")

	# --- 6. Удар по площади ---
	scene.SelectStaff(1)
	use_weapon()
	check(weapon.Def == meteor and weapon.Form == 1 and hero.ActiveSlot == 1, "смена на слот 2: в руках meteor_staff, форма Area")
	check(near(weapon.Damage, 30.0) and near(weapon.Range, 12.0), "урон и дальность meteor_staff из .tres")
	await wait_cooldown()
	park()
	tgt("TargetA").global_position = Vector3(-1.5, 0, -8)
	tgt("TargetB").global_position = Vector3(1.5, 0, -8)
	tgt("TargetC").global_position = Vector3(0, 0, -10)
	tgt("TargetD").global_position = Vector3(0, 0, -11.5)
	await frames(3)
	clear_signals()
	var h0 := {}
	for n in ["TargetA", "TargetB", "TargetC", "TargetD"]:
		h0[n] = hp(n)
	var cam: Camera3D = root.get_viewport().get_camera_3d()
	check(cam != null and absf(cam.global_basis.z.y) > 0.1, "активная камера с наклоном есть")
	check(scene.get_node("FollowCamera").scene_file_path == "res://features/player/follow_camera.tscn", "камера — follow_camera.tscn главной сцены")
	print("     камера: позиция %s, наклон %.1f°" % [str(cam.global_position), rad_to_deg(asin(-cam.global_basis.z.y))])
	var aim6 := chest_over(Vector3(0, 0, -8))
	# Правка под слоты: точку пола под курсором считает герой (AimAtScreenPoint), ProjectToFloor у посоха больше нет.
	hero.AimAtScreenPoint(cam.unproject_position(Vector3(0, 0, -8)))
	check(hero.TryAttack(), "удар по площади начат")
	var f0 := frame
	var strike: Node = null
	var placed_frame := -1
	var first_damage_frame := -1
	var warning_seen := false
	var struck_frame := [-1]
	var strike_pos := [null]
	for i in 120:
		await frames(1)
		if strike == null:
			var s := strikes()
			if s.size() > 0:
				strike = s[0]
				placed_frame = frame
				strike_pos[0] = strike.global_position
				strike.connect("Struck", func(): struck_frame[0] = frame)
		if strike != null and is_instance_valid(strike) and not strike.HasStruck and strike.IsWarningVisible:
			warning_seen = true
		if first_damage_frame < 0 and hp("TargetA") < h0["TargetA"]:
			first_damage_frame = frame
		if hits.size() >= 3 and strike != null and not is_instance_valid(strike):
			break
	check(placed_frame - f0 == 12, "удар поставлен через каст 0,2 с (%d кадров)" % (placed_frame - f0))
	check(warning_seen, "предупреждение видно до удара")
	check(strike_pos[0] != null and (strike_pos[0] - Vector3(0, 0, -8)).length() < 0.01, "удар под курсором: луч камеры через курсор до пола даёт (0; 0; −8), стоит в %s" % str(strike_pos[0]))
	var naive := Vector3(aim6.x, 0, aim6.z)
	print("     точка прицела опущена по вертикали дала бы %s — смещение %.2f м" % [str(naive), (naive - Vector3(0, 0, -8)).length()])
	if strike != null:
		pass
	check(first_damage_frame - placed_frame >= 36, "урон не раньше задержки 0,6 с: через %d кадров после установки" % (first_damage_frame - placed_frame))
	check(first_damage_frame - placed_frame <= 39, "урон сразу после задержки (≤ 39 кадров)")
	check(hits.size() == 3, "площадь по трём целям — три HitLanded (%d)" % hits.size())
	check(dealt.size() == 3, "три Hero.DamageDealt (%d)" % dealt.size())
	for n in ["TargetA", "TargetB", "TargetC"]:
		var lost: float = h0[n] - hp(n)
		var rec = null
		for h in hits:
			if h[0] == hurtbox(n):
				rec = h
		check(rec != null, "%s задета ударом" % n)
		if rec != null:
			var ex := expected(30.0, rec[2], scene.get_node(n + "/StatsComponent"))
			check(near(lost, ex), "%s: урон %.4f = формуле %.4f (крит %s)" % [n, lost, ex, rec[2]])
	check(hp("TargetD") == h0["TargetD"], "TargetD за радиусом (3,5 м от центра) не задета")
	check(strike == null or not is_instance_valid(strike), "удар удалён после вспышки")

	# Точка удара — на полу и не дальше Range.
	await wait_cooldown()
	park()
	await frames(2)
	# Правка под слоты: проверки ProjectToFloor удалены вместе с методом (точку пола отдаёт владелец в WeaponAim).
	att(Vector3(3, 1.2, -40))
	var st: Node = null
	for i in 20:
		await frames(1)
		var s := strikes()
		if s.size() > 0:
			st = s[0]
			break
	check(st != null, "удар по дальней точке поставлен")
	if st != null:
		var wp: Vector3 = weapon.global_position
		var off: Vector3 = st.global_position - wp
		off.y = 0
		check(near(off.length(), 12.0, 0.01), "точка обрезана до Range 12: %.3f м" % off.length())
		check(near(st.global_position.y, 0.0, 0.0001), "удар на полу (Y = 0)")
		var fp := Vector3(3, 0, -40) - wp
		fp.y = 0
		var dir := fp.normalized()
		check((off.normalized() - dir).length() < 0.01, "обрезанная точка в сторону прицела")
		check(near(st.Radius, 2.5) and near(st.Delay, 0.6), "радиус и задержка из .tres")
	await frames(80)

	# --- 7. Темп атак ---
	scene.SelectStaff(0)
	use_weapon()
	await wait_cooldown()
	park()
	await frames(2)
	var att_frames := []
	for i in 260:
		if att(Vector3(-10, 1.2, 10)):
			att_frames.append(frame)
		await frames(1)
	var gaps := []
	for i in range(1, att_frames.size()):
		gaps.append(att_frames[i] - att_frames[i - 1])
	print("     интервалы staff ×1: ", gaps)
	check(gaps.size() >= 3 and gaps.all(func(g): return g == 50), "staff: атака раз в 50 кадров (1/1,2 с)")
	hero.Stats.SetPrimaryBase(2, 100.0)
	await frames(1)
	check(near(weapon.AttackSpeed, 2.0), "Ловкость 100 даёт множитель владельца 2 (%.3f)" % weapon.AttackSpeed)
	await wait_cooldown()
	att_frames.clear()
	for i in 130:
		if att(Vector3(-10, 1.2, 10)):
			att_frames.append(frame)
		await frames(1)
	gaps.clear()
	for i in range(1, att_frames.size()):
		gaps.append(att_frames[i] - att_frames[i - 1])
	print("     интервалы staff ×2: ", gaps)
	check(gaps.size() >= 3 and gaps.all(func(g): return g == 25), "staff ×2: атака раз в 25 кадров")
	hero.Stats.SetPrimaryBase(2, 0.0)
	await frames(1)
	scene.SelectStaff(1)
	use_weapon()
	await wait_cooldown()
	att_frames.clear()
	for i in 320:
		if att(Vector3(-5, 1.2, 5)):
			att_frames.append(frame)
		await frames(1)
	gaps.clear()
	for i in range(1, att_frames.size()):
		gaps.append(att_frames[i] - att_frames[i - 1])
	print("     интервалы meteor ×1: ", gaps)
	check(gaps.size() >= 2 and gaps.all(func(g): return g == 100), "meteor_staff: атака раз в 100 кадров (1/0,6 с)")
	await frames(80)

	# --- 8. Cancel и Enabled ---
	scene.SelectStaff(0)
	use_weapon()
	await wait_cooldown()
	clear_signals()
	var n_before := projectiles().size()
	check(att(Vector3(-10, 1.2, 10)) and weapon.IsBusy, "каст идёт (IsBusy)")
	await frames(3)
	weapon.Cancel()
	check(not weapon.IsBusy and ended == 1, "Cancel прервал каст и прислал AttackEnded")
	await frames(20)
	check(projectiles().size() == n_before, "после Cancel снаряд не выпущен")
	check(not att(Vector3(-10, 1.2, 10)), "Cancel не сбрасывает задержку")
	await wait_cooldown()
	weapon.Enabled = false
	check(not att(Vector3(-10, 1.2, 10)), "выключенное оружие не атакует")
	weapon.Enabled = true
	clear_signals()
	check(att(Vector3(-10, 1.2, 10)), "включённое снова атакует")
	await frames(2)
	weapon.Enabled = false
	check(not weapon.IsBusy and ended == 1, "Enabled = false прерывает каст")
	await frames(20)
	check(projectiles().size() == n_before, "после выключения снаряд не выпущен")
	weapon.Enabled = true

	# --- 9. Зерно крита ---
	scene.SelectStaff(1)
	use_weapon()
	hero.Stats.SetPrimaryBase(2, 400.0)
	await frames(1)
	var seqs := []
	for run_i in 2:
		await wait_cooldown()
		park()
		var k := 0
		for n in NAMES:
			var ang := TAU * k / NAMES.size()
			tgt(n).global_position = Vector3(cos(ang) * 1.5, 0, -6 + sin(ang) * 1.5)
			k += 1
		scene.RestoreTargets()
		await frames(3)
		clear_signals()
		weapon.SetCritSeed(12345)
		var count := 0
		while count < 10:
			if weapon.TryAttackAt(Vector3(0, 1.2, -6), Vector3(0, 0, -6)):
				count += 1
			await frames(1)
		await frames(120)
		var seq := []
		for h in hits:
			seq.append(h[2])
		seqs.append(seq)
	print("     криты: ", seqs[0].count(true), " из ", seqs[0].size())
	check(seqs[0].size() == 60 and seqs[1].size() == 60, "по 60 попаданий за прогон (%d, %d)" % [seqs[0].size(), seqs[1].size()])
	check(seqs[0] == seqs[1], "одинаковое зерно — одинаковая последовательность критов")
	check(seqs[0].count(true) > 0, "в последовательности есть криты")
	hero.Stats.SetPrimaryBase(2, 0.0)
	await frames(1)

	# --- 10. Оружие удалено до попадания снаряда и до срабатывания площади ---
	park()
	tgt("TargetB").global_position = Vector3(0, 0, -6)
	scene.RestoreTargets()
	await frames(3)
	var w2: Node = load("res://features/weapons/magic/magic_weapon.tscn").instantiate()
	w2.Setup(staff)
	scene.add_child(w2)
	w2.SetWielder(hero.Stats)
	w2.ProjectileParent = scene
	var bhp := hp("TargetB")
	var w2hits := [0]
	w2.connect("HitLanded", func(t, d, c): w2hits[0] += 1)
	w2.TryAttackAt(Vector3(0, 1.2, -6), Vector3(0, 0, -6))
	await frames(13)
	check(projectiles().size() >= 1, "снаряд второго оружия выпущен")
	w2.queue_free()
	await frames(60)
	check(hp("TargetB") < bhp, "снаряд удалённого оружия попал (%.2f -> %.2f)" % [bhp, hp("TargetB")])
	var w3: Node = load("res://features/weapons/magic/magic_weapon.tscn").instantiate()
	w3.Setup(meteor)
	scene.add_child(w3)
	w3.SetWielder(hero.Stats)
	w3.ProjectileParent = scene
	bhp = hp("TargetB")
	w3.TryAttackAt(Vector3(0, 1.2, -6), Vector3(0, 0, -6))
	await frames(14)
	check(strikes().size() == 1, "удар третьего оружия поставлен")
	w3.queue_free()
	await frames(80)
	check(hp("TargetB") < bhp, "удар удалённого оружия сработал (%.2f -> %.2f)" % [bhp, hp("TargetB")])
	check(strikes().size() == 0, "удар удалён")

	# --- 11. Цель удалена в полёте ---
	scene.SelectStaff(0)
	use_weapon()
	await wait_cooldown()
	park()
	tgt("TargetA").global_position = Vector3(2.5, 0, -6)
	await frames(3)
	clear_signals()
	var p6 := await fire_homing(Vector3(0, 1.2, -6))
	await frames(6)
	check(is_instance_valid(p6) and p6.Target == hurtbox("TargetA"), "снаряд навёлся на мишень A")
	tgt("TargetA").queue_free()
	await frames(3)
	check(is_instance_valid(p6) and p6.Target == null, "мишень удалена — цели нет, снаряд летит")
	for i in 120:
		await frames(1)
		if not is_instance_valid(p6):
			break
	check(not is_instance_valid(p6) and hits.size() == 0, "снаряд погас по дальности без попаданий")

	print("ИТОГ: проверок %d, провалов %d" % [passes + fails, fails])
	quit(1 if fails > 0 else 0)
