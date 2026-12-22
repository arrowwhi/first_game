extends SceneTree
# Шаг 12 после слияния PR #64: цифры и вспышки на ударах применяемых способностей.
# Фаза A: вихрь клинков, ледяная волна, заморозка (замедление цифр не даёт).
# Фаза B: лечение (HealEffect) и лечение за убийство — зелёные; огненный шар с горящей землёй — тики, предел.
# Фаза C (шаг 8, пачка 2): цифры на ударах способностей оружия — пробивание, рикошет, взрыв посоха,
# цепная молния, возврат шипами (над атакующим); отбрасывание лишних цифр не даёт; пределы 40 надписей и 24 вспышки.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s ability_hit_feedback.gd [-- --only=C]
const Mouse := preload("res://checks/common/mouse.gd")
const SCENE := "res://app/main.tscn"
const ENEMY_COLORS := [Color(1, 0.95, 0.85), Color(1, 0.72, 0.1)]
const HEAL_COLOR := Color(0.35, 1, 0.4)
var failures := 0
var checks := 0
var rc
var fb
var sc
var hero
var keep_hero := false
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		failures += 1
		print("FAIL ", m)
func frames(n: int) -> void:
	for i in n: await physics_frame
func _physics_process(_delta: float) -> bool:
	if keep_hero and hero != null and is_instance_valid(hero) and not hero.IsDead:
		if hero.Health.MaxHealth < 1e8: hero.Health.SetMaxHealth(1e9)
		hero.Health.Restore()
	return false
func _initialize() -> void:
	run.call_deferred()
func col_eq(a: Color, b: Color) -> bool:
	return absf(a.r - b.r) < 0.01 and absf(a.g - b.g) < 0.01 and absf(a.b - b.b) < 0.01
func labels_of(colors: Array) -> Array:
	var r := []
	for c in fb.get_children():
		if c is Label3D and not c.is_queued_for_deletion():
			for col in colors:
				if col_eq(c.modulate, col): r.append(c)
	return r
func fx_count() -> int:
	var n := 0
	for c in fb.get_children():
		if c is CPUParticles3D and not c.is_queued_for_deletion(): n += 1
	return n
func clear() -> void:
	fb.DamageNumbersEnabled = false
	fb.HitEffectsEnabled = false
	fb.DamageNumbersEnabled = true
	fb.HitEffectsEnabled = true
	await frames(2)
func alive() -> Array:
	var r := []
	for e in sc.get_node("Enemies").get_children():
		if not e.IsDead: r.append(e)
	return r
func choose(wanted: Array) -> void:
	while rc.IsChoosingAbility:
		var id = rc.CurrentChoice[0].Id
		for a in rc.CurrentChoice:
			if a.Id != "extra_life": id = a.Id
		for a in rc.CurrentChoice:
			if a.Id in wanted: id = a.Id
		rc.ChooseAbility(id)
		await frames(1)
func near(r: float) -> Array:
	var res := []
	for e in alive():
		var d: Vector3 = e.global_position - hero.global_position
		d.y = 0
		if d.length() < r: res.append(e)
	return res
func face(e) -> void:
	var d: Vector3 = e.global_position - hero.global_position
	hero.rotation = Vector3(0, atan2(-d.x, -d.z), 0)
func start(wanted: Array, to_wave: int) -> void:
	change_scene_to_file(SCENE)
	await frames(5)
	sc = current_scene
	rc = sc.get_node("Run")
	hero = sc.get_node("Hero")
	fb = sc.get_node("HudRoot").HitFeedback
	# Подбор выключен: зелье, подобранное в случайный кадр, даёт свою зелёную цифру и путает подсчёт надписей лечения.
	sc.get_node("Pickups").process_mode = Node.PROCESS_MODE_DISABLED
	hero.set("_aimDeadZone", 100000.0)
	keep_hero = true
	await choose(wanted)
	rc.StartNextWave()
	while rc.CurrentWave < to_wave:
		while rc.State == 1:
			for e in alive(): e.Health.TakeDamage(1e9)
			await frames(1)
		await frames(2)
		await choose(wanted)
		rc.StartNextWave()
		await frames(1)
	var w := 0
	while alive().size() < mini(rc.EnemiesTotal, 6) and w < 900:
		await frames(1)
		w += 1
	for e in alive():
		var p: Vector3 = hero.global_position + Vector3(randf_range(-1.6, 1.6), 0, randf_range(-1.6, 1.6))
		e.global_position = p
	await frames(2)
	for id in wanted:
		if rc.Abilities.TimesTaken(id) == 0:
			ok(rc.Abilities.Take(id), "взята способность " + id)
func slot_of(id: String) -> int:
	for s in 2:
		var d = rc.Abilities.GetSlotDef(s)
		if d != null and d.Id == id: return s
	return -1
func use(id: String) -> bool:
	hero.Mana.RestoreFraction(1.0)
	return rc.Abilities.TryUseSlot(slot_of(id))

var max_n := 0
var max_fx := 0
func track_limits() -> void:
	max_n = maxi(max_n, fb.LiveNumberCount)
	max_fx = maxi(max_fx, fb.LiveEffectCount)
func wait_track(n: int) -> void:
	for i in n:
		await frames(1)
		track_limits()
# Надписи урона над этим врагом (по горизонтали в пределах 1,2 м).
func labels_near(e, r := 1.2) -> int:
	var n := 0
	for l in labels_of(ENEMY_COLORS):
		var d: Vector3 = l.global_position - e.global_position
		d.y = 0
		if d.length() < r: n += 1
	return n
# Враг-мишень: стоит, здоровье с запасом.
func pin(e, pos: Vector3) -> void:
	e.global_position = pos
	e.set_physics_process(false)
	e.Health.SetMaxHealth(100000.0)
	e.Health.Restore()
func park_all() -> void:
	var i := 0
	for e in alive():
		pin(e, Vector3(-14 + 2.5 * i, 0, 14))
		i += 1
func shoot(point: Vector3) -> bool:
	for i in 120:
		hero.AimAtWorldPoint(point)
		if hero.TryAttack(): return true
		await frames(1)
		track_limits()
	return false

func phase_c() -> void:
	print("== Фаза C: способности оружия")
	await start([], 3)
	hero.global_position = Vector3.ZERO
	hero.rotation = Vector3.ZERO
	var es := alive()
	ok(es.size() >= 6, "врагов для мишеней: %d" % es.size())
	if es.size() < 6: return
	park_all()
	ok((rc.Abilities.TimesTaken("pierce") > 0 or rc.Abilities.Take("pierce")) and (rc.Abilities.TimesTaken("ricochet") > 0 or rc.Abilities.Take("ricochet")), "взяты пробивание и рикошет")
	# Шаг 13: воин начинает без лука (меч и щит) — лук ставится во второй слот героя напрямую.
	if hero.GetWeapon(1) == null or hero.GetWeapon(1).Def.Id != "bow": hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
	if hero.Weapon.Def.Id != "bow": hero.SwapWeapon()
	await frames(2)
	# Три в ряд, четвёртый сбоку от третьего: стрела пробивает двоих, бьёт третьего, отскакивает в четвёртого.
	var row := [es[0], es[1], es[2], es[3]]
	pin(row[0], Vector3(0.27, 0, -5))
	pin(row[1], Vector3(0.27, 0, -7))
	pin(row[2], Vector3(0.27, 0, -9))
	pin(row[3], Vector3(3.3, 0, -10))
	await frames(2)
	await clear()
	ok(await shoot(Vector3(0.27, 1, -20)), "выстрел из лука")
	var seen := [0, 0, 0, 0]
	for f in 60:
		await frames(1)
		track_limits()
		for k in 4: seen[k] = maxi(seen[k], labels_near(row[k]))
	ok(seen[0] >= 1 and seen[1] >= 1 and seen[2] >= 1, "пробивание: цифры над тремя в ряд %s" % [seen])
	ok(seen[3] >= 1, "рикошет: цифра над четвёртым %s" % [seen])
	park_all()
	await frames(60)

	print("   взрыв посоха и цепная молния")
	hero.SetWeaponInSlot(1, load("res://data/weapons/staff.tres"))
	await frames(1)
	if hero.ActiveSlot != 1: hero.SwapWeapon()
	await frames(2)
	ok(hero.Weapon.Def.Id == "staff", "посох в руках")
	ok(rc.Abilities.TimesTaken("magic_area") > 0 or rc.Abilities.Take("magic_area"), "взята увеличенная площадь")
	var tgt = es[0]
	var nb = es[1]
	pin(tgt, Vector3(0, 0, -6))
	pin(nb, Vector3(1.3, 0, -6))
	await frames(2)
	await clear()
	ok(await shoot(Vector3(0, 1, -6)), "снаряд посоха")
	var burst_seen := 0
	for f in 120:
		await frames(1)
		track_limits()
		burst_seen = maxi(burst_seen, labels_near(nb, 0.6))
	ok(burst_seen >= 1, "взрыв: цифра над соседом, которого снаряд не бил (%d)" % burst_seen)
	park_all()
	await frames(30)
	ok(rc.Abilities.TimesTaken("chain_lightning") > 0 or rc.Abilities.Take("chain_lightning"), "взята цепная молния")
	var c0 = es[0]
	var c1 = es[2]
	var c2 = es[3]
	pin(c0, Vector3(0, 0, -6))
	pin(c1, Vector3(3.5, 0, -7.5))
	pin(c2, Vector3(7, 0, -9))
	await frames(2)
	await clear()
	ok(await shoot(Vector3(0, 1, -6)), "снаряд посоха для цепи")
	var cs := [0, 0, 0]
	for f in 120:
		await frames(1)
		track_limits()
		cs[0] = maxi(cs[0], labels_near(c0))
		cs[1] = maxi(cs[1], labels_near(c1))
		cs[2] = maxi(cs[2], labels_near(c2))
	ok(cs[0] >= 1 and cs[1] >= 1 and cs[2] >= 1, "цепная молния: цифры над всеми тремя %s" % [cs])
	park_all()
	await frames(60)

	print("   отбрасывание и шипы")
	hero.SwapWeapon()
	await frames(2)
	ok(hero.Weapon.Def.Id == "sword", "меч в руках")
	ok(rc.Abilities.TimesTaken("knockback") > 0 or rc.Abilities.Take("knockback"), "взято отбрасывание")
	var kb = es[4]
	pin(kb, Vector3(0, 0, -1.6))
	await frames(2)
	await clear()
	var hits := [0]
	var cb := func(_d, _a, _c, _s): hits[0] += 1
	kb.get_node("HurtboxComponent").connect("HitResolved", cb)
	ok(await shoot(kb.global_position + Vector3(0, 1, 0)), "удар мечом")
	var kmax := 0
	for f in 40:
		await frames(1)
		track_limits()
		kmax = maxi(kmax, labels_near(kb))
	kb.get_node("HurtboxComponent").disconnect("HitResolved", cb)
	ok(hits[0] == 1 and kmax == 1, "отбрасывание: один удар — одна цифра (ударов %d, надписей до %d)" % [hits[0], kmax])
	park_all()
	await frames(30)
	ok(rc.Abilities.TimesTaken("shield_thorns") > 0 or rc.Abilities.Take("shield_thorns"), "взяты шипы")
	var at = es[5]
	at.global_position = Vector3(0, 0, -2.4)
	at.set_physics_process(true)
	at.Health.SetMaxHealth(100000.0)
	at.Health.Restore()
	hero.rotation = Vector3.ZERO
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_RIGHT
	ev.button_mask = MOUSE_BUTTON_MASK_RIGHT
	ev.pressed = true
	ev.position = Mouse.to_window(root, Vector2(900, 560))
	ev.global_position = ev.position
	Input.parse_input_event(ev)
	await frames(5)
	ok(hero.Shield.IsRaised, "щит поднят")
	await clear()
	var hp0: float = at.Health.Current
	var thorn_label := 0
	for f in 600:
		await frames(1)
		track_limits()
		if at.Health.Current < hp0:
			for k in 3:
				await frames(1)
				thorn_label = maxi(thorn_label, labels_near(at))
			break
	ok(at.Health.Current < hp0 and thorn_label >= 1, "шипы: атакующий ранен (%.1f), цифра над ним (%d)" % [hp0 - at.Health.Current, thorn_label])
	var up := InputEventMouseButton.new()
	up.button_index = MOUSE_BUTTON_RIGHT
	up.pressed = false
	up.position = Mouse.to_window(root, Vector2(900, 560))
	up.global_position = up.position
	Input.parse_input_event(up)
	await frames(2)
	ok(max_n <= 40 and max_fx <= 24, "пределы: надписей до %d (≤ 40), вспышек до %d (≤ 24)" % [max_n, max_fx])

func run() -> void:
	root.size = Vector2i(1152, 648)
	for a in OS.get_cmdline_user_args():
		if a == "--only=C":
			await phase_c()
			print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
			quit(1 if failures > 0 else 0)
			return
	print("== Фаза A: вихрь, ледяная волна, заморозка")
	await start(["whirlwind", "ice_wave"], 4)
	var crowd := near(2.9)
	ok(crowd.size() >= 2, "рядом с героем врагов: %d" % crowd.size())
	await clear()
	ok(use("whirlwind"), "вихрь применён")
	await frames(8)
	var wl := labels_of(ENEMY_COLORS)
	ok(wl.size() >= crowd.size(), "вихрь: надписей урона на врагах %d (врагов рядом %d)" % [wl.size(), crowd.size()])
	ok(fx_count() >= 1, "вихрь: вспышки есть (%d)" % fx_count())
	await frames(90)
	ok(rc.Abilities.TimesTaken("ice_wave_freeze") > 0 or rc.Abilities.Take("ice_wave_freeze"), "взята заморозка")
	var target = near(3.0)[0] if near(3.0).size() > 0 else alive()[0]
	face(target)
	await clear()
	# Задетых волной запоминаем по сигналу удара, замедление смотрим каждый кадр сразу после удара:
	# задетый враг может погибнуть от самой волны, и у мёртвого замедления уже нет.
	var hit_by_wave := {}
	for e in alive():
		e.get_node("HurtboxComponent").connect("HitResolved", func(_d, _a, _c, _s): hit_by_wave[e.get_instance_id()] = e)
	var slowed_ids := {}
	ok(use("ice_wave"), "ледяная волна применена")
	for f in 8:
		await frames(1)
		for e in sc.get_node("Enemies").get_children():
			if not is_instance_valid(e): continue
			for c in e.get_node("StatsComponent").get_children():
				if c.get_class() == "Node" and String(c.name).begins_with("SlowStatus") and not c.is_queued_for_deletion():
					slowed_ids[e.get_instance_id()] = true
	var il := labels_of(ENEMY_COLORS)
	ok(il.size() >= 1, "ледяная волна: надписей урона %d" % il.size())
	var hit_alive := 0
	var hit_dead := 0
	for id in hit_by_wave:
		var e = hit_by_wave[id]
		if is_instance_valid(e) and not e.IsDead: hit_alive += 1
		else: hit_dead += 1
	ok(hit_by_wave.size() >= 1, "волна задела врагов: %d (выжили %d, погибли %d)" % [hit_by_wave.size(), hit_alive, hit_dead])
	ok(slowed_ids.size() >= 1 or hit_alive == 0, "волна замедлила/заморозила врагов: %d (задетых живых %d)" % [slowed_ids.size(), hit_alive])
	ok(slowed_ids.size() >= hit_alive, "замедлены все выжившие задетые: %d из %d" % [slowed_ids.size(), hit_alive])
	await frames(60)
	await clear()
	await frames(60)
	ok(labels_of(ENEMY_COLORS).size() == 0, "замедление и заморозка цифр не дают (за 1 с: %d)" % labels_of(ENEMY_COLORS).size())

	print("== Фаза B: лечение, лечение за убийство, огненный шар и горящая земля")
	await start(["heal", "fireball"], 5)
	keep_hero = false
	hero.Health.SetMaxHealth(1000.0)
	hero.Health.Restore()
	hero.Health.InvulnerableFor(1000.0)
	hero.Health.set("_invulnerableLeft", 0.0)
	await frames(1)
	hero.Health.TakeDamage(200.0)
	# Чтобы удар врага между замерами не смешался с лечением: неуязвимость урон гасит, лечение пропускает.
	hero.Health.InvulnerableFor(1000.0)
	await clear()
	var hp0: float = hero.Health.Current
	ok(use("heal"), "лечение применено")
	await frames(2)
	var want := "+%d" % roundi(hero.Health.Current - hp0)
	var hl := labels_of([HEAL_COLOR])
	ok(hl.size() == 1 and hl[0].text == want, "лечение — зелёная «%s»: %s" % [want, hl.map(func(x): return x.text)])
	hero.Health.set("_invulnerableLeft", 0.0)
	ok(rc.Abilities.TimesTaken("heal_on_kill") > 0 or rc.Abilities.Take("heal_on_kill"), "взято лечение за убийство")
	await clear()
	while alive().size() < 2:
		await frames(1)
	var victim = alive()[0]
	victim.get_node("HurtboxComponent").TakeHit(victim.Health.MaxHealth + 1.0, hero.global_position)
	await frames(2)
	hl = labels_of([HEAL_COLOR])
	ok(hl.size() == 1, "лечение за убийство — зелёная надпись: %s" % [hl.map(func(x): return x.text)])
	keep_hero = true
	ok(rc.Abilities.TimesTaken("fireball_burning_ground") > 0 or rc.Abilities.Take("fireball_burning_ground"), "взята горящая земля")
	var max_labels := 0
	var tick_labels := 0
	await clear()
	await frames(80)
	await clear()
	# Несколько врагов в огне: ставим всех вплотную перед героем и бьём шаром трижды подряд (мана и перезарядка
	# каждый раз сбрасываются ожиданием).
	for k in 3:
		var es := alive()
		if es.size() == 0: break
		for e in es:
			e.global_position = hero.global_position + Vector3(randf_range(-0.8, 0.8), 0, -4.0 + randf_range(-0.8, 0.8))
		face(es[0])
		hero.Mana.RestoreFraction(1.0)
		var used: bool = use("fireball")
		ok(used, "огненный шар #%d" % (k + 1))
		for f in 130:
			await frames(1)
			max_labels = maxi(max_labels, fb.LiveNumberCount)
			# Тики горящей земли: надписи, появившиеся позже взрыва шара (через 0,5 с и дальше).
			if f >= 40:
				for l in labels_of(ENEMY_COLORS):
					if l.Age < 0.02: tick_labels += 1
		await frames(120)
	ok(tick_labels >= 3, "тики горящей земли дали надписи: %d" % tick_labels)
	ok(max_labels >= 3, "горящая земля и шар дали надписи (до %d одновременно)" % max_labels)
	ok(max_labels <= 40, "надписей не больше предела 40: %d" % max_labels)
	await frames(80)
	ok(fb.LiveNumberCount == 0 and fb.LiveEffectCount == 0, "после огня надписей и вспышек нет: %d/%d" % [fb.LiveNumberCount, fb.LiveEffectCount])
	keep_hero = true
	await phase_c()
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
