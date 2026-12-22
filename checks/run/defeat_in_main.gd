extends SceneTree
# Поражение в главной сцене без заморозки врагов: волна 9 (все обычные типы и усиленный воин) и волна 10 (босс и
# призванные). После смерти героя все враги в Idle, новых врагов, снарядов, кругов и призывов нет, никто не идёт.
const SCENE := "res://app/main.tscn"
var failures := 0
var checks := 0
var summons := 0
func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond: print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)
func frames(n: int) -> void:
	for i in n: await physics_frame
# Шаг 8 этап 2: способность «Запас здоровья» пересчитывает максимум здоровья героя, а «Дополнительная жизнь»
# перехватывает смерть. Бот держит героя бессмертным каждый кадр и не берёт дополнительную жизнь.
var keep_hero = null
func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e8:
		keep_hero.Health.SetMaxHealth(1e9)
		keep_hero.Health.Restore()
	return false
func pick_choice(r) -> String:
	for a in r.CurrentChoice:
		if a.Id != "extra_life": return a.Id
	return r.CurrentChoice[0].Id
func _initialize() -> void:
	run.call_deferred()
func on_summon(_a, _b, _c, _d) -> void:
	summons += 1
func on_spawned(e) -> void:
	e.SummonRequested.connect(on_summon)
func finish_choices(rc) -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(pick_choice(rc))
		await frames(1)
func alive(sc) -> Array:
	var r := []
	for e in sc.get_node("Enemies").get_children():
		if not e.IsDead: r.append(e)
	return r
func run() -> void:
	root.size = Vector2i(1152, 648)
	for case_wave in [9, 10, 11]:
		var target_wave: int = min(case_wave, 10)
		change_scene_to_file(SCENE)
		await frames(5)
		var sc = current_scene
		var rc = sc.get_node("Run")
		var hero = sc.get_node("Hero")
		summons = 0
		rc.connect("EnemySpawned", on_spawned)
		hero.Health.SetMaxHealth(1e9)
		keep_hero = hero
		hero.Health.Restore()
		await finish_choices(rc)
		rc.StartNextWave()
		while rc.CurrentWave < target_wave:
			var g := 0
			while rc.State == 1 and g < 60 * 60:
				for e in alive(sc): e.Health.TakeDamage(1e9)
				await frames(1)
				g += 1
			await frames(2)
			await finish_choices(rc)
			rc.StartNextWave()
			await frames(1)
		print("== Поражение на волне %d" % rc.CurrentWave)
		# Враги подходят и бьют 25 с (у босса за это время есть призыв).
		# Случай 11: волна 10, смерть героя в тот момент, когда места призыва подсвечены, а призванных ещё нет.
		if case_wave == 11:
			var sp = rc.get_node("WaveSpawner")
			var waited := 0
			while waited < 60 * 40:
				var alive_summoned := 0
				for e in alive(sc):
					if sp.IsSummoned(e): alive_summoned += 1
				if summons > 0 and sp.SummonedReserved > alive_summoned: break
				for e in alive(sc):
					if not e.Def.IsBoss and not sp.IsSummoned(e): e.Health.TakeDamage(1e9)
				await frames(1)
				waited += 1
			print("  маркеры призыва подсвечены через %.1f с, резерв %d" % [waited / 60.0, sp.SummonedReserved])
		else:
			await frames(60 * 25)
		var states := {}
		for e in alive(sc):
			var k: String = "%s:%s" % [e.Def.Id, e.StateMachine.Current.name]
			states[k] = states.get(k, 0) + 1
		print("  перед смертью героя: ", states)
		var ids := {}
		for e in alive(sc): ids[e.Def.Id] = true
		if target_wave == 9:
			ok(ids.size() >= 5, "живы враги типов: %s" % [ids.keys()])
		else:
			ok(ids.has("skeleton_boss") and summons > 0, "жив босс, призывов было %d" % summons)
		var before := {}
		for n in sc.get_children(): before[n] = true
		var enemies_before: int = sc.get_node("Enemies").get_child_count()
		var summons_before := summons
		keep_hero = null
		hero.Health.TakeDamage(1e12)
		await frames(3)
		ok(rc.State == 4, "State == Lost")
		ok(sc.get_node("Enemies").process_mode == Node.PROCESS_MODE_INHERIT, "обработка Enemies не выключена")
		var not_idle := []
		for e in alive(sc):
			if String(e.StateMachine.Current.name) != "Idle": not_idle.append("%s:%s" % [e.Def.Id, e.StateMachine.Current.name])
		ok(not_idle.is_empty(), "через 3 кадра все враги в Idle (не в Idle: %s)" % [not_idle])
		var pos := {}
		for e in alive(sc): pos[e] = e.global_position
		var bad_states := 0
		var hitbox_on := 0
		for f in 300:
			await frames(1)
			for e in alive(sc):
				if String(e.StateMachine.Current.name) != "Idle": bad_states += 1
				if e.Hitbox.monitoring: hitbox_on += 1
				var dh = e.get_node_or_null("DashHitbox")
				if dh != null and dh.monitoring: hitbox_on += 1
		var new_nodes := []
		for n in sc.get_children():
			if not before.has(n): new_nodes.append(String(n.name))
		var moved := 0
		for e in pos.keys():
			if is_instance_valid(e) and e.global_position.distance_to(pos[e]) > 0.3: moved += 1
		ok(bad_states == 0, "5 с после смерти все в Idle")
		ok(new_nodes.is_empty(), "новых снарядов и кругов нет: %s" % [new_nodes])
		ok(sc.get_node("Enemies").get_child_count() <= enemies_before, "новых врагов нет (%d → %d)" % [enemies_before, sc.get_node("Enemies").get_child_count()])
		ok(summons == summons_before, "призывов после смерти нет")
		ok(hitbox_on == 0, "зоны удара и рывка выключены")
		ok(moved == 0, "враги стоят (сдвинулись %d из %d)" % [moved, pos.size()])
		var markers := 0
		for m in rc.get_node("WaveSpawner").get_children():
			if String(m.name).begins_with("SpawnMarker") and not m.is_queued_for_deletion(): markers += 1
		ok(markers == 0, "маркеров появления нет")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
