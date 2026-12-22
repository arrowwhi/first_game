extends SceneTree

# Шаг 8, пачка 1: три новые применяемые, замедление, усиления применяемых — в ability_test.tscn.
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const SCENE := "res://features/dev_tools/ability_test.tscn"
var failures := 0
var checks := 0
var shots_dir := ""
var keep: Array = []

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

func near(a: float, b: float, eps := 1e-3) -> bool:
	return abs(a - b) <= eps

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> int:
	for i in limit:
		if cond.call():
			return i
		await physics_frame
	return limit if not cond.call() else limit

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
var helper: Node
var hud: Node

func def(id: String) -> Resource:
	return load("res://data/abilities/%s.tres" % id)

func target(letter: String) -> Node:
	return scene.get_node("Target" + letter)

func thp(letter: String) -> float:
	return target(letter).get_node("HealthComponent").Current

func restore_targets() -> void:
	for l in ["A", "B", "C", "D"]:
		target(l).get_node("HealthComponent").Restore()

func load_scene() -> void:
	change_scene_to_file(SCENE)
	await frames(6)
	scene = current_scene
	hero = scene.get_node("Hero")
	ab = scene.get_node("Abilities")
	hud = scene.get_node("HudRoot")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	# Без критов: урон повторяем, отношения урона проверяются точно.
	helper.AddFlat(hero.Stats, 17, -10.0)

# Узлы со скриптом script_file среди детей (имена у повторов движок делает вида @AreaStrike@12, поэтому по скрипту).
func strikes_under(node: Node, script_file: String) -> int:
	var n := 0
	for c in node.get_children():
		var sc = c.get_script()
		if sc != null and sc.resource_path.get_file() == script_file and not c.is_queued_for_deletion():
			n += 1
	return n

func cost_label(slot: String) -> String:
	return hud.find_child("AbilitySlotsBar", true, false).get_node(slot + "/CostLabel").text

func take_n(id: String, n: int) -> bool:
	var all := true
	for i in n:
		all = all and ab.CanTake(id) and scene.TakeAbility(id)
	return all

# Числовое усиление: 3 взятия, итог параметра база×(1+3p), четвёртое отклонено.
func check_numeric(id: String, active: String, prop: String, base: float) -> void:
	var d := def(id)
	ok(d.get_script().resource_path.ends_with("ActiveUpgradeDef.cs") and d.Kind == 3 and d.Upgrades == active and d.MaxTakes == 3, "%s: ActiveUpgradeDef → %s, предел 3" % [id, active])
	for k in range(1, 4):
		ok(scene.TakeAbility(id), "%s: взято %d" % [id, k])
		var exp: float = base * max(1.0 + d.PercentPerTake * k, 0.2)
		if prop == "ManaCost":
			exp = ceil(exp - 0.001) # цена округляется вверх до целого (ревью PR #64)
		ok(near(helper.Number(ab, active, prop), exp), "  %s.%s = %.4f (ожидалось %.4f)" % [active, prop, helper.Number(ab, active, prop), exp])
		if id == "heal_mana" and k == 1:
			heal_cost_after_one = helper.Number(ab, active, prop)
	ok(not ab.CanTake(id) and not scene.TakeAbility(id) and ab.TimesTaken(id) == 3, "%s: четвёртое взятие отклонено" % id)
	ok(helper.EffectType(ab, id) == "ActiveUpgradeEffect" and helper.EffectAttached(ab, id), "%s: эффект ActiveUpgradeEffect подключён" % id)

func use_ready(slot: int) -> bool:
	await wait_until(func(): return ab.GetCooldownLeft(slot) == 0.0, 900)
	hero.Mana.Refill()
	return ab.TryUseSlot(slot)

var hits_a := 0
var heal_cost_after_one := -1.0

func run() -> void:
	root.size = Vector2i(1152, 648)
	await load_scene()

	print("== Набор")
	var pool = load("res://data/abilities/ability_pool.tres")
	var ids := []
	for d in pool.Abilities:
		ids.append(d.Id)
	ok(ids.size() == 36 and ids.slice(0, 10) == ["fireball", "crit_chance", "split_arrow", "attack_speed", "max_health", "move_speed", "armor", "mana_regen", "heal_on_kill", "extra_life"], "36 способностей, первые 10 прежние: %s" % [ids])
	var actives := []
	var per_active := {}
	for d in pool.Abilities:
		ok(d.Id == d.resource_path.get_file().get_basename(), "%s: Id = имя файла" % d.Id)
		if d.Kind == 2:
			actives.append(d.Id)
			ok(d.Weapon == 0 and d.MaxTakes == 1, "%s: применяемая общая, предел 1" % d.Id)
		if d.Kind == 3:
			per_active[d.Upgrades] = per_active.get(d.Upgrades, []) + [d.Id]
			ok(d.Weight == 1.0 and (d.MaxTakes == 3 or d.MaxTakes == 1), "%s: вес 1, предел %d" % [d.Id, d.MaxTakes])
	ok(actives == ["fireball", "whirlwind", "heal", "ice_wave"], "применяемые: %s" % [actives])
	for a in actives:
		var ups: Array = per_active.get(a, [])
		var mech := ups.filter(func(u): return def(u).MaxTakes == 1)
		ok(ups.size() == 4 and mech.size() == 1, "%s: усилений %d (механических %d): %s" % [a, ups.size(), mech.size(), ups])

	print("== Усиления без своей применяемой")
	ok(not ab.CanTake("whirlwind_damage") and not scene.TakeAbility("whirlwind_damage") and ab.TimesTaken("whirlwind_damage") == 0, "whirlwind_damage без вихря: Take отклонён")
	ok(not scene.TakeAbility("whirlwind_double_spin") and not scene.TakeAbility("fireball_burning_ground"), "механические без применяемой отклонены")
	var seen_up := false
	for i in 40:
		for id in helper.RegularOfferIds(ab):
			seen_up = seen_up or def(id).Kind == 3
	ok(not seen_up, "в 40 обычных предложениях без применяемых нет усилений")
	var act_offer = helper.ActiveOfferIds(ab)
	ok(act_offer.size() == 3, "выбор применяемой: 3 варианта из 4: %s" % [act_offer])

	print("== Вихрь клинков")
	ok(scene.TakeAbility("whirlwind") and ab.GetSlotDef(0).Id == "whirlwind", "вихрь в Q")
	ok(helper.EffectType(ab, "whirlwind") == "WhirlwindEffect" and helper.EffectAttached(ab, "whirlwind"), "эффект WhirlwindEffect подключён")
	hero.global_position = Vector3(1, 0, -6)
	await frames(3)
	restore_targets()
	hero.Mana.Refill()
	var m0: float = hero.Mana.Current
	ok(ab.TryUseSlot(0), "Q: вихрь применён")
	ok(near(m0 - hero.Mana.Current, 15.0, 0.01) and near(ab.GetCooldownLeft(0), 3.5), "мана −%.2f, перезарядка %.2f" % [m0 - hero.Mana.Current, ab.GetCooldownLeft(0)])
	ok(strikes_under(hero, "AreaStrike.cs") == 1, "удар — дочерний узел героя")
	await shot("b1_whirlwind")
	await frames(10)
	var dA: float = 1000.0 - thp("A")
	var dB: float = 1000.0 - thp("B")
	ok(dA > 0.0 and dB > 0.0 and thp("C") == 1000.0 and thp("D") == 1000.0, "в круге A −%.2f, B −%.2f; вне круга C %.0f, D %.0f" % [dA, dB, thp("C"), thp("D")])
	m0 = hero.Mana.Current
	ok(not ab.TryUseSlot(0) and hero.Mana.Current == m0, "в перезарядке не применяется, мана не тратится")
	await wait_until(func(): return ab.GetCooldownLeft(0) == 0.0, 400)
	hero.Mana.TrySpend(hero.Mana.Current - 5.0)
	m0 = hero.Mana.Current
	ok(not ab.HasManaFor(0) and not ab.TryUseSlot(0) and hero.Mana.Current == m0 and ab.GetCooldownLeft(0) == 0.0, "маны %.1f < 15: не применяется, ничего не тратится" % m0)
	await frames(2)
	ok(hud.find_child("AbilitySlotsBar", true, false).ShowsNoMana(0), "HUD: признак «не хватает маны» на Q")

	print("== Усиления вихря")
	check_numeric("whirlwind_damage", "whirlwind", "Damage", 25.0)
	check_numeric("whirlwind_area", "whirlwind", "Radius", 3.0)
	check_numeric("whirlwind_cooldown", "whirlwind", "Cooldown", 3.5)
	ok(near(helper.ManaCost(ab, "whirlwind"), 15.0), "цена вихря без изменений: %.2f" % helper.ManaCost(ab, "whirlwind"))
	restore_targets()
	ok(await use_ready(0), "вихрь с усилениями применён")
	ok(near(ab.GetCooldownLeft(0), 2.45, 0.002), "перезарядка с усилениями %.3f (3,5 × 0,7)" % ab.GetCooldownLeft(0))
	await frames(10)
	var dA3: float = 1000.0 - thp("A")
	ok(near(dA3 / dA, 1.45, 0.01), "урон по A %.2f → %.2f, отношение %.3f (ожидалось 1,45)" % [dA, dA3, dA3 / dA])
	ok(thp("C") < 1000.0 and thp("D") == 1000.0, "радиус 4,35: C задета (%.0f), D нет" % thp("C"))

	print("== Двойной оборот")
	var ds := def("whirlwind_double_spin")
	ok(ds.get_script().resource_path.ends_with("DoubleSpinDef.cs") and ds.MaxTakes == 1 and ds.Upgrades == "whirlwind", "DoubleSpinDef, предел 1")
	ok(scene.TakeAbility("whirlwind_double_spin") and not scene.TakeAbility("whirlwind_double_spin"), "взят один раз, второе взятие отклонено")
	ok(helper.EffectType(ab, "whirlwind_double_spin") == "DoubleSpinEffect" and helper.EffectAttached(ab, "whirlwind_double_spin"), "эффект DoubleSpinEffect подключён")
	restore_targets()
	target("A").get_node("HurtboxComponent").connect("HitTaken", func(_d, _s): hits_a += 1)
	hits_a = 0
	ok(await use_ready(0), "вихрь применён")
	ok(strikes_under(hero, "AreaStrike.cs") == 2, "два удара у героя: сразу и с задержкой")
	await frames(10)
	ok(hits_a == 1, "через 10 кадров один удар по A (%d)" % hits_a)
	await frames(25)
	ok(hits_a == 2, "через 0,35 с второй удар по A (%d)" % hits_a)

	print("== Отключение и подключение эффектов")
	ok(helper.UpgradeEntries(ab, "whirlwind") == 9 and near(helper.Factor(ab, "whirlwind", 1), 1.45), "в мешке вихря 9 долей, сила ×%.2f" % helper.Factor(ab, "whirlwind", 1))
	scene.remove_child(ab)
	ok(helper.UpgradeEntries(ab, "whirlwind") == 0 and near(helper.Factor(ab, "whirlwind", 1), 1.0) and not helper.EffectAttached(ab, "whirlwind_double_spin"), "вне дерева: долей 0, множитель 1, двойной оборот отключён")
	scene.add_child(ab)
	ok(helper.UpgradeEntries(ab, "whirlwind") == 9 and near(helper.Factor(ab, "whirlwind", 3), 0.7) and helper.EffectAttached(ab, "whirlwind_double_spin"), "снова в дереве: 9 долей, перезарядка ×%.2f" % helper.Factor(ab, "whirlwind", 3))

	print("== Лечение")
	ok(scene.TakeAbility("heal") and ab.GetSlotDef(1).Id == "heal", "лечение в E")
	ok(helper.EffectType(ab, "heal") == "HealEffect", "эффект HealEffect")
	hero.Health.Restore()
	hero.Mana.Refill()
	m0 = hero.Mana.Current
	ok(not ab.TryUseSlot(1) and hero.Mana.Current == m0 and ab.GetCooldownLeft(1) == 0.0, "полное здоровье: не срабатывает, мана и перезарядка не тратятся")
	var mx: float = hero.Health.MaxHealth
	hero.Health.TakeDamage(50.0)
	ok(ab.TryUseSlot(1), "после 50 урона лечение применено")
	ok(near(hero.Health.Current, mx - 15.0) and near(m0 - hero.Mana.Current, 25.0, 0.01) and near(ab.GetCooldownLeft(1), 8.0), "HP %.1f / %.0f (+35), мана −%.2f, перезарядка %.2f" % [hero.Health.Current, mx, m0 - hero.Mana.Current, ab.GetCooldownLeft(1)])
	ok(strikes_under(hero, "HealFlash.cs") == 1, "вспышка лечения у героя")
	await shot("b1_heal")
	hero.Health.TakeDamage(10.0)
	ok(await use_ready(1), "лечение при −10")
	ok(hero.Health.Current == mx, "не выше максимума: HP %.1f / %.0f" % [hero.Health.Current, mx])

	print("== Усиления лечения")
	check_numeric("heal_power", "heal", "Amount", 35.0)
	check_numeric("heal_mana", "heal", "ManaCost", 25.0)
	ok(heal_cost_after_one == 22.0, "цена лечения после 1 взятия: %.2f (25 × 0,85 = 21,25 → 22)" % heal_cost_after_one)
	check_numeric("heal_cooldown", "heal", "Cooldown", 8.0)
	await frames(2)
	ok(near(ab.GetManaCost(1), 14.0) and cost_label("SlotE") == "14 маны", "после 3 взятий цена E %.2f, HUD «%s» (13,75 → 14)" % [ab.GetManaCost(1), cost_label("SlotE")])
	# Согласованность проверки и показа: маны 13,9 — не хватает, 14 — хватает.
	await wait_until(func(): return ab.GetCooldownLeft(1) == 0.0, 900)
	hero.Mana.Refill()
	hero.Mana.TrySpend(hero.Mana.Current - 13.9)
	ok(not ab.HasManaFor(1), "маны %.2f < 14: не хватает" % hero.Mana.Current)
	hero.Mana.Refill()
	hero.Mana.TrySpend(hero.Mana.Current - 14.0)
	ok(ab.HasManaFor(1), "маны %.2f = 14: хватает" % hero.Mana.Current)
	hero.Mana.Refill()
	ok(scene.TakeAbility("heal_protective_flash") and not scene.TakeAbility("heal_protective_flash"), "защитная вспышка: взята один раз")
	ok(helper.EffectType(ab, "heal_protective_flash") == "ProtectiveFlashEffect", "эффект ProtectiveFlashEffect")
	hero.Health.TakeDamage(60.0)
	ok(await use_ready(1), "лечение применено")
	ok(near(ab.GetCooldownLeft(1), 5.6, 0.002), "перезарядка %.3f (8 × 0,7)" % ab.GetCooldownLeft(1))
	ok(near(hero.Health.Current, mx - 4.0) and hero.Health.IsInvulnerable and near(hero.Health.InvulnerableTimeLeft, 1.5, 0.02), "HP %.1f (+56), неуязвим %.2f с" % [hero.Health.Current, hero.Health.InvulnerableTimeLeft])
	var hp_inv: float = hero.Health.Current
	hero.Health.TakeDamage(20.0)
	ok(hero.Health.Current == hp_inv, "урон в неуязвимости не прошёл")
	await frames(95)
	ok(not hero.Health.IsInvulnerable, "неуязвимость кончилась")

	print("== Обе применяемые взяты")
	ok(not ab.CanTake("fireball") and not scene.TakeAbility("ice_wave") and helper.ActiveOfferIds(ab).is_empty(), "третью применяемую не взять, выбор применяемой пуст")
	var foreign := false
	for i in 50:
		for id in helper.RegularOfferIds(ab):
			var d := def(id)
			foreign = foreign or (d.Kind == 3 and not (d.Upgrades in ["whirlwind", "heal"]))
	ok(not foreign, "в 50 обычных предложениях нет усилений чужих применяемых")
	ok(not scene.DealLethalDamage() and hero.IsDead, "герой убит")
	hero.Mana.Refill()
	await frames(500)
	ok(not ab.TryUseSlot(0) and not ab.TryUseSlot(1), "мёртвый герой не применяет")

	# ---------- Вторая пара: огненный шар и ледяная волна ----------
	await load_scene()
	print("== Новая сцена: ничего не взято")
	var sum := 0
	for id in ids:
		sum += ab.TimesTaken(id)
	ok(sum == 0 and helper.EffectType(ab, "whirlwind") == "" and ab.GetSlotDef(0) == null, "способностей, эффектов и слотов нет")
	ok(scene.TakeAbility("fireball") and scene.TakeAbility("ice_wave") and ab.GetSlotDef(1).Id == "ice_wave", "огненный шар в Q, ледяная волна в E")
	hero.global_position = Vector3(0, 0, 2)
	hero.Health.InvulnerableFor(1000.0)
	await frames(3)

	print("== Ледяная волна и замедление")
	var e1 = scene.SpawnEnemy(Vector3(0, 0, -2))
	var e2 = scene.SpawnEnemy(Vector3(9, 0, 9))
	await frames(10)
	var base1: float = e1.MoveSpeed
	var base2: float = e2.MoveSpeed
	ok(base1 > 0.0 and base2 > 0.0, "скорость врагов %.2f, %.2f" % [base1, base2])
	restore_targets()
	var e1hp: float = e1.Health.Current
	var e2hp: float = e2.Health.Current
	hero.Mana.Refill()
	m0 = hero.Mana.Current
	hero.AimAtWorldPoint(Vector3(0, 0, -10))
	ok(ab.TryUseSlot(1), "E: волна применена")
	ok(near(m0 - hero.Mana.Current, 25.0, 0.01) and near(ab.GetCooldownLeft(1), 6.0), "мана −%.2f, перезарядка %.2f" % [m0 - hero.Mana.Current, ab.GetCooldownLeft(1)])
	await shot("b1_ice_wave")
	await frames(5)
	ok(e1.Health.Current < e1hp and e2.Health.Current == e2hp and thp("A") == 1000.0, "урон: e1 −%.2f (в круге), e2 и мишень A не задеты" % (e1hp - e1.Health.Current))
	ok(near(e1.MoveSpeed, base1 * 0.5) and near(e2.MoveSpeed, base2), "скорость e1 %.2f → %.2f, e2 %.2f без изменений" % [base1, e1.MoveSpeed, e2.MoveSpeed])
	var info = helper.SlowInfo(e1.Stats)
	ok(helper.SlowCount(e1.Stats) == 1 and near(info[0], -0.5) and info[1] > 2.8 and info[1] <= 3.0, "SlowStatus на e1: доля %.2f, осталось %.2f с" % [info[0], info[1]])
	await frames(25)
	info = helper.SlowInfo(e1.Stats)
	var left_before: float = info[1]
	hero.AimAtWorldPoint(e1.global_position)
	ok(helper.ActivateDirect(ab, "ice_wave"), "повторная волна (напрямую, мимо перезарядки)")
	await frames(3)
	info = helper.SlowInfo(e1.Stats)
	ok(helper.SlowCount(e1.Stats) == 1 and near(info[0], -0.5) and info[1] > 2.9 and left_before < 2.6, "повторное наложение обновило: было %.2f с, стало %.2f, доля %.2f (не сложилась)" % [left_before, info[1], info[0]])
	ok(near(e1.MoveSpeed, base1 * 0.5), "скорость e1 по-прежнему %.2f" % e1.MoveSpeed)
	var f := await wait_until(func(): return helper.SlowCount(e1.Stats) == 0, 400)
	ok(f >= 170 and f <= 182, "замедление снялось через %d кадров (~3 с)" % f)
	ok(near(e1.MoveSpeed, base1), "скорость e1 вернулась: %.2f" % e1.MoveSpeed)

	print("== Усиления ледяной волны")
	check_numeric("ice_wave_damage", "ice_wave", "Damage", 12.0)
	check_numeric("ice_wave_area", "ice_wave", "Radius", 3.5)
	check_numeric("ice_wave_duration", "ice_wave", "SlowDuration", 3.0)

	print("== Заморозка")
	var fz := def("ice_wave_freeze")
	ok(fz.get_script().resource_path.ends_with("FreezeDef.cs") and fz.MaxTakes == 1, "FreezeDef, предел 1")
	ok(scene.TakeAbility("ice_wave_freeze") and not scene.TakeAbility("ice_wave_freeze"), "взята один раз")
	ok(helper.EffectType(ab, "ice_wave_freeze") == "FreezeEffect", "эффект FreezeEffect")
	await wait_until(func(): return ab.GetCooldownLeft(1) == 0.0, 400)
	hero.Mana.Refill()
	hero.AimAtWorldPoint(e1.global_position)
	ok(ab.TryUseSlot(1), "волна с заморозкой")
	await frames(3)
	info = helper.SlowInfo(e1.Stats)
	ok(e1.MoveSpeed == 0.0 and helper.SlowCount(e1.Stats) == 2 and near(info[0], -1.0), "заморожен: скорость %.2f, замедлений %d, сумма долей %.2f" % [e1.MoveSpeed, helper.SlowCount(e1.Stats), info[0]])
	await frames(5)
	ok(Vector2(e1.velocity.x, e1.velocity.z).length() < 0.05, "e1 стоит: %.3f" % Vector2(e1.velocity.x, e1.velocity.z).length())
	f = await wait_until(func(): return helper.SlowCount(e1.Stats) == 1, 100)
	ok(f + 8 >= 35 and f + 8 <= 38 and near(e1.MoveSpeed, base1 * 0.5), "через %d кадров (~0,6 с) обычное замедление: %.2f" % [f + 8, e1.MoveSpeed])
	info = helper.SlowInfo(e1.Stats)
	ok(info[1] > 4.5, "обычное замедление с усилением длительности: осталось %.2f с (5,25 − 0,6)" % info[1])

	print("== Смерть замедленного врага")
	var e1_id: int = e1.get_instance_id()
	e1.Health.TakeDamage(1000000.0)
	await wait_until(func(): return not is_instance_id_valid(e1_id), 600)
	ok(not is_instance_id_valid(e1_id), "враг удалён до конца замедления")
	await frames(330)
	ok(true, "таймер замедления пережил врага без ошибок (ошибки ищет прогон в журнале)")

	print("== Замедленный враг идёт медленнее")
	var e3 = scene.SpawnEnemy(Vector3(0, 0, -14))
	await frames(10)
	var base3: float = e3.MoveSpeed
	var e3_id: int = e3.get_instance_id()
	var dist := func(): return e3.global_position.distance_to(hero.global_position) if is_instance_id_valid(e3_id) else 0.0
	await wait_until(func(): return dist.call() < 9.0, 600)
	var v_free := 0.0
	for i in 20:
		await physics_frame
		v_free = max(v_free, Vector2(e3.velocity.x, e3.velocity.z).length())
	ok(near(v_free, base3, 0.1), "до волны e3 бежит %.2f (MoveSpeed %.2f)" % [v_free, base3])
	await wait_until(func(): return dist.call() < 6.0, 600)
	hero.AimAtWorldPoint(e3.global_position)
	ok(helper.ActivateDirect(ab, "ice_wave"), "волна в e3 на %.1f м" % dist.call())
	await frames(30)
	var v_slow := 0.0
	var v_samples := 0
	for i in 30:
		await physics_frame
		if helper.SlowCount(e3.Stats) == 1 and dist.call() > 2.5:
			v_samples += 1
			v_slow = max(v_slow, Vector2(e3.velocity.x, e3.velocity.z).length())
	ok(v_samples > 10 and v_slow > 0.1 and v_slow <= base3 * 0.5 + 0.05, "после оглушения e3 бежит не быстрее %.2f: %.2f (кадров %d)" % [base3 * 0.5, v_slow, v_samples])
	e3.Health.TakeDamage(1000000.0)
	e2.Health.TakeDamage(1000000.0)
	await frames(5)

	print("== Огненный шар: усиления")
	check_numeric("fireball_damage", "fireball", "Damage", 40.0)
	check_numeric("fireball_area", "fireball", "Radius", 2.5)
	check_numeric("fireball_mana", "fireball", "ManaCost", 20.0)
	await frames(2)
	ok(near(ab.GetManaCost(0), 11.0) and cost_label("SlotQ") == "11 маны", "HUD: цена Q «%s» (20 × 0,55)" % cost_label("SlotQ"))

	print("== Горящая земля")
	var bg := def("fireball_burning_ground")
	ok(bg.get_script().resource_path.ends_with("BurningGroundDef.cs") and bg.MaxTakes == 1, "BurningGroundDef, предел 1")
	ok(scene.TakeAbility("fireball_burning_ground") and not scene.TakeAbility("fireball_burning_ground"), "взята один раз")
	ok(helper.EffectType(ab, "fireball_burning_ground") == "BurningGroundEffect", "эффект BurningGroundEffect")
	await frames(60)
	restore_targets()
	hits_a = 0
	target("A").get_node("HurtboxComponent").connect("HitTaken", func(_d, _s): hits_a += 1)
	hero.Mana.Refill()
	m0 = hero.Mana.Current
	hero.AimAtWorldPoint(Vector3(0, 0, -8))
	ok(ab.TryUseSlot(0), "Q: шар в мишень A")
	ok(near(m0 - hero.Mana.Current, 11.0, 0.01), "мана −%.2f" % (m0 - hero.Mana.Current))
	var proj: Node = scene.get_node("Projectiles")
	await wait_until(func(): return hits_a >= 1, 120)
	await frames(1)
	ok(hits_a == 1 and strikes_under(proj, "AreaStrike.cs") == 4, "взрыв по A; ударов по площади в мире: %d (взрыв + 3 горящих)" % strikes_under(proj, "AreaStrike.cs"))
	await shot("b1_burning_ground")
	await frames(110)
	ok(hits_a == 4, "за 1,8 с по A 4 удара (взрыв + 3): %d" % hits_a)
	ok(thp("B") < 1000.0 and thp("D") == 1000.0, "B рядом задета (%.0f), D нет" % thp("B"))

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)
