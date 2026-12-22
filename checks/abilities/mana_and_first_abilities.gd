extends SceneTree

# Шаг 8: мана, огненный шар, шанс крита, раздвоение стрелы в ability_test.tscn.
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const SCENE := "res://features/dev_tools/ability_test.tscn"
var failures := 0
var checks := 0
var shots_dir := ""

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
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

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	img.save_png(path)
	print("  SHOT ", path)

var scene: Node
var hero: Node
var ab: Node
var projectiles: Node
var helper: Node

# ---------- огненный шар: поиск снаряда и запись взрыва ----------
var explosions := []      # [{pos, strike}]
var strike_hits := {}     # target name -> [damage, crit]...

func fireballs() -> Array:
	var res := []
	for c in projectiles.get_children():
		var s = c.get_script()
		if s != null and s.resource_path.ends_with("FireballProjectile.cs") and not c.is_queued_for_deletion():
			res.append(c)
	return res

func arrows() -> Array:
	var res := []
	for c in projectiles.get_children():
		var s = c.get_script()
		if s != null and s.resource_path.ends_with("/Projectile.cs") and not c.is_queued_for_deletion():
			res.append(c)
	return res

func homings() -> Array:
	var res := []
	for c in projectiles.get_children():
		var s = c.get_script()
		if s != null and s.resource_path.ends_with("HomingProjectile.cs") and not c.is_queued_for_deletion():
			res.append(c)
	return res

func on_exploded(pos: Vector3, strike: Node) -> void:
	explosions.append({"pos": pos, "strike": strike})
	strike.connect("Hit", on_strike_hit)

func on_strike_hit(target: Node, damage: float, crit: bool) -> void:
	var owner_name: String = target.get_parent().name
	if not strike_hits.has(owner_name):
		strike_hits[owner_name] = []
	strike_hits[owner_name].append([damage, crit])

var taken := {}  # имя мишени -> число HitTaken
func on_hit_taken(_dmg: float, _src: Vector3, who: String) -> void:
	taken[who] = taken.get(who, 0) + 1

func reset_counts() -> void:
	explosions.clear()
	strike_hits.clear()
	taken.clear()

func cast_at(point: Vector3, refill := true) -> bool:
	if refill:
		hero.Mana.Refill()
	# Прицел в точку мира и сразу применение: кадр между ними прицел перебил бы курсор.
	hero.AimAtWorldPoint(point)
	var before := fireballs().size()
	var res: bool = ab.TryUseSlot(0)
	var now := fireballs()
	if res and now.size() == before + 1:
		now[now.size() - 1].connect("Exploded", on_exploded)
	return res

func wait_explosion(limit: int) -> bool:
	for i in limit:
		if explosions.size() > 0:
			return true
		await physics_frame
	return explosions.size() > 0

func target(name: String) -> Node:
	return scene.get_node(name)

func health(name: String) -> float:
	return target(name).get_node("HealthComponent").Current

func expected_magic(base: float, tname: String) -> float:
	var rules = load("res://data/stats/combat_rules.tres")
	var armor: float = target(tname).get_node("StatsComponent").GetStat(14)
	var power: float = hero.Stats.GetStat(20)
	return base * (1.0 + power) * rules.ArmorConstant / (rules.ArmorConstant + max(armor, 0.0))

func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file(SCENE)
	await frames(5)
	scene = current_scene
	hero = scene.get_node("Hero")
	ab = scene.get_node("Abilities")
	projectiles = scene.get_node("Projectiles")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	for t in ["TargetA", "TargetB", "TargetC", "TargetD"]:
		target(t).get_node("HurtboxComponent").connect("HitTaken", on_hit_taken.bind(t))
	var mana = hero.Mana
	var fb = load("res://data/abilities/fireball.tres")
	var hud = scene.get_node("HudRoot")
	var mana_bar = hud.get_node("%ManaBar")
	var slots_bar = hud.get_node("%AbilitySlotsBar")

	# ---------- Мана ----------
	print("== Мана")
	var max_mana: float = hero.Stats.GetStat(12)
	var regen: float = hero.Stats.GetStat(13)
	ok(max_mana > 0.0 and regen > 0.0, "MaxMana = %s, ManaRegen = %s" % [max_mana, regen])
	ok(mana.Max == max_mana and mana.Current == max_mana, "мана полная: %s / %s" % [mana.Current, mana.Max])
	ok(mana_bar.visible and mana_bar.ValueText == "Мана %d / %d" % [int(max_mana), int(max_mana)], "полоска маны: " + mana_bar.ValueText)
	ok(slots_bar.visible and slots_bar.GetSlotName(0) == "пусто" and slots_bar.GetSlotName(1) == "пусто", "слоты Q/E пусты: %s / %s" % [slots_bar.GetSlotName(0), slots_bar.GetSlotName(1)])
	ok(not ab.TryUseSlot(0), "пустой слот Q не применяется")
	# Рост максимума при полной мане: текущий запас растёт на ту же разницу, мана остаётся полной.
	helper.AddFlat(hero.Stats, 12, 30.0)
	await frames(1)
	ok(is_equal_approx(mana.Max, max_mana + 30.0) and is_equal_approx(mana.Current, max_mana + 30.0), "модификатор +30 MaxMana при полной мане: %s / %s" % [mana.Current, mana.Max])
	ok(mana_bar.max_value == mana.Max and mana_bar.ValueText == "Мана %d / %d" % [int(max_mana + 30.0), int(max_mana + 30.0)], "полоска: " + mana_bar.ValueText)
	# Падение максимума: только зажим.
	helper.RemoveMine(hero.Stats)
	await frames(1)
	ok(is_equal_approx(mana.Max, max_mana) and is_equal_approx(mana.Current, max_mana), "модификатор снят: %s / %s, текущее зажато" % [mana.Current, mana.Max])
	# Рост максимума при неполной мане: прибавляется та же разница, не до полной.
	ok(mana.TrySpend(20.0), "потрачено 20")
	var before: float = mana.Current
	helper.AddFlat(hero.Stats, 12, 30.0)
	var after: float = mana.Current
	ok(is_equal_approx(after, before + 30.0) and after < mana.Max, "рост максимума на 30 при неполной мане: %s → %s / %s" % [before, after, mana.Max])
	await frames(60)
	ok(abs(mana.Current - (after + regen * 1.0)) < 0.05, "за 1 с восстановилось ~%s: %s" % [regen, mana.Current])
	helper.RemoveMine(hero.Stats)
	await frames(1)
	ok(is_equal_approx(mana.Max, max_mana) and is_equal_approx(mana.Current, max_mana), "модификатор снят: %s / %s, лишнее срезано" % [mana.Current, mana.Max])
	# Падение максимума при неполной мане: запас ниже нового максимума не меняется.
	ok(mana.TrySpend(30.0), "потрачено 30")
	before = mana.Current
	helper.AddFlat(hero.Stats, 12, -5.0)
	ok(is_equal_approx(mana.Max, max_mana - 5.0) and is_equal_approx(mana.Current, before), "максимум −5 при запасе %s: %s / %s" % [before, mana.Current, mana.Max])
	helper.RemoveMine(hero.Stats)
	mana.Refill()
	await frames(1)

	# ---------- Огненный шар ----------
	print("== Огненный шар")
	ok(scene.TakeAbility("fireball"), "взят огненный шар")
	ok(ab.GetSlotDef(0) == fb and ab.GetSlotDef(1) == null, "огненный шар в слоте Q")
	await frames(1)
	ok(slots_bar.GetSlotName(0) == "Огненный шар", "значок Q: " + slots_bar.GetSlotName(0))
	ok(not scene.TakeAbility("fireball"), "второй раз огненный шар не взять")

	# Прямое попадание во врага A.
	reset_counts()
	var hp_a := health("TargetA")
	var hp_b := health("TargetB")
	var hp_c := health("TargetC")
	var m0: float = mana.Current
	ok(cast_at(Vector3(0, 0, -8), false), "Q → шар во врага A")
	ok(is_equal_approx(mana.Current, m0 - fb.ManaCost), "мана потрачена: %s → %s" % [m0, mana.Current])
	ok(abs(ab.GetCooldownLeft(0) - fb.Cooldown) < 0.001 and ab.GetCooldownFraction(0) == 1.0, "перезарядка %s" % ab.GetCooldownLeft(0))
	var fbn = fireballs()
	ok(fbn.size() == 1, "снаряд шара в Projectiles")
	if fbn.size() == 1:
		ok(fbn[0].Direction.distance_to(Vector3(0, 0, -1)) < 0.01 and abs(fbn[0].MaxRange - 8.0) < 0.01, "летит к A: направление %s, дальность %s" % [fbn[0].Direction, fbn[0].MaxRange])
		ok(fbn[0].get_node("HitboxComponent").Damage == 0.0, "урон самого снаряда 0")
	await frames(2)
	if shots_dir != "":
		await frames(12)
	await shot("fireball_flight")
	var m1: float = mana.Current
	ok(not ab.TryUseSlot(0) and fireballs().size() <= 1 and mana.Current >= m1, "во время перезарядки шар не вылетает и мана не тратится")
	ok(slots_bar.ShowsCooldown(0), "значок Q показывает перезарядку")
	ok(await wait_explosion(120), "шар взорвался")
	if explosions.size() > 0:
		var p: Vector3 = explosions[0].pos
		ok(abs(p.x) < 0.05 and p.z > -8.0 and p.z < -7.0 and abs(p.y) < 0.01, "взрыв у края A, на полу: %s" % p)
		await frames(3)
		await shot("fireball_explosion")
	await frames(30)
	ok(taken.get("TargetA", 0) == 1, "A получил урон один раз (HitTaken: %d)" % taken.get("TargetA", 0))
	ok(taken.get("TargetB", 0) == 1, "B в радиусе получил урон (HitTaken: %d)" % taken.get("TargetB", 0))
	ok(taken.get("TargetC", 0) == 0 and health("TargetC") == hp_c, "C вне радиуса не задет")
	var exp_a := expected_magic(fb.Damage, "TargetA")
	var got_a := hp_a - health("TargetA")
	ok(abs(got_a - exp_a) < 0.01 or abs(got_a - exp_a * 2.0) < 0.01, "урон A %s (ожидалось %s или крит)" % [got_a, exp_a])

	# Урон растёт от Интеллекта.
	print("== Урон от Интеллекта")
	hero.Stats.SetPrimaryBase(3, 50)
	ok(hero.Stats.GetStat(20) > 0.9, "MagicPower = %s" % hero.Stats.GetStat(20))
	await frames(int(fb.Cooldown * 60) + 2)
	ok(ab.GetCooldownLeft(0) == 0.0 and ab.GetCooldownFraction(0) == 0.0, "перезарядка снялась по времени")
	reset_counts()
	hp_a = health("TargetA")
	mana.Refill()
	ok(cast_at(Vector3(0, 0, -8)), "второй шар в A")
	await wait_explosion(120)
	await frames(30)
	var exp_a2 := expected_magic(fb.Damage, "TargetA")
	var got_a2 := hp_a - health("TargetA")
	ok(exp_a2 > exp_a * 1.9 and (abs(got_a2 - exp_a2) < 0.01 or abs(got_a2 - exp_a2 * 2.0) < 0.01), "с Интеллектом 50 урон %s (ожидалось %s)" % [got_a2, exp_a2])
	hero.Stats.SetPrimaryBase(3, 0)

	# В точку прицела: пусто, рядом D.
	print("== Взрыв в точке прицела")
	await frames(int(fb.Cooldown * 60) + 2)
	reset_counts()
	var hp_d := health("TargetD")
	ok(cast_at(Vector3(8, 0, 0)), "шар в точку (8, 0)")
	var fbd = fireballs()
	ok(fbd.size() == 1 and abs(fbd[0].MaxRange - 8.0) < 0.01, "дальность = расстояние до прицела: %s" % (fbd[0].MaxRange if fbd.size() == 1 else -1.0))
	ok(await wait_explosion(120), "взорвался")
	if explosions.size() > 0:
		ok(explosions[0].pos.distance_to(Vector3(8, 0, 0)) < 0.05, "взрыв в точке прицела: %s" % explosions[0].pos)
	await frames(30)
	ok(taken.get("TargetD", 0) == 1 and health("TargetD") < hp_d, "D (1,5 м от точки) задет один раз")
	ok(taken.get("TargetA", 0) == 0 and taken.get("TargetC", 0) == 0, "далёкие мишени не задеты")

	# О стену.
	print("== Взрыв о стену")
	await frames(int(fb.Cooldown * 60) + 2)
	reset_counts()
	ok(cast_at(Vector3(-12, 0, 0)), "шар в стену (стена x = -8)")
	ok(await wait_explosion(120), "взорвался")
	if explosions.size() > 0:
		ok(abs(explosions[0].pos.x - (-7.8)) < 0.05 and abs(explosions[0].pos.z) < 0.05, "взрыв о грань стены: %s" % explosions[0].pos)

	# Дальность ограничена MaxRange.
	print("== Предел дальности")
	await frames(int(fb.Cooldown * 60) + 2)
	reset_counts()
	ok(cast_at(Vector3(0, 0, 40)), "шар в точку за пределом дальности (0, 40)")
	ok(await wait_explosion(180), "взорвался")
	if explosions.size() > 0:
		ok(explosions[0].pos.distance_to(Vector3(0, 0, fb.MaxRange)) < 0.1, "взрыв на MaxRange %s: %s" % [fb.MaxRange, explosions[0].pos])

	# Не хватает маны.
	print("== Не хватает маны")
	await frames(int(fb.Cooldown * 60) + 2)
	mana.TrySpend(mana.Current - 5.0)
	var m2: float = mana.Current
	ok(not ab.HasManaFor(0), "HasManaFor(Q) = false при %s мане" % m2)
	await frames(1)
	ok(slots_bar.ShowsNoMana(0), "значок Q: не хватает маны")
	var before_fb := fireballs().size()
	hero.AimAtWorldPoint(Vector3(0, 0, -8))
	ok(not ab.TryUseSlot(0), "шар не применяется")
	ok(fireballs().size() == before_fb and ab.GetCooldownLeft(0) == 0.0, "снаряда нет, перезарядка не пошла")
	ok(mana.Current >= m2 and mana.Current < m2 + 0.1, "мана не потрачена: %s" % mana.Current)
	mana.Refill()

	# ---------- Крит ----------
	print("== Шанс крита")
	var crit0: float = hero.Stats.GetStat(17)
	var bonus: float = load("res://data/abilities/crit_chance.tres").ValuePerTake
	for i in 3:
		ok(scene.TakeAbility("crit_chance"), "взят крит %d" % (i + 1))
		ok(abs(hero.Stats.GetStat(17) - (crit0 + bonus * (i + 1))) < 1e-5, "  CritChance = %s" % hero.Stats.GetStat(17))
		ok(ab.TimesTaken("crit_chance") == i + 1, "  взято %d" % ab.TimesTaken("crit_chance"))
	ok(not ab.CanTake("crit_chance") and not scene.TakeAbility("crit_chance"), "четвёртый крит отклонён")
	ok(abs(hero.Stats.GetStat(17) - (crit0 + bonus * 3)) < 1e-5, "CritChance не изменился: %s" % hero.Stats.GetStat(17))

	# ---------- Раздвоение стрелы ----------
	print("== Раздвоение стрелы")
	hero.set("_aimDeadZone", 100000)
	await frames(1)
	hero.rotation = Vector3.ZERO
	var shots := [0]
	hero.connect("ShotFired", func(_w, _p): shots[0] += 1)
	var dealt := []
	hero.connect("DamageDealt", func(t, d, c): dealt.append([t.get_parent().name, d]))
	# Без способности — одна стрела.
	ok(hero.Weapon.Def.Type == 2, "в руках лук")
	ok(hero.TryAttack(), "выстрел без раздвоения")
	await frames(20)
	ok(arrows().size() == 1 and shots[0] == 1, "одна стрела (%d), ShotFired %d" % [arrows().size(), shots[0]])
	await frames(60)
	ok(scene.TakeAbility("split_arrow"), "взято раздвоение")
	ok(not scene.TakeAbility("split_arrow"), "второй раз не взять")
	# Поворот: вторая стрела (+12°) уходит прямо в A.
	var spread: float = load("res://data/abilities/split_arrow.tres").SpreadDegrees
	var factor: float = load("res://data/abilities/split_arrow.tres").DamageFactor
	hero.rotation = Vector3(0, deg_to_rad(-spread), 0)
	await frames(1)
	shots[0] = 0
	dealt.clear()
	ok(hero.TryAttack(), "выстрел с раздвоением")
	await frames(14)
	var arr := arrows()
	ok(arr.size() == 2 and shots[0] == 1, "две стрелы (%d), ShotFired %d (вторая не раздваивается)" % [arr.size(), shots[0]])
	if arr.size() == 2:
		var ang := rad_to_deg(arr[0].Direction.signed_angle_to(arr[1].Direction, Vector3.UP))
		ok(abs(abs(ang) - spread) < 0.5, "угол между стрелами %s°" % ang)
		var d0: float = arr[0].get_node("HitboxComponent").Damage
		var d1: float = arr[1].get_node("HitboxComponent").Damage
		ok(is_equal_approx(min(d0, d1), max(d0, d1) * factor), "урон второй стрелы %s = %s × %s" % [min(d0, d1), max(d0, d1), factor])
	await shot("split_arrow")
	await frames(60)
	ok(arrows().size() == 0, "стрелы долетели")
	var a_hits := 0
	for d in dealt:
		if d[0] == "TargetA":
			a_hits += 1
	ok(a_hits == 1, "попадание второй стрелы в A пришло в DamageDealt героя (%s)" % [dealt])
	# С мечом — ничего.
	hero.SwapWeapon()
	ok(hero.Weapon.Def.Type == 1, "в руках меч")
	shots[0] = 0
	ok(hero.TryAttack(), "удар мечом")
	await frames(40)
	ok(arrows().size() == 0 and shots[0] == 0, "с мечом стрел нет (ShotFired %d)" % shots[0])
	await frames(60)
	# С посохом — один снаряд, без раздвоения.
	hero.SetWeaponInSlot(1, load("res://data/weapons/staff.tres"))
	ok(hero.Weapon.Def.Type == 3, "в руках посох (слот 2)")
	shots[0] = 0
	ok(hero.TryAttack(), "атака посохом")
	await frames(30)
	ok(shots[0] == 1 and homings().size() == 1 and arrows().size() == 0, "посох: ShotFired %d, снарядов посоха %d, стрел %d" % [shots[0], homings().size(), arrows().size()])
	await frames(120)
	# Обратно на лук — снова две.
	hero.SwapWeapon()
	ok(hero.Weapon.Def.Type == 2, "снова лук")
	hero.rotation = Vector3.ZERO
	shots[0] = 0
	await frames(30)
	ok(hero.TryAttack(), "выстрел после смены оружия")
	await frames(14)
	ok(arrows().size() == 2 and shots[0] == 1, "снова две стрелы (%d)" % arrows().size())

	# Модификаторы крита — от контроллера способностей, их три.
	await frames(90)  # стрелы долетают до выхода
	ok(helper.RemoveByAbility(hero.Stats, ab, "crit_chance") == 3, "у героя три модификатора крита от эффекта способности")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	# Сцену выгрузить до выхода: иначе при выходе посреди кадра движок пишет об утечках RID и ссылок.
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)
