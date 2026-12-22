extends SceneTree
# Проверки шага 7 на песочнице врагов без окна: цель мертва/удалена, смерть врага в каждом состояния, толпа.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s <этот файл>

var fails := 0
var checks := 0
var sandbox: Node3D
var target: Node3D
var hits := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if not cond:
		fails += 1
	print(("PASS " if cond else "FAIL ") + msg)

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func _initialize() -> void:
	run.call_deferred()

func make(count := 0, respawn := false) -> void:
	sandbox = load("res://features/enemies/enemy_sandbox.tscn").instantiate()
	sandbox.set("_respawnOnDeath", respawn)
	if count > 0:
		sandbox.set("_startCount", count)
	root.add_child(sandbox)
	target = sandbox.get_node("Target")
	hits = 0
	for e in enemies():
		e.Hitbox.HitLanded.connect(func(_h, _d, _c): hits += 1)

func teardown() -> void:
	sandbox.queue_free()
	await frames(3)

func enemies() -> Array:
	var res := []
	for c in sandbox.get_children():
		if c is CharacterBody3D and c.has_method("Setup"):
			res.append(c)
	return res

func alive() -> Array:
	return enemies().filter(func(e): return is_instance_valid(e) and not e.IsDead)

func state_of(e) -> String:
	var st = e.StateMachine.Current
	return str(st.name) if st != null else "-"

func phase_of(e) -> int:
	var st = e.StateMachine.Current
	if st != null and str(st.name) == "MeleeAttack":
		return st.Phase
	return -1

func find_in(pred: Callable, limit: int):
	for i in limit:
		for e in alive():
			if pred.call(e):
				return e
		await physics_frame
	return null

func all_idle() -> bool:
	for e in alive():
		if state_of(e) != "Idle":
			return false
	return true

func any_hitbox_on() -> bool:
	for e in alive():
		if e.Hitbox.monitoring:
			return true
	return false

func run() -> void:
	# ---------- 1. Цель умерла посреди замаха ----------
	print("== цель умерла посреди замаха")
	await make()
	var hp = target.get_node("HealthComponent")
	var w = await find_in(func(e): return phase_of(e) == 0, 1800)
	ok(w != null, "враг в замахе (Windup) дождался")
	hp.TakeDamage(1e9)
	ok(hp.IsDead, "цель мертва")
	ok(all_idle(), "в том же кадре все враги в Idle: " + str(alive().map(func(e): return state_of(e))))
	var hits_at_death := hits
	var attacked := false
	var on := false
	var moving := 0.0
	for i in 180:
		await physics_frame
		for e in alive():
			if state_of(e) != "Idle":
				attacked = true
			if e.Hitbox.monitoring:
				on = true
			moving = max(moving, Vector2(e.velocity.x, e.velocity.z).length())
	ok(not attacked and not on, "3 с после смерти цели: ни одного выхода из Idle, ни одной включённой зоны атаки")
	ok(hits == hits_at_death, "урона по мёртвой цели нет (попаданий после смерти %d)" % (hits - hits_at_death))
	ok(moving < 0.01, "враги стоят (наибольшая скорость %.3f)" % moving)
	# Цель ожила: враги снова идут и бьют.
	hp.Restore()
	var chased: bool = await wait_until(func(): return alive().any(func(e): return state_of(e) == "Chase" or state_of(e) == "MeleeAttack"), 30)
	ok(chased, "после Restore враги вышли из Idle")
	var hits_before := hits
	await wait_until(func(): return hits > hits_before, 600)
	ok(hits > hits_before, "после Restore враги снова попадают (%d)" % (hits - hits_before))
	await teardown()

	# ---------- 2. Цель умерла в активной фазе ----------
	print("== цель умерла в активной фазе удара")
	await make()
	hp = target.get_node("HealthComponent")
	var a = await find_in(func(e): return phase_of(e) == 1, 1800)
	ok(a != null, "враг в активной фазе (Active) дождался")
	hp.TakeDamage(1e9)
	ok(state_of(a) == "Idle", "враг из активной фазы сразу в Idle")
	hits_at_death = hits
	await frames(3)
	ok(not a.Hitbox.monitoring, "зона атаки выключена")
	await frames(120)
	ok(hits == hits_at_death and all_idle(), "2 с: урона нет, все в Idle")
	await teardown()

	# ---------- 3. Цель удалена посреди замаха ----------
	print("== цель удалена посреди замаха")
	await make()
	w = await find_in(func(e): return phase_of(e) == 0, 1800)
	ok(w != null, "враг в замахе дождался")
	target.queue_free()
	await physics_frame
	await physics_frame
	ok(not is_instance_valid(target), "цель удалена")
	ok(all_idle(), "через кадр все враги в Idle: " + str(alive().map(func(e): return state_of(e))))
	attacked = false
	on = false
	for i in 120:
		await physics_frame
		for e in alive():
			if state_of(e) != "Idle":
				attacked = true
			if e.Hitbox.monitoring:
				on = true
	ok(not attacked and not on, "2 с после удаления цели: все в Idle, зоны атаки выключены")
	# Попадание по врагу без цели: оглушение и обратно в покой без ошибок.
	var e0 = alive()[0]
	e0.get("_hurtbox").TakeHit(1.0, e0.global_position + Vector3(1, 0, 0))
	ok(state_of(e0) == "HitStun", "попадание без цели: HitStun")
	await frames(30)
	ok(state_of(e0) == "Idle", "после оглушения без цели: Idle")
	await teardown()

	# ---------- 4. Смерть врага в каждом состоянии ----------
	print("== смерть врага в каждом состоянии")
	var cases := {
		"Idle": func(e): return state_of(e) == "Idle",
		"Chase": func(e): return state_of(e) == "Chase",
		"Windup": func(e): return phase_of(e) == 0,
		"Active": func(e): return phase_of(e) == 1,
		"Recovery": func(e): return phase_of(e) == 2,
		"HitStun": func(e): return state_of(e) == "HitStun",
	}
	for name in cases.keys():
		await make()
		var victim
		if name == "HitStun":
			victim = await find_in(func(e): return state_of(e) == "Chase", 600)
			victim.get("_hurtbox").TakeHit(1.0, target.global_position)
			await physics_frame
		else:
			victim = await find_in(cases[name], 1800)
		ok(victim != null and cases[name].call(victim), "%s: враг в состоянии дождался" % name)
		if victim == null:
			await teardown()
			continue
		var died: Array = [false]
		victim.Died.connect(func(): died[0] = true)
		var ref: WeakRef = weakref(victim)
		victim.get("_hurtbox").TakeHit(1e6, target.global_position)
		ok(died[0] and state_of(victim) == "Dead" and not victim.is_in_group("enemies"), "%s: Died, состояние Dead, вышел из группы" % name)
		await frames(3)
		ok(is_instance_valid(victim) and not victim.Hitbox.monitoring, "%s: зона атаки трупа выключена" % name)
		var freed: bool = await wait_until(func(): return ref.get_ref() == null, 300)
		ok(freed, "%s: узел удалён после клипа смерти" % name)
		await teardown()

	# ---------- 5. Двадцать врагов ----------
	print("== двадцать врагов")
	await make(20)
	ok(enemies().size() == 20, "врагов создано: %d" % enemies().size())
	hp = target.get_node("HealthComponent")
	await frames(60 * 20)
	var near := 0
	for e in alive():
		if Vector2(e.global_position.x - target.global_position.x, e.global_position.z - target.global_position.z).length() < 4.0:
			near += 1
	ok(near >= 10, "через 20 с у мишени (ближе 4 м) %d из 20" % near)
	ok(hits > 20 and is_equal_approx(hp.MaxHealth - hp.Current, hits * 10.0), "попаданий %d, потеряно %.0f HP" % [hits, hp.MaxHealth - hp.Current])
	for e in alive():
		e.Health.TakeDamage(1e6)
	var all_freed: bool = await wait_until(func(): return enemies().is_empty(), 600)
	ok(all_freed, "все двадцать убиты и удалены")
	await teardown()

	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
