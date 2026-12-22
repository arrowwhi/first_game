extends SceneTree
# Шаг 8, пачка 1, после влития сборки шага 7 (PR #60): главная сцена с новыми волнами.
# 1. Ледяная волна замедляет все шесть видов врагов (скорость — из EnemyDef.MoveSpeed), босса и призванных им.
# 2. «Лечение за убийство» срабатывает на призванных: EnemyDied о них нет, «при убийстве» есть.
# 3. Второй выбор применяемой перед волной 4 на новом составе волн.
# 4. Волна 10 с двумя применяемыми: полоска босса и слоты Q/E не перекрываются (снимок в окне: -- --shots=<папка>).
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s actives_with_all_enemies.gd [-- --shots=<папка>]
const SCENE := "res://app/main.tscn"
var checks := 0
var failures := 0
var shots_dir := ""

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="):
			shots_dir = a.substr(8)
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

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await process_frame
	await process_frame
	var img := root.get_viewport().get_texture().get_image()
	img.save_png("%s/%s.png" % [shots_dir, name])
	print("   снимок: %s/%s.png" % [shots_dir, name])

# Бессмертие бота переживает «Запас здоровья» (пересчёт максимума) и «Дополнительную жизнь» (по образцу run/full_run.gd).
var keep_hero = null
func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e8:
		keep_hero.Health.SetMaxHealth(1e9)
		keep_hero.Health.Restore()
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.Current < keep_hero.Health.MaxHealth * 0.5:
		keep_hero.Health.Restore()
	return false

var scene: Node
var rc
var sp
var ab
var hero
var hud
var helper
var died_ids := []

func alive() -> Array:
	var r := []
	for e in scene.get_node("Enemies").get_children():
		if not e.IsDead and not e.is_queued_for_deletion():
			r.append(e)
	return r

func choice_ids() -> Array:
	var ids := []
	for d in rc.CurrentChoice:
		ids.append(d.Id)
	return ids

func choose(prefer: Array) -> String:
	var ids := choice_ids()
	for p in prefer:
		if ids.has(p):
			rc.ChooseAbility(p)
			return p
	# «Заморозку» бот не берёт: она даёт второе замедление до нуля, а проверка ждёт ровно половину скорости.
	for id in ids:
		if id != "extra_life" and id != "ice_wave_freeze":
			rc.ChooseAbility(id)
			return id
	rc.ChooseAbility(ids[0])
	return ids[0]

func finish_choices(prefer: Array) -> void:
	while rc.IsChoosingAbility:
		choose(prefer)
		await frames(1)

var tested := {}

# Ледяная волна в упор по врагу e: скорость до — из EnemyDef.MoveSpeed, после — половина, у агента навигации тоже.
func slow_test(e, key: String) -> void:
	e.Health.SetMaxHealth(1e6)
	e.Health.Restore()
	var def_speed: float = e.Def.MoveSpeed
	var before: float = e.MoveSpeed
	var dir: Vector3 = Vector3(1, 0, 0)
	hero.global_position = e.global_position - dir * 2.0
	hero.AimAtWorldPoint(e.global_position)
	var used: bool = helper.ActivateDirect(ab, "ice_wave")
	await frames(2)
	var after: float = e.MoveSpeed if is_instance_valid(e) else -1.0
	var agent_speed: float = e.get("_agent").max_speed if is_instance_valid(e) else -1.0
	var slows: int = helper.SlowCount(e.Stats) if is_instance_valid(e) else -1
	ok(used and near(before, def_speed) and near(after, def_speed * 0.5) and near(agent_speed, after) and slows == 1,
		"%s: скорость %.2f (EnemyDef.MoveSpeed %.2f) → %.2f после волны, агент %.2f, замедлений %d" % [key, before, def_speed, after, agent_speed, slows])
	tested[key] = true

func test_new_kinds() -> void:
	for e in alive():
		if e.Def == null or not e.is_inside_tree():
			continue
		var key: String = e.Def.Id
		if sp.IsSummoned(e):
			key = "призванный " + key
		if not tested.has(key):
			await slow_test(e, key)

func kill_all_except(keep: Array) -> void:
	for e in alive():
		if not keep.has(e):
			e.Health.TakeDamage(1e9)

func clear_wave() -> void:
	var g := 0
	while rc.State == 1 and g < 3600:
		await test_new_kinds()
		kill_all_except([])
		await frames(1)
		g += 1
	await frames(2)

func run() -> void:
	root.size = Vector2i(1152, 648)
	var packed: PackedScene = load(SCENE)
	if current_scene != null:
		current_scene.queue_free()
		await process_frame
	scene = packed.instantiate()
	scene.get_node("Run").set("_abilitySeed", 3)
	# set() молча ничего не делает, если поля нет: переименование поля должно уронить проверку.
	ok(scene.get_node("Run").get("_abilitySeed") == 3, "зерно способностей поставлено")
	root.add_child(scene)
	current_scene = scene
	await frames(5)
	rc = scene.get_node("Run")
	sp = rc.get_node("WaveSpawner")
	ab = rc.Abilities
	hero = scene.get_node("Hero")
	hud = scene.get_node("HudRoot")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	helper.WatchKills(rc)
	rc.connect("EnemyDied", func(id, _pos): died_ids.append(id))
	keep_hero = hero

	print("== Выбор применяемой перед волной 1")
	ok(rc.IsChoosingAbility and rc.ChoiceKind == 1, "выбор применяемой: %s" % [choice_ids()])
	var first := choose(["ice_wave", "whirlwind", "heal", "fireball"])
	await frames(1)
	await finish_choices(["heal_on_kill", "crit_chance"])

	print("== Волны 1–3")
	for w in [1, 2, 3]:
		rc.StartNextWave()
		await frames(2)
		await clear_wave()
		ok(rc.State == 2 and rc.CurrentWave == w, "волна %d пройдена" % w)
		if w < 3:
			await finish_choices(["heal_on_kill", "crit_chance"])

	print("== Второй выбор применяемой перед волной 4 (новые волны)")
	ok(rc.IsChoosingAbility and rc.ChoiceKind == 1, "после волны 3 — выбор применяемой")
	var offer := choice_ids()
	ok(offer.size() == 3 and not offer.has(first), "три варианта без взятой «%s»: %s" % [first, offer])
	var second := choose(["ice_wave", "whirlwind", "heal", "fireball"])
	await frames(1)
	ok(ab.GetSlotDef(0).Id == first and ab.GetSlotDef(1).Id == second, "Q «%s», E «%s»" % [first, second])
	await finish_choices(["heal_on_kill", "crit_chance"])
	ok(helper.EffectType(ab, "ice_wave") == "IceWaveEffect", "ледяная волна взята")
	if ab.TimesTaken("heal_on_kill") == 0:
		ok(ab.Take("heal_on_kill"), "лечение за убийство взято напрямую")

	print("== Волны 4–9")
	for w in range(4, 10):
		rc.StartNextWave()
		await frames(2)
		await clear_wave()
		ok(rc.State == 2 and rc.CurrentWave == w, "волна %d пройдена" % w)
		await finish_choices(["heal_on_kill", "crit_chance"])

	print("== Волна 10: босс и призванные")
	rc.StartNextWave()
	await frames(2)
	var boss = null
	for f in 900:
		await frames(1)
		await test_new_kinds()
		for e in alive():
			if e.Def.IsBoss:
				boss = e
			elif not sp.IsSummoned(e):
				e.Health.TakeDamage(1e9)
		if boss != null and sp.PendingCount == 0 and alive().size() == 1:
			break
	ok(boss != null, "босс появился")
	boss.Health.SetMaxHealth(1e7)
	boss.Health.Restore()
	if not tested.has("skeleton_boss"):
		await slow_test(boss, "skeleton_boss")
	# Призыв: босс просит сам (тот же путь, что приём), ждём появления призванных.
	var summoned_before := 0
	for e in alive():
		if sp.IsSummoned(e):
			summoned_before += 1
	if summoned_before == 0:
		boss.RequestSummon(boss.Def.SummonScene, 3, boss.global_position, 3.0)
	var waited := 0
	while waited < 300:
		await frames(1)
		waited += 1
		var n := 0
		for e in alive():
			if sp.IsSummoned(e):
				n += 1
		if n >= 2:
			break
	await test_new_kinds()
	var summoned := []
	for e in alive():
		if sp.IsSummoned(e):
			summoned.append(e)
	ok(summoned.size() >= 2, "призванных живо: %d" % summoned.size())
	var summoned_keys := []
	for k in tested.keys():
		if String(k).begins_with("призванный"):
			summoned_keys.append(k)
	ok(summoned_keys.size() >= 1, "замедление проверено на призванных: %s" % [summoned_keys])
	var kinds := ["skeleton_minion", "skeleton_warrior", "elite_warrior", "skeleton_mage", "skeleton_archer", "skeleton_boss"]
	var missing := []
	for k in kinds:
		if not tested.has(k):
			missing.append(k)
	ok(missing.is_empty(), "замедление проверено на всех шести видах (нет: %s), проверено: %s" % [missing, tested.keys()])

	print("== Лечение за убийство на призванном")
	keep_hero = null
	await frames(1)
	hero.Health.SetMaxHealth(200.0)
	hero.Health.Restore()
	var target = summoned[0]
	var heal_per: float = load("res://data/abilities/heal_on_kill.tres").HealPerTake * ab.TimesTaken("heal_on_kill")
	for i in 3:
		hero.Health.TakeDamage(30.0)
	var h0: float = hero.Health.Current
	var kills0: int = helper.Kills
	var died0 := died_ids.size()
	target.Health.TakeDamage(1e9)
	var h1: float = hero.Health.Current
	ok(helper.Kills == kills0 + 1 and helper.LastKilledId == target.Def.Id, "«при убийстве» пришло: %d → %d (%s)" % [kills0, helper.Kills, helper.LastKilledId])
	ok(died_ids.size() == died0, "EnemyDied о призванном не пришло")
	ok(h0 < 200.0 and near(h1 - h0, min(heal_per, 200.0 - h0)), "лечение за убийство на призванном: %.1f → %.1f (+%.1f, ожидалось +%.1f)" % [h0, h1, h1 - h0, heal_per])
	keep_hero = hero

	print("== Снимок волны 10: полоска босса и Q/E")
	var bar = hud.find_child("BossHealthBar", true, false)
	var slots = hud.find_child("AbilitySlotsBar", true, false)
	await frames(5)
	var br: Rect2 = bar.get_global_rect()
	var sr: Rect2 = slots.get_global_rect()
	ok(bar.visible and slots.visible and ab.GetSlotDef(0) != null and ab.GetSlotDef(1) != null, "полоска босса и оба слота видны")
	ok(not br.intersects(sr), "полоска босса %s и слоты %s не пересекаются" % [br, sr])
	hero.global_position = boss.global_position + Vector3(0, 0, 5)
	await frames(10)
	await shot("b1_wave10_boss_bar_slots")

	print("== Победа")
	var g := 0
	while rc.State == 1 and g < 1800:
		kill_all_except([])
		await frames(1)
		g += 1
	ok(rc.State == 3, "победа после волны 10 (состояние %d)" % rc.State)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)
