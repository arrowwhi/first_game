extends SceneTree

# Шаг 8, пачка 2: способности оружия в ability_test.tscn.
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>] [--only=<раздел>]
const Mouse := preload("res://checks/common/mouse.gd")

const SCENE := "res://features/dev_tools/ability_test.tscn"
const NEW_IDS := ["wide_swing", "knockback", "shield_thorns", "pierce", "ricochet", "magic_area", "chain_lightning"]
const MELEE := ["wide_swing", "knockback", "shield_thorns"]
const RANGED := ["split_arrow", "pierce", "ricochet"]
const MAGIC := ["magic_area", "chain_lightning"]
const KIND_NAMES := ["skeleton_minion", "skeleton_warrior", "elite_warrior", "skeleton_mage", "skeleton_archer", "skeleton_boss"]
var failures := 0
var checks := 0
var shots_dir := ""
var only := ""

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
		if arg.begins_with("--only="):
			only = arg.substr(7)
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func near(a: float, b: float, eps := 1e-3) -> bool:
	return abs(a - b) <= eps

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	img.save_png(path)
	print("  SHOT ", path)

var scene: Node
var hero: Node
var ab: Node
var helper: Node

func def(id: String) -> Resource:
	return load("res://data/abilities/%s.tres" % id)

func target(letter: String) -> Node3D:
	return scene.get_node("Target" + letter)

func tdmg(letter: String) -> float:
	return 1000.0 - target(letter).get_node("HealthComponent").Current

func restore_targets() -> void:
	for l in ["A", "B", "C", "D"]:
		target(l).get_node("HealthComponent").Restore()

func park_targets() -> void:
	var i := 0
	for l in ["A", "B", "C", "D"]:
		target(l).global_position = Vector3(30 + 4 * i, 0, 30)
		i += 1
	restore_targets()

func load_scene() -> void:
	change_scene_to_file(SCENE)
	await frames(6)
	scene = current_scene
	hero = scene.get_node("Hero")
	ab = scene.get_node("Abilities")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	# Без критов: урон повторяем. Прочность щита огромная: щит не ломается.
	helper.AddFlat(hero.Stats, 17, -10.0)
	helper.AddFlat(hero.Stats, 21, 100000.0)
	helper.Watch(scene)
	helper.WatchShots(scene)
	hero.Health.InvulnerableFor(100000.0)
	await frames(2)

func take_n(id: String, n: int) -> bool:
	var all := true
	for i in n:
		all = all and ab.CanTake(id) and scene.TakeAbility(id)
	return all

# Враг-мишень: не двигается (кадр физики выключен), здоровье +2000.
func dummy(pos: Vector3) -> Node:
	var e = scene.SpawnEnemy(pos)
	await frames(1)
	e.set_physics_process(false)
	helper.AddFlat(e.Stats, 10, 2000.0)
	e.Health.Restore()
	return e

func edmg(e) -> float:
	return e.Health.MaxHealth - e.Health.Current

func hero_face(dir: Vector3) -> void:
	hero.rotation = Vector3(0, atan2(-dir.x, -dir.z), 0)

func ready_attack(point: Vector3, limit := 120) -> bool:
	for i in limit:
		hero.AimAtWorldPoint(point)
		if hero.TryAttack():
			return true
		await physics_frame
	return false

func run() -> void:
	root.size = Vector2i(1152, 648)
	for sec in ["pool", "wide", "knock", "wall", "thorns", "thorns_react", "dispose", "ranged", "adjacent", "combo", "area", "chain", "reset"]:
		if only == "" or only == sec:
			await call("sec_" + sec)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

# ---------------------------------------------------------------------------------------------
func count_offers(n: int) -> Dictionary:
	var seen := {}
	for i in n:
		for id in helper.RegularOfferIds(ab):
			seen[id] = seen.get(id, 0) + 1
	return seen

func sec_pool() -> void:
	print("== Набор, отбор по оружию, пределы")
	await load_scene()
	var pool = load("res://data/abilities/ability_pool.tres")
	var ids := []
	for d in pool.Abilities:
		ids.append(d.Id)
	ok(ids.size() == 36 and ids.slice(29) == NEW_IDS, "36 способностей, последние 7 новые: %s" % [ids.slice(29)])
	var expect := {"wide_swing": [1, 3, "WideSwingDef"], "knockback": [1, 1, "KnockbackDef"], "shield_thorns": [1, 3, "ShieldThornsDef"],
		"pierce": [2, 1, "PierceDef"], "ricochet": [2, 1, "RicochetDef"], "magic_area": [3, 3, "MagicAreaDef"], "chain_lightning": [3, 1, "ChainLightningDef"]}
	for id in NEW_IDS:
		var d := def(id)
		var e: Array = expect[id]
		ok(d.Id == id and d.Kind == 1 and d.Weapon == e[0] and d.MaxTakes == e[1] and d.Weight == 1.0 and d.get_script().resource_path.get_file() == e[2] + ".cs",
			"%s: пассивная, оружие %d, предел %d, вес 1, %s, «%s»" % [id, d.Weapon, d.MaxTakes, e[2], d.DisplayName])
	var sa := def("split_arrow")
	ok(sa.get_script().resource_path == "res://features/abilities/ranged/SplitArrowDef.cs", "раздвоение стрелы в abilities/ranged/")

	var seen := count_offers(400)
	ok(MELEE.all(func(i): return seen.get(i, 0) > 0) and RANGED.all(func(i): return seen.get(i, 0) > 0), "лук+меч: ближние и дальнобойные предлагаются %s" % [seen])
	ok(MAGIC.all(func(i): return seen.get(i, 0) == 0), "лук+меч: магические не предлагаются")
	ok(scene.CycleWeapon() == "staff", "посох в слоте 1")
	seen = count_offers(400)
	ok(MAGIC.all(func(i): return seen.get(i, 0) > 0) and MELEE.all(func(i): return seen.get(i, 0) > 0), "посох+меч: магические и ближние %s" % [seen])
	ok(RANGED.all(func(i): return seen.get(i, 0) == 0), "посох+меч: дальнобойные не предлагаются")
	hero.SetWeaponInSlot(1, load("res://data/weapons/meteor_staff.tres"))
	seen = count_offers(400)
	ok(MAGIC.all(func(i): return seen.get(i, 0) > 0) and MELEE.all(func(i): return seen.get(i, 0) == 0) and RANGED.all(func(i): return seen.get(i, 0) == 0), "посох+посох: из оружейных только магические %s" % [seen])

	for id in NEW_IDS:
		var mx: int = def(id).MaxTakes
		ok(take_n(id, mx), "%s: взято %d раз" % [id, mx])
		ok(not ab.CanTake(id) and not scene.TakeAbility(id) and ab.TimesTaken(id) == mx, "%s: сверх предела (%d) отклонено" % [id, mx])
		ok(helper.EffectAttached(ab, id), "%s: эффект %s подключён" % [id, helper.EffectType(ab, id)])
	seen = count_offers(200)
	ok(NEW_IDS.all(func(i): return seen.get(i, 0) == 0), "взятые до предела не предлагаются")

# ---------------------------------------------------------------------------------------------
func swing_once() -> bool:
	var sword = hero.Weapon
	await wait_until(func(): return not sword.IsBusy, 120)
	await frames(30)
	var started: bool = sword.TryAttackAt(Vector3(0, 1, -5), Vector3(0, 0, -5))
	await frames(40)
	return started

func sec_wide() -> void:
	print("== Широкий замах")
	await load_scene()
	hero.set("_aimDeadZone", 100000.0)
	hero.SwapWeapon()
	await frames(2)
	hero.global_position = Vector3.ZERO
	hero_face(Vector3.FORWARD)
	park_targets()
	var sword = hero.Weapon
	ok(sword.Def.Id == "sword" and sword.ArcScale == 1.0 and sword.RangeScale == 1.0, "меч в руках, множители 1")
	target("A").global_position = Vector3(1.75, 0, -1.2)
	target("B").global_position = Vector3(0, 0, -2.6)
	await frames(2)
	ok(await swing_once(), "удар начат")
	ok(sword.SwingSize.is_equal_approx(Vector3(2, 1.6, 1.5)), "форма без способности %s" % sword.SwingSize)
	ok(tdmg("A") == 0.0 and tdmg("B") == 0.0, "без способности мишени сбоку и впереди не задеты (A %.1f, B %.1f)" % [tdmg("A"), tdmg("B")])
	ok(scene.TakeAbility("wide_swing"), "взят 1 раз")
	ok(near(helper.Number(ab, "wide_swing", "ArcScale"), 1.25) and near(sword.ArcScale, 1.25) and near(sword.RangeScale, 1.25), "×1,25 на мече")
	ok(await swing_once(), "удар")
	ok(sword.SwingSize.is_equal_approx(Vector3(2.5, 1.6, 1.875)), "форма ×1,25: %s" % sword.SwingSize)
	ok(take_n("wide_swing", 2), "взято ещё 2")
	ok(not ab.CanTake("wide_swing") and not scene.TakeAbility("wide_swing"), "четвёртое отклонено")
	ok(near(sword.ArcScale, 1.75) and near(sword.RangeScale, 1.75), "×1,75 после трёх")
	ok(await swing_once(), "удар")
	ok(sword.SwingSize.is_equal_approx(Vector3(3.5, 1.6, 2.625)), "форма ×1,75: %s" % sword.SwingSize)
	var shape: CollisionShape3D = sword.get_node("HitboxComponent/CollisionShape3D")
	ok(near(shape.position.z, -0.4 - 2.625 / 2.0), "ближний край на месте: центр z %.3f" % shape.position.z)
	ok(tdmg("A") > 0.0 and tdmg("B") > 0.0, "мишени сбоку и впереди задеты (A %.1f, B %.1f)" % [tdmg("A"), tdmg("B")])
	var fresh := (load("res://features/weapons/melee/melee_weapon.tscn") as PackedScene).instantiate()
	var fresh_box: BoxShape3D = fresh.get_node("HitboxComponent/CollisionShape3D").shape
	ok(fresh_box.size.is_equal_approx(Vector3(2, 1.6, 1.5)), "ресурс формы сцены не изменён: %s" % fresh_box.size)
	fresh.free()
	hero.SetWeaponInSlot(1, load("res://data/weapons/sword.tres"))
	await frames(1)
	var sword2 = hero.GetWeapon(1)
	ok(sword2 != sword and near(sword2.ArcScale, 1.75) and near(sword2.RangeScale, 1.75), "новый меч в слоте получил ×1,75")
	hero.SwapWeapon()
	await frames(1)
	ok(hero.Weapon.Def.Id == "bow" and not ("ArcScale" in hero.Weapon), "в руках лук: широкого замаха у него нет")
	hero.SwapWeapon()
	await frames(1)
	ok(hero.Weapon == sword2 and near(sword2.ArcScale, 1.75), "обратно меч ×1,75")
	target("A").global_position = Vector3(1.75, 0, -1.2)
	target("B").global_position = Vector3(0, 0, -2.6)
	hero_face(Vector3.FORWARD)
	await frames(2)
	await wait_until(func(): return not sword2.IsBusy, 120)
	await frames(20)
	sword2.TryAttackAt(Vector3(0, 1, -5), Vector3(0, 0, -5))
	await frames(9)
	await shot("b2_wide_swing")
	await frames(30)

# ---------------------------------------------------------------------------------------------
# Удар мечом по врагу: [попал, макс. удаление от героя сверх начального за 40 кадров, статус отброса был].
func hit_enemy(e, chase_to := 0.0) -> Array:
	var hits0: int = helper.WeaponHits
	var landed := false
	for i in 150:
		if helper.WeaponHits > hits0:
			landed = true
			break
		if not hero.Weapon.IsBusy:
			if chase_to > 0.0:
				var away: Vector3 = hero.global_position - e.global_position
				away.y = 0
				away = away.normalized() if away.length() > 0.01 else Vector3.BACK
				hero.global_position = Vector3(e.global_position.x, 0, e.global_position.z) + away * chase_to
			hero.AimAtWorldPoint(e.global_position + Vector3(0, 1, 0))
			hero.TryAttack()
		await physics_frame
	var d0: float = (e.global_position - hero.global_position).length()
	var maxd := d0
	var had_status := false
	for i in 40:
		if not is_instance_valid(e):
			break
		if helper.KnockbackCount(e) > 0:
			had_status = true
		maxd = max(maxd, (e.global_position - hero.global_position).length())
		await physics_frame
	return [landed, maxd - d0, had_status]

func spawn_tough(kind: int, pos: Vector3) -> Node:
	var en = scene.SpawnEnemyOfKind(kind, pos)
	await frames(2)
	helper.AddFlat(en.Stats, 10, 5000.0)
	en.Health.Restore()
	return en

func sec_knock() -> void:
	print("== Отбрасывание: сравнение и шесть видов врагов")
	await load_scene()
	park_targets()
	hero.SwapWeapon()
	await frames(2)
	hero.global_position = Vector3(0, 0, 4)
	var e = await spawn_tough(0, Vector3(0, 0, 2))
	await frames(20)
	var base: Array = await hit_enemy(e)
	ok(base[0] and not base[2], "без способности: удар есть, статуса отброса нет (сдвиг %.2f м)" % base[1])
	e.queue_free()
	await frames(2)
	ok(scene.TakeAbility("knockback") and not ab.CanTake("knockback") and not scene.TakeAbility("knockback"), "отбрасывание взято, второе взятие отклонено")
	hero.global_position = Vector3(0, 0, 4)
	e = await spawn_tough(0, Vector3(0, 0, 2))
	await frames(20)
	var k0: float = helper.Number(ab, "knockback", "KnockCount")
	var with: Array = await hit_enemy(e)
	ok(with[0] and with[2] and helper.Number(ab, "knockback", "KnockCount") == k0 + 1, "со способностью: статус отброса, KnockCount +1")
	ok(with[1] - base[1] >= 1.0, "отлетел дальше: %.2f против %.2f м" % [with[1], base[1]])
	await frames(30)
	ok(helper.KnockbackCount(e) == 0, "статус снят после конца")
	e.queue_free()
	await frames(2)

	for kind in 6:
		hero.global_position = Vector3(0, 0, 4)
		var dist := 3.0 if kind == 5 else 2.0
		var en = await spawn_tough(kind, Vector3(0, 0, 4 - dist))
		await frames(10)
		var r: Array = await hit_enemy(en, 2.3 if kind == 5 else 1.6)
		var name: String = KIND_NAMES[kind]
		if kind == 5:
			ok(r[0] and not r[2], "%s: задет, не отброшен (сдвиг %.2f) %s" % [name, r[1], r])
		else:
			ok(r[0] and r[2], "%s: задет и отброшен (сдвиг %.2f м) %s" % [name, r[1], r])
		await frames(90)
		var p: Vector3 = en.global_position
		var nav: Vector3 = helper.ClosestNavPoint(en)
		var off := Vector2(p.x - nav.x, p.z - nav.z).length()
		var st: String = helper.StateName(en)
		ok(not en.IsDead and helper.KnockbackCount(en) == 0 and st != "" and p.y > -0.3 and p.y < 0.6 and off < 0.8,
			"%s: через 1,5 с жив, состояние %s, y %.2f, от сетки %.2f м" % [name, st, p.y, off])
		en.queue_free()
		await frames(3)

	hero.global_position = Vector3(0, 0, 6)
	var elite = await spawn_tough(2, Vector3(0, 0, -4))
	var dashed := await wait_until(func(): return helper.StateName(elite) == "DashState", 60 * 20)
	ok(dashed and not helper.CanKnockBack(elite), "усиленный воин в рывке: CanKnockBack false (%s)" % helper.StateName(elite))
	await wait_until(func(): return helper.StateName(elite) != "DashState", 60 * 5)
	ok(helper.CanKnockBack(elite), "после рывка снова можно (%s)" % helper.StateName(elite))
	elite.queue_free()
	await frames(2)
	var boss = await spawn_tough(5, Vector3(10, 0, 10))
	ok(not helper.CanKnockBack(boss), "босс: CanKnockBack false")
	boss.queue_free()
	await frames(2)

	hero.SwapWeapon()
	await frames(1)
	hero.global_position = Vector3(0, 0, 4)
	var e2 = await dummy(Vector3(0, 0, -2))
	k0 = helper.Number(ab, "knockback", "KnockCount")
	var hits0: int = helper.WeaponHits
	await ready_attack(e2.global_position + Vector3(0, 1, 0))
	await wait_until(func(): return helper.WeaponHits > hits0, 120)
	ok(hero.Weapon.Def.Id == "bow" and helper.WeaponHits > hits0 and helper.Number(ab, "knockback", "KnockCount") == k0 and helper.KnockbackCount(e2) == 0, "лук в руках: стрела попала, отброса нет")
	hero.SwapWeapon()
	await frames(1)
	hero.global_position = Vector3(0, 0, -0.5)
	var r2: Array = await hit_enemy(e2)
	ok(r2[0] and helper.Number(ab, "knockback", "KnockCount") == k0 + 1, "снова меч: отброс есть")
	e2.queue_free()
	await frames(2)

func sec_wall() -> void:
	print("== Отбрасывание у стены (стена x = −8, грань −7,8)")
	await load_scene()
	park_targets()
	hero.SwapWeapon()
	ok(scene.TakeAbility("knockback"), "отбрасывание взято")
	hero.set("_aimDeadZone", 100000.0)
	await frames(2)
	for kind in 5:
		hero.global_position = Vector3(-5.0, 0, 0)
		hero_face(Vector3.LEFT)
		var en = await spawn_tough(kind, Vector3(-6.7, 0, 0))
		await frames(3)
		var hits0: int = helper.WeaponHits
		var minx := 100.0
		var minx_free := 100.0
		var had := false
		var shot_done := false
		for i in 150:
			if helper.WeaponHits == hits0 and not hero.Weapon.IsBusy:
				hero.global_position = Vector3(en.global_position.x + 1.6, 0, en.global_position.z)
				hero_face(Vector3.LEFT)
				hero.TryAttack()
			if helper.KnockbackCount(en) > 0:
				had = true
				if kind == 0 and not shot_done:
					shot_done = true
					await shot("b2_knockback_wall")
			if helper.KnockbackCount(en) > 0:
				minx = min(minx, en.global_position.x)
			else:
				minx_free = min(minx_free, en.global_position.x)
			await physics_frame
		var p: Vector3 = en.global_position
		var nav: Vector3 = helper.ClosestNavPoint(en)
		var off := Vector2(p.x - nav.x, p.z - nav.z).length()
		var name: String = KIND_NAMES[kind]
		ok(helper.WeaponHits > hits0 and had, "%s у стены: задет, отброшен" % name)
		ok(minx > -7.8, "%s: при отбросе центр не заходил за грань стены (мин. x %.2f; без отброса %.2f)" % [name, minx, minx_free])
		ok(off < 0.8 and p.y > -0.3 and p.y < 0.6, "%s: у сетки (%.2f м), y %.2f" % [name, off, p.y])
		ok(not en.IsDead and helper.KnockbackCount(en) == 0, "%s: автомат дальше: %s" % [name, helper.StateName(en)])
		en.queue_free()
		await frames(3)

# ---------------------------------------------------------------------------------------------
func press_block(down: bool) -> void:
	var pos := Vector2(900, 560)
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_RIGHT
	ev.button_mask = MOUSE_BUTTON_MASK_RIGHT if down else 0
	ev.pressed = down
	ev.position = Mouse.to_window(root, pos)
	ev.global_position = ev.position
	Input.parse_input_event(ev)

func sec_thorns() -> void:
	print("== Шипы на щите")
	await load_scene()
	park_targets()
	hero.SwapWeapon()
	hero.set("_aimDeadZone", 100000.0)
	await frames(2)
	hero.global_position = Vector3.ZERO
	hero_face(Vector3.FORWARD)
	press_block(true)
	await frames(5)
	ok(hero.Shield.IsRaised, "щит поднят")
	var m = await spawn_tough(0, Vector3(0, 0, -2.5))
	var b0: int = helper.Blocks
	await wait_until(func(): return helper.Blocks > b0, 600)
	ok(helper.Blocks > b0 and helper.LastBlockAttackerKnown and helper.LastBlockWeaponType == 1, "удар скелета принят щитом: %.1f, атакующий известен, тип 1" % helper.LastBlocked)
	ok(edmg(m) == 0.0, "без способности скелет цел")
	ok(scene.TakeAbility("shield_thorns"), "шипы взяты")
	b0 = helper.Blocks
	var h0: float = edmg(m)
	await wait_until(func(): return helper.Blocks > b0, 600)
	await frames(1)
	ok(near(edmg(m) - h0, helper.LastBlocked * 0.3, 0.01), "1 взятие: вернулось %.2f = 0,3 × %.2f" % [edmg(m) - h0, helper.LastBlocked])
	ok(take_n("shield_thorns", 2) and not scene.TakeAbility("shield_thorns"), "ещё 2 взятия, четвёртое отклонено")
	ok(near(helper.Number(ab, "shield_thorns", "ReturnFraction"), 0.9), "доля 0,9")
	b0 = helper.Blocks
	h0 = edmg(m)
	await wait_until(func(): return helper.Blocks > b0, 600)
	await frames(1)
	ok(near(edmg(m) - h0, helper.LastBlocked * 0.9, 0.01), "3 взятия: вернулось %.2f = 0,9 × %.2f" % [edmg(m) - h0, helper.LastBlocked])
	ok(near(helper.Number(ab, "shield_thorns", "TotalReturned"), edmg(m), 0.01), "TotalReturned = урон скелету (%.2f)" % edmg(m))
	await shot("b2_thorns")
	var b1: float = helper.LastBlocked
	m.queue_free()
	await frames(2)

	# Ступень 2: урон врага умножен (DamageBonus), шипы возвращают долю уже умноженного принятого щитом урона.
	var td = load("res://data/difficulty/difficulty_rules.tres").Tiers[1]
	var m2 = await spawn_tough(0, Vector3(0, 0, -2.5))
	m2.SetDifficulty(td.EnemyHealthMultiplier, td.EnemyDamageMultiplier)
	await frames(1)
	m2.Health.Restore()
	b0 = helper.Blocks
	h0 = edmg(m2)
	await wait_until(func(): return helper.Blocks > b0, 600)
	await frames(1)
	ok(near(helper.LastBlocked, b1 * td.EnemyDamageMultiplier, 0.05), "ступень 2: щит принял %.2f = %.2f × %.1f" % [helper.LastBlocked, b1, td.EnemyDamageMultiplier])
	ok(near(edmg(m2) - h0, helper.LastBlocked * 0.9, 0.01), "ступень 2: вернулось %.2f = 0,9 × %.2f (броня и множители врага не мешают)" % [edmg(m2) - h0, helper.LastBlocked])
	m2.queue_free()
	await frames(2)

	var a = await spawn_tough(4, Vector3(0, 0, -9))
	b0 = helper.Blocks
	var ok_arrow := await wait_until(func(): return helper.Blocks > b0 and helper.LastBlockWeaponType == 2, 60 * 15)
	await frames(1)
	ok(ok_arrow and edmg(a) > 0.0 and near(edmg(a), helper.LastBlocked * 0.9 * (helper.Blocks - b0), 0.05), "стрела лучника принята щитом, лучнику вернулось %.2f (блоков %d по %.2f)" % [edmg(a), helper.Blocks - b0, helper.LastBlocked])
	a.queue_free()
	# Стрелы, выпущенные лучником до удаления, долетают: ждём, чтобы они не попали в проверку мага.
	await frames(120)

	var taken := [0]
	hero.get_node("HurtboxComponent").HitTaken.connect(func(_d, _s): taken[0] += 1)
	var mg = await spawn_tough(3, Vector3(0, 0, -7))
	b0 = helper.Blocks
	var ok_mage := await wait_until(func(): return taken[0] > 0, 60 * 15)
	await frames(2)
	ok(ok_mage and hero.Shield.IsRaised and helper.Blocks == b0 and edmg(mg) == 0.0, "удар мага прошёл при поднятом щите: блоков нет, маг цел (%s, %s, блоков %d, урон магу %.2f)" % [ok_mage, hero.Shield.IsRaised, helper.Blocks - b0, edmg(mg)])
	mg.queue_free()
	press_block(false)
	await frames(2)

	var t = await dummy(Vector3(3, 0, -3))
	hero.SwapWeapon()
	await frames(1)
	helper.RaiseBlocked(scene, 10.0, t.global_position, t.Stats)
	ok(hero.Weapon.Def.Id == "bow" and edmg(t) == 0.0, "лук в руках: «при блоке» без шипов")
	hero.SwapWeapon()
	await frames(1)
	helper.RaiseBlocked(scene, 10.0, t.global_position, t.Stats)
	ok(near(edmg(t), 9.0), "меч в руках: вернулось 9 из 10 (%.2f)" % edmg(t))
	var before: float = helper.Number(ab, "shield_thorns", "TotalReturned")
	helper.RaiseBlocked(scene, 10.0, Vector3.ZERO, null)
	ok(helper.Number(ab, "shield_thorns", "TotalReturned") == before, "атакующий неизвестен: ничего")
	t.Health.TakeDamage(1e9)
	await frames(1)
	helper.RaiseBlocked(scene, 10.0, Vector3.ZERO, t.Stats)
	ok(helper.Number(ab, "shield_thorns", "TotalReturned") == before, "атакующий мёртв: ничего")

# ---------------------------------------------------------------------------------------------
# Ревью: в одном кадре снаряд засчитывает одну цель, даже если его зона пересекает двух сразу.
func frames_of(i: int) -> Array:
	var r := []
	for f in String(helper.ProjHitFrames[i]).split(";", false):
		r.append(int(f))
	return r

func distinct(a: Array) -> bool:
	var seen := {}
	for x in a:
		if seen.has(x):
			return false
		seen[x] = true
	return true

# Имя владельца зоны урона из последнего пути в строке пробы "путь;путь;": предпоследний сегмент пути.
func last_hit_owner(paths: String) -> String:
	var list := paths.split(";", false)
	if list.is_empty():
		return ""
	var parts := list[list.size() - 1].split("/", false)
	return parts[parts.size() - 2] if parts.size() >= 2 else ""

func sec_adjacent() -> void:
	print("== Две цели вплотную на пути стрелы")
	await load_scene()
	park_targets()
	hero.global_position = Vector3.ZERO
	helper.TrackProjectiles(scene)
	# A и B бок о бок, обе накрывают линию стрелы (x = 0,27); C в 4 м.
	target("A").global_position = Vector3(0.27 - 0.3, 0, -6)
	target("B").global_position = Vector3(0.27 + 0.3, 0, -6)
	target("C").global_position = Vector3(4.27, 0, -7)
	await frames(2)
	await fire_and_wait(Vector3(0.27, 1, -20))
	ok(tdmg("A") + tdmg("B") > 0 and (tdmg("A") == 0.0 or tdmg("B") == 0.0), "без способностей: урон одной из двух (A %.2f, B %.2f)" % [tdmg("A"), tdmg("B")])
	ok(scene.TakeAbility("ricochet"), "рикошет взят")
	restore_targets()
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0.27, 1, -20))
	var fr := frames_of(0)
	ok(helper.ProjHits.size() == 1 and helper.ProjHits[0] == 2 and distinct(fr), "рикошет: два попадания в разных кадрах %s, цели %s" % [fr, helper.ProjTargets])
	ok(tdmg("A") > 0 and tdmg("B") > 0 and tdmg("C") == 0.0, "в кадре касания одна цель, отскок — в ближайшую не задетую (соседнюю, 0,6 м), C в 4 м не задета (A %.2f, B %.2f)" % [tdmg("A"), tdmg("B")])
	# Стык пробивания и рикошета: D впереди, пара A/B за ним, C в стороне.
	ok(scene.TakeAbility("pierce"), "пробивание взято")
	restore_targets()
	target("D").global_position = Vector3(0.27, 0, -4)
	target("C").global_position = Vector3(3.27, 0, -8.5)
	await frames(2)
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0.27, 1, -20))
	fr = frames_of(0)
	ok(helper.ProjHits.size() == 1 and helper.ProjHits[0] == 4 and distinct(fr), "пробивание + рикошет: 4 попадания, все в разных кадрах %s, цели %s" % [fr, helper.ProjTargets])
	ok(tdmg("D") > 0 and tdmg("A") > 0 and tdmg("B") > 0 and tdmg("C") > 0 and near(tdmg("A"), tdmg("D")) and near(tdmg("B"), tdmg("D")), "D, A, B насквозь и рикошет в C, каждой полный урон один раз (D %.2f, A %.2f, B %.2f, C %.2f)" % [tdmg("D"), tdmg("A"), tdmg("B"), tdmg("C")])

# Решение координатора: шипы бьют «без реакции» — цифра есть, HitTaken и оглушения нет; цепная молния HitTaken даёт.
func sec_thorns_react() -> void:
	print("== Шипы без реакции, цепная молния с реакцией")
	await load_scene()
	park_targets()
	hero.SwapWeapon()
	hero.set("_aimDeadZone", 100000.0)
	await frames(2)
	hero.global_position = Vector3.ZERO
	hero_face(Vector3.FORWARD)
	press_block(true)
	await frames(5)
	ok(hero.Shield.IsRaised and take_n("shield_thorns", 3), "щит поднят, шипы взяты 3 раза")
	var m = await spawn_tough(0, Vector3(0, 0, -2.5))
	var taken := [0]
	var resolved := [0]
	var hb = m.get_node("HurtboxComponent")
	hb.HitTaken.connect(func(_d, _s): taken[0] += 1)
	hb.HitResolved.connect(func(_d, _a, _c, _s): resolved[0] += 1)
	var b0: int = helper.Blocks
	var stunned := false
	var states := {}
	for f in 60 * 12:
		await frames(1)
		var st: String = helper.StateName(m)
		states[st] = true
		if st == "HitStunState": stunned = true
		if helper.Blocks - b0 >= 4: break
	await frames(2)
	var blocks: int = helper.Blocks - b0
	ok(blocks >= 4, "скелет продолжает бить в щит: блоков %d за время проверки" % blocks)
	ok(resolved[0] == blocks and edmg(m) > 0.0, "шипы: HitResolved %d (по одному на блок), урон скелету %.2f" % [resolved[0], edmg(m)])
	ok(taken[0] == 0, "шипы: HitTaken у атакующего нет (%d)" % taken[0])
	ok(not stunned, "скелет не входил в оглушение (состояния %s)" % [states.keys()])
	press_block(false)
	m.queue_free()
	await frames(2)
	# Цепная молния: перескок бьёт с реакцией.
	for k in 5:
		if hero.Weapon.Def.Id == "staff": break
		scene.CycleWeapon()
		await frames(2)
	ok(hero.Weapon.Def.Id == "staff" and scene.TakeAbility("chain_lightning"), "посох в руках, цепная молния взята")
	target("A").global_position = Vector3(0, 0, -6)
	target("B").global_position = Vector3(3, 0, -7)
	await frames(2)
	var bt := [0]
	target("B").get_node("HurtboxComponent").HitTaken.connect(func(_d, _s): bt[0] += 1)
	await fire_and_wait(Vector3(0, 1, -6), 60)
	ok(tdmg("B") > 0.0 and bt[0] >= 1, "цепная молния: B задета (%.2f), HitTaken у неё есть (%d)" % [tdmg("B"), bt[0]])

# Ревью: стрелок удалён, пока его стрела летит; стрела в поднятый щит — без исключений, шипы ничего не делают.
func enemy_arrow() -> Node:
	for n in scene.find_children("*", "Node3D", true, false):
		if n.has_method("SetPierce") and not n.is_queued_for_deletion() and n.TargetHurtboxMask == 8 and not n.IsFinished and n.Traveled > 1.0:
			return n
	return null

func sec_dispose() -> void:
	print("== Стрелок удалён до попадания стрелы в щит")
	await load_scene()
	park_targets()
	hero.SwapWeapon()
	hero.set("_aimDeadZone", 100000.0)
	await frames(2)
	hero.global_position = Vector3.ZERO
	hero_face(Vector3.FORWARD)
	press_block(true)
	await frames(5)
	ok(hero.Shield.IsRaised and scene.TakeAbility("shield_thorns"), "щит поднят, шипы взяты")
	var blocked := [0]
	hero.get_node("HurtboxComponent").HitBlocked.connect(func(_a, _s): blocked[0] += 1)
	var a = await spawn_tough(4, Vector3(0, 0, -14))
	var found := await wait_until(func(): return enemy_arrow() != null, 60 * 15)
	var arrow = enemy_arrow()
	ok(found and is_instance_valid(a), "стрелок выстрелил, стрела в полёте")
	if not found:
		return
	var absorbed := [0]
	arrow.Absorbed.connect(func(_t, _x): absorbed[0] += 1)
	a.queue_free()
	await frames(1)
	ok(not is_instance_valid(a), "стрелок удалён")
	var dur0: float = hero.Shield.Durability
	var b0: int = helper.Blocks
	var r0: float = helper.Number(ab, "shield_thorns", "TotalReturned")
	await wait_until(func(): return blocked[0] > 0, 120)
	await frames(2)
	ok(blocked[0] == 1 and absorbed[0] == 1 and hero.Shield.Durability < dur0, "стрела принята щитом: HitBlocked %d, Absorbed %d, прочность %.1f → %.1f" % [blocked[0], absorbed[0], dur0, hero.Shield.Durability])
	ok(helper.Blocks == b0 + 1 and not helper.LastBlockAttackerKnown, "«при блоке» пришло с неизвестным атакующим")
	ok(helper.Number(ab, "shield_thorns", "TotalReturned") == r0, "шипы ничего не вернули")
	press_block(false)
	await frames(2)

# ---------------------------------------------------------------------------------------------
func fire_and_wait(point: Vector3, frames_after := 90) -> bool:
	var l0: int = helper.Launched
	var okf := await ready_attack(point)
	await wait_until(func(): return helper.Launched > l0, 60)
	await frames(frames_after)
	return okf

func line(letters: Array, z0: float, step: float, x := 0.27) -> void:
	var i := 0
	for l in letters:
		target(l).global_position = Vector3(x, 0, z0 - step * i)
		i += 1

func arrows_in_flight() -> int:
	var n := 0
	for c in scene.get_node("Projectiles").get_children():
		if c.has_method("SetPierce") and not c.is_queued_for_deletion():
			n += 1
	return n

func sec_ranged() -> void:
	print("== Пробивание")
	await load_scene()
	park_targets()
	hero.global_position = Vector3.ZERO
	helper.TrackProjectiles(scene)
	line(["A", "B"], -6.0, 2.0)
	await frames(2)
	await fire_and_wait(Vector3(0.27, 1, -20))
	var d0 := tdmg("A")
	ok(d0 > 0.0 and tdmg("B") == 0.0, "без способностей: A %.2f, B не задета" % d0)
	ok(scene.TakeAbility("pierce") and not scene.TakeAbility("pierce"), "пробивание взято, второе отклонено")
	park_targets()
	line(["A", "B", "C", "D"], -6.0, 2.0)
	await frames(2)
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0.27, 1, -30))
	ok(helper.ProjPierce.size() == 1 and helper.ProjPierce[0] == 2, "стреле поставлено пробивание 2 (%s)" % [helper.ProjPierce])
	ok(near(tdmg("A"), d0) and near(tdmg("B"), d0) and near(tdmg("C"), d0) and tdmg("D") == 0.0, "A, B, C по %.2f (полный урон), D не задета (%.2f)" % [tdmg("C"), tdmg("D")])
	park_targets()
	hero.global_position = Vector3(-4, 0, 0)
	target("A").global_position = Vector3(-6.0, 0, 0.27)
	target("B").global_position = Vector3(-10.0, 0, 0.27)
	await frames(2)
	await fire_and_wait(Vector3(-20, 1, 0.27))
	ok(tdmg("A") > 0.0 and tdmg("B") == 0.0, "стена: A задета, B за стеной нет (A %.2f)" % tdmg("A"))
	hero.global_position = Vector3.ZERO
	ok(scene.CycleWeapon() == "staff", "посох в руках")
	await frames(2)
	park_targets()
	target("A").global_position = Vector3(0, 0, -6)
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0, 1, -6))
	ok(helper.ProjPierce.size() == 1 and helper.ProjPierce[0] == 0, "посох: снаряд без пробивания")
	scene.CycleWeapon()
	ok(scene.CycleWeapon() == "bow", "снова лук")
	await frames(30)
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0.27, 1, -20))
	ok(helper.ProjPierce.size() == 1 and helper.ProjPierce[0] == 2, "снова лук: пробивание 2")

	print("== Рикошет")
	await load_scene()
	park_targets()
	hero.global_position = Vector3.ZERO
	helper.TrackProjectiles(scene)
	ok(scene.TakeAbility("ricochet") and not scene.TakeAbility("ricochet"), "рикошет взят, второе отклонено")
	target("A").global_position = Vector3(0.27, 0, -6)
	target("B").global_position = Vector3(3.27, 0, -7)
	target("C").global_position = Vector3(7.5, 0, -11)
	await frames(2)
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0.27, 1, -20))
	ok(helper.ProjRicochet.size() == 1 and helper.ProjRicochet[0] == 1 and helper.ProjPierce[0] == 0, "стреле поставлен 1 рикошет")
	ok(tdmg("A") > 0.0 and near(tdmg("B"), tdmg("A")) and tdmg("C") == 0.0 and tdmg("D") == 0.0, "A %.2f → рикошет в B %.2f, C (6 м от B) не задета (%.2f)" % [tdmg("A"), tdmg("B"), tdmg("C")])
	ok(helper.ProjHits.size() == 1 and helper.ProjHits[0] == 2, "одна стрела, два попадания: %s" % [helper.ProjTargets])
	park_targets()
	target("A").global_position = Vector3(0.27, 0, -6)
	target("B").global_position = Vector3(6.6, 0, -6)
	await frames(2)
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0.27, 1, -20))
	ok(helper.ProjHits.size() == 1 and helper.ProjHits[0] == 1 and tdmg("B") == 0.0, "цели в 6 м нет (B за 6,3 м): одно попадание")
	ok(arrows_in_flight() == 0, "стрел в полёте не осталось")

func sec_combo() -> void:
	print("== Пробивание + рикошет")
	await load_scene()
	park_targets()
	hero.global_position = Vector3.ZERO
	ok(scene.TakeAbility("pierce") and scene.TakeAbility("ricochet"), "пробивание и рикошет взяты")
	helper.TrackProjectiles(scene)
	line(["A", "B", "C"], -6.0, 2.0)
	target("D").global_position = Vector3(3.27, 0, -11)
	await frames(2)
	helper.ResetProjectiles()
	await fire_and_wait(Vector3(0.27, 1, -30))
	ok(helper.ProjHits.size() == 1 and helper.ProjHits[0] == 4, "одна стрела: A, B, C насквозь, потом рикошет в D: %s" % [helper.ProjTargets])
	ok(tdmg("A") > 0 and near(tdmg("B"), tdmg("A")) and near(tdmg("C"), tdmg("A")) and near(tdmg("D"), tdmg("A")), "у всех по %.2f" % tdmg("A"))
	ok(helper.ProjTargets.size() == 1 and last_hit_owner(helper.ProjTargets[0]) == "TargetD", "рикошет последним: %s" % [helper.ProjTargets])

	print("== Раздвоение + пробивание + рикошет (обе стрелы)")
	await load_scene()
	park_targets()
	hero.global_position = Vector3.ZERO
	hero.set("_aimDeadZone", 100000.0)
	hero_face(Vector3.FORWARD)
	ok(scene.TakeAbility("split_arrow") and scene.TakeAbility("pierce") and scene.TakeAbility("ricochet"), "раздвоение, пробивание, рикошет взяты")
	helper.TrackProjectiles(scene)
	await frames(2)
	helper.ResetProjectiles()
	var shots0: int = helper.Shots
	var l0: int = helper.Launched
	# Мишени ставим после выстрела по факту направлений стрел: так не зависим от угла раздвоения.
	hero.AimAtWorldPoint(Vector3(0.27, 1, -20))
	ok(hero.TryAttack(), "выстрел")
	await wait_until(func(): return helper.Launched - l0 >= 2, 60)
	var dirs: Array = helper.LaunchedDirections()
	var origins: Array = helper.LaunchedOrigins()
	ok(dirs.size() == 2, "две стрелы в полёте")
	var groups := []
	if dirs.size() == 2:
		var k := 0
		for i in 2:
			var d: Vector3 = dirs[i]
			var o: Vector3 = origins[i]
			var g := []
			for s in [6.0, 7.5, 9.0]:
				g.append(await dummy(Vector3(o.x + d.x * s, 0, o.z + d.z * s)))
			var side := Vector3(-d.z, 0, d.x) * (1.0 if i == 0 else -1.0)
			var last: Vector3 = Vector3(o.x + d.x * 9.0, 0, o.z + d.z * 9.0)
			g.append(await dummy(last + side * 3.0 + d * 1.0))
			groups.append(g)
	await frames(150)
	ok(helper.Shots - shots0 == 1 and helper.Launched - l0 == 2, "«при выстреле» 1 раз, снарядов 2: вторая не раздваивается")
	ok(helper.ProjPierce.size() == 2 and helper.ProjPierce[0] == 2 and helper.ProjPierce[1] == 2 and helper.ProjRicochet[0] == 1 and helper.ProjRicochet[1] == 1, "обе стрелы: пробивание 2, рикошет 1")
	ok(helper.ProjHits.size() == 2 and helper.ProjHits[0] == 4 and helper.ProjHits[1] == 4, "обе стрелы по 4 попадания: %s" % [helper.ProjHits])
	if groups.size() == 2:
		# Рикошет выбирает ближайшего ещё не задетого этой стрелой: третьего в ряду соседней стрелы.
		var dm: float = edmg(groups[0][0])
		var de: float = edmg(groups[1][0])
		var g0: Array = groups[0]
		var g1: Array = groups[1]
		ok(dm > 0 and near(edmg(g0[1]), dm, 0.01) and de > 0 and near(edmg(g1[1]), de, 0.01) and de < dm, "обычная %.2f и вторая %.2f (60%%): первые два в ряду насквозь" % [dm, de])
		ok(near(edmg(g0[2]), dm + de, 0.01) and near(edmg(g1[2]), dm + de, 0.01), "третьи в рядах: своя стрела насквозь + рикошет соседней (%.2f = %.2f + %.2f)" % [edmg(g0[2]), dm, de])
		ok(edmg(g0[3]) == 0.0 and edmg(g1[3]) == 0.0, "боковые дальше третьего соседнего ряда — не задеты (рикошет в ближайшего)")
		print("     урон: ", g0.map(func(e): return edmg(e)), " / ", g1.map(func(e): return edmg(e)), " цели ", helper.ProjTargets)
	await shot("b2_split_pierce_ricochet")

# ---------------------------------------------------------------------------------------------
func sec_area() -> void:
	print("== Увеличенная площадь")
	await load_scene()
	park_targets()
	hero.global_position = Vector3.ZERO
	ok(scene.CycleWeapon() == "staff", "посох (наводящийся) в руках")
	await frames(2)
	target("A").global_position = Vector3(0, 0, -6)
	await frames(2)
	await fire_and_wait(Vector3(0, 1, -6), 120)
	var d0 := tdmg("A")
	ok(d0 > 0, "без способности: снаряд %.2f" % d0)
	ok(scene.TakeAbility("magic_area"), "взята 1 раз")
	restore_targets()
	target("B").global_position = Vector3(0.7, 0, -6.5)
	await frames(2)
	var bursts0: float = helper.Number(ab, "magic_area", "BurstCount")
	await fire_and_wait(Vector3(0, 1, -6), 120)
	var hit_a := tdmg("A") > tdmg("B")
	var first := "A" if hit_a else "B"
	var second := "B" if hit_a else "A"
	ok(helper.Number(ab, "magic_area", "BurstCount") == bursts0 + 1, "взрыв при попадании")
	ok(tdmg(first) > d0 and tdmg(second) > 0 and near(tdmg(first) - tdmg(second), d0, 0.05), "цель %s: %.2f = снаряд %.2f + взрыв; соседняя %s задета взрывом %.2f" % [first, tdmg(first), d0, second, tdmg(second)])
	ok(near(tdmg(second), d0 * 0.5, 0.6), "взрыв ≈ половина снаряда (%.2f против %.2f)" % [tdmg(second), d0 * 0.5])
	ok(near(helper.Number(ab, "magic_area", "BurstRadius"), 1.0), "радиус взрыва 1 м")
	ok(take_n("magic_area", 2) and not scene.TakeAbility("magic_area"), "ещё 2, четвёртое отклонено")
	ok(near(helper.Number(ab, "magic_area", "BurstRadius"), 3.0) and near(hero.Weapon.AreaRadiusScale, 1.6), "радиус взрыва 3 м, множитель площади 1,6")
	ok(scene.CycleWeapon() == "meteor_staff", "посох метеоров в руках")
	await frames(2)
	ok(near(hero.Weapon.AreaRadiusScale, 1.6) and near(hero.Weapon.AreaRadius, 4.0), "новый посох получил множитель: 2,5 × 1,6 = %.2f" % hero.Weapon.AreaRadius)
	park_targets()
	target("A").global_position = Vector3(0, 0, -6)
	target("B").global_position = Vector3(3.6, 0, -6)
	await frames(2)
	var st0: int = helper.Strikes
	await ready_attack(Vector3(0, 0, -6))
	await wait_until(func(): return helper.Strikes > st0, 120)
	ok(near(helper.LastStrikeRadius, 4.0), "поставленный удар радиусом %.2f" % helper.LastStrikeRadius)
	await frames(20)
	await shot("b2_magic_area")
	await frames(60)
	ok(tdmg("A") > 0 and tdmg("B") > 0, "задеты A и B в 3,6 м от центра (без способности радиус 2,5)")
	hero.SwapWeapon()
	await frames(1)
	ok(near(hero.GetWeapon(0).AreaRadiusScale, 1.6), "посох в запасном слоте сохранил множитель")

# ---------------------------------------------------------------------------------------------
func sec_chain() -> void:
	print("== Цепная молния")
	await load_scene()
	park_targets()
	hero.global_position = Vector3.ZERO
	scene.CycleWeapon()
	await frames(2)
	target("A").global_position = Vector3(0, 0, -6)
	target("B").global_position = Vector3(3, 0, -7)
	target("C").global_position = Vector3(6, 0, -8.5)
	target("D").global_position = Vector3(0, 0, -16)
	await frames(2)
	await fire_and_wait(Vector3(0, 1, -6), 120)
	var d0 := tdmg("A")
	ok(d0 > 0 and tdmg("B") == 0 and tdmg("C") == 0, "без способности: только A %.2f" % d0)
	ok(scene.TakeAbility("chain_lightning") and not scene.TakeAbility("chain_lightning"), "цепная молния взята, второе отклонено")
	restore_targets()
	await fire_and_wait(Vector3(0, 1, -6), 1)
	await wait_until(func(): return helper.Number(ab, "chain_lightning", "ChainCount") >= 1, 120)
	await frames(2)
	var bolts: int = helper.BoltCount(scene)
	await shot("b2_chain_lightning")
	await frames(60)
	ok(helper.Number(ab, "chain_lightning", "ChainCount") == 1 and helper.Number(ab, "chain_lightning", "JumpCount") == 2, "одна цепь, два перескока")
	ok(near(tdmg("A"), d0) and near(tdmg("B"), d0 * 0.5, 0.01) and near(tdmg("C"), d0 * 0.5, 0.01) and tdmg("D") == 0, "A %.2f, B %.2f, C %.2f (половина), D не задета" % [tdmg("A"), tdmg("B"), tdmg("C")])
	ok(bolts == 2, "видно две линии молнии (%d)" % bolts)
	ok(helper.BoltCount(scene) == 0, "линии исчезли")
	restore_targets()
	target("C").global_position = Vector3(30, 0, 40)
	await frames(2)
	var j0: float = helper.Number(ab, "chain_lightning", "JumpCount")
	await fire_and_wait(Vector3(0, 1, -6), 120)
	ok(helper.Number(ab, "chain_lightning", "JumpCount") == j0 + 1 and near(tdmg("A"), d0) and near(tdmg("B"), d0 * 0.5, 0.01), "две цели: один перескок, на A не возвращается (A %.2f)" % tdmg("A"))
	ok(scene.TakeAbility("fireball") and scene.TakeAbility("ice_wave"), "огненный шар и ледяная волна взяты")
	var c0: float = helper.Number(ab, "chain_lightning", "ChainCount")
	restore_targets()
	target("C").global_position = Vector3(6, 0, -8.5)
	await frames(2)
	hero.AimAtWorldPoint(target("A").global_position + Vector3(0, 1, 0))
	hero.Mana.Refill()
	ok(ab.TryUseSlot(0), "огненный шар")
	await frames(90)
	target("D").global_position = Vector3(0, 0, -3)
	hero.Mana.Refill()
	await frames(1)
	hero.AimAtWorldPoint(Vector3(0, 1, -3))
	ok(ab.TryUseSlot(1), "ледяная волна")
	await frames(60)
	ok(tdmg("A") > 0 and tdmg("D") > 0 and helper.Number(ab, "chain_lightning", "ChainCount") == c0, "урон способностей прошёл (A %.2f, D %.2f), цепей не прибавилось" % [tdmg("A"), tdmg("D")])
	park_targets()
	target("A").global_position = Vector3(0, 0, -14)
	target("B").global_position = Vector3(3, 0, -14)
	await frames(30)
	c0 = helper.Number(ab, "chain_lightning", "ChainCount")
	var l0: int = helper.Launched
	await ready_attack(Vector3(0, 1, -14))
	await wait_until(func(): return helper.Launched > l0, 60)
	hero.SwapWeapon()
	await frames(150)
	ok(hero.Weapon.Def.Id == "sword" and tdmg("A") > 0 and tdmg("B") == 0 and helper.Number(ab, "chain_lightning", "ChainCount") == c0, "посох сменён до попадания: урон есть, цепи нет")
	hero.SwapWeapon()
	await frames(2)
	ok(scene.CycleWeapon() == "meteor_staff", "посох метеоров")
	await frames(2)
	park_targets()
	target("A").global_position = Vector3(0, 0, -6)
	target("B").global_position = Vector3(0.6, 0, -6.6)
	target("C").global_position = Vector3(4.2, 0, -7)
	target("D").global_position = Vector3(0, 0, -16)
	await frames(2)
	c0 = helper.Number(ab, "chain_lightning", "ChainCount")
	j0 = helper.Number(ab, "chain_lightning", "JumpCount")
	await ready_attack(Vector3(0, 0, -6))
	await frames(100)
	var first := maxf(tdmg("A"), tdmg("B"))
	ok(tdmg("A") > 0 and tdmg("B") > 0, "удар задел A и B (%.2f, %.2f)" % [tdmg("A"), tdmg("B")])
	ok(helper.Number(ab, "chain_lightning", "ChainCount") == c0 + 1 and helper.Number(ab, "chain_lightning", "JumpCount") == j0 + 1, "одна цепь на удар, один перескок (в C, мимо круга)")
	ok(near(tdmg("C"), first * 0.5, 0.01) and tdmg("D") == 0, "C %.2f = половина %.2f, D не задета" % [tdmg("C"), first])

# ---------------------------------------------------------------------------------------------
func sec_reset() -> void:
	print("== Сброс при перезагрузке сцены")
	await load_scene()
	scene.CycleWeapon()
	for id in NEW_IDS:
		take_n(id, def(id).MaxTakes)
	ok(NEW_IDS.all(func(i): return ab.TimesTaken(i) == def(i).MaxTakes), "все 7 взяты до предела")
	hero.SwapWeapon()
	await frames(1)
	ok(near(hero.Weapon.ArcScale, 1.75), "до перезагрузки меч ×1,75")
	await load_scene()
	var all_zero := NEW_IDS.all(func(i): return ab.TimesTaken(i) == 0 and helper.EffectType(ab, i) == "")
	hero.SwapWeapon()
	await frames(1)
	ok(all_zero and hero.Weapon.ArcScale == 1.0 and hero.Weapon.RangeScale == 1.0, "после перезагрузки взятий 0, меч ×1")
