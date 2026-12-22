extends SceneTree

# Шаг 8, этап 2, в главной сцене: воскрешение в заходе, восстановление между волнами, лечение за убийство,
# сброс при перезапуске и критерий шага «два захода с разным выбором играются по-разному».
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const SCENE := "res://app/main.tscn"
var failures := 0
var checks := 0
var shots_dir := ""
var packed: PackedScene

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
	var img := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	img.save_png(path)
	print("  SHOT ", path)

func alive_enemies(s: Node) -> Array:
	var res := []
	for e in s.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

var scene: Node
var rc: Node
var hud: Node
var hero: Node
var ab: Node
var helper: Node
var lives: Node

func bind() -> void:
	scene = current_scene
	rc = scene.get_node("Run")
	hud = scene.get_node("HudRoot")
	hero = scene.get_node("Hero")
	ab = rc.Abilities
	lives = hud.get_node("%ExtraLivesCounter")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	# Подбор добычи выключен: зелья лечили бы героя и путали числа здоровья.
	scene.get_node("Pickups").process_mode = Node.PROCESS_MODE_DISABLED

# Главная сцена с заданными зёрнами способностей и добычи (до входа в дерево, то есть до StartRun).
func load_main(ability_seed: int) -> void:
	var old := current_scene
	if old != null:
		old.queue_free()
		await process_frame
	var inst := packed.instantiate()
	inst.get_node("Run").set("_abilitySeed", ability_seed)
	inst.set("_lootSeed", 7)
	# set() молча ничего не делает, если поля нет: переименование поля должно уронить проверку.
	ok(inst.get_node("Run").get("_abilitySeed") == ability_seed and inst.get("_lootSeed") == 7, "зёрна способностей и добычи поставлены")
	root.add_child(inst)
	current_scene = inst
	await frames(5)
	bind()

# Выбор по списку предпочтений; нет ни одного из списка — первая карточка.
func choose(prefer: Array) -> String:
	var ids := []
	for d in rc.CurrentChoice:
		ids.append(d.Id)
	for p in prefer:
		if ids.has(p):
			rc.ChooseAbility(p)
			return p
	rc.ChooseAbility(ids[0])
	return ids[0]

func finish_choices(prefer: Array) -> Array:
	var taken := []
	while rc.IsChoosingAbility:
		taken.append(choose(prefer))
		await frames(1)
	return taken

func kill_one() -> bool:
	var a := alive_enemies(scene)
	if a.is_empty():
		return false
	a[0].get_node("HealthComponent").TakeDamage(1000000.0)
	return true

func clear_wave_by_force() -> void:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive_enemies(scene):
			e.get_node("HealthComponent").TakeDamage(1000000.0)
		await physics_frame
		guard += 1
	await frames(2)

var run_lost := 0
var hero_died := 0
var revived := []

func run() -> void:
	root.size = Vector2i(1152, 648)
	packed = load(SCENE)

	# ---------- Воскрешение, восстановление, лечение за убийство ----------
	await load_main(11)
	rc.connect("RunLost", func(): run_lost += 1)
	hero.connect("Died", func(): hero_died += 1)
	hero.connect("Revived", func(n): revived.append(n))

	print("== Перед волной 1: восстановления нет")
	ok(rc.State == 2 and rc.CurrentWave == 0 and rc.IsChoosingAbility, "перерыв перед волной 1, идёт выбор")
	ok(hero.ExtraLivesLeft == 0 and not lives.visible, "на старте жизней нет, счётчик скрыт")
	hero.Health.TakeDamage(50.0)
	await finish_choices(["fireball"])
	rc.StartNextWave()
	await frames(2)
	ok(rc.State == 1 and rc.CurrentWave == 1, "волна 1")
	ok(hero.Health.Current == 50.0, "перед волной 1 не лечит: HP %s" % hero.Health.Current)
	hero.Health.Restore()

	print("== Воскрешение в заходе: смертельный удар скелета")
	ok(ab.Take("extra_life") and ab.Take("extra_life"), "взяты две доп. жизни")
	ok(not ab.Take("extra_life"), "третью не взять")
	await frames(1)
	ok(hero.ExtraLivesLeft == 2 and lives.visible and lives.Text == "♥ ×2", "счётчик: «%s»" % lives.Text)
	await wait_until(func(): return alive_enemies(scene).size() > 0, 600)
	# Смертельным должен быть настоящий удар скелета: он приходит из сигнала зоны (обработчик физики).
	hero.Health.TakeDamage(hero.Health.Current - 1.0)
	var got := await wait_until(func(): return revived.size() == 1 or hero.IsDead, 3600)
	ok(got and revived == [1] and not hero.IsDead, "скелет нанёс смертельный удар — герой воскрес: Revived %s" % [revived])
	ok(hero.Health.Current == hero.Health.MaxHealth and hero.Health.IsInvulnerable, "HP %s / %s, неуязвим %s с" % [hero.Health.Current, hero.Health.MaxHealth, hero.Health.InvulnerableTimeLeft])
	ok(hero_died == 0 and run_lost == 0 and rc.State == 1 and rc.CurrentWave == 1, "Hero.Died %d, RunLost %d, волна продолжается (State %d)" % [hero_died, run_lost, rc.State])
	await frames(2)
	ok(not hud.get_node("%OutcomePanel").visible and lives.Text == "♥ ×1", "панели исхода нет, счётчик «%s»" % lives.Text)
	ok(scene.get_node("Enemies").process_mode == Node.PROCESS_MODE_INHERIT and ab.Enabled, "враги и способности работают")
	# Удары врагов во время неуязвимости: HitTaken приходит, здоровье не меняется.
	var hits := []
	hero.get_node("HurtboxComponent").connect("HitTaken", func(d, _s): hits.append([d, hero.Health.IsInvulnerable, hero.Health.Current]))
	await wait_until(func(): return not hero.Health.IsInvulnerable, 400)
	var inv_hits := hits.filter(func(h): return h[1])
	ok(hero.Health.Current == hero.Health.MaxHealth, "за неуязвимость HP не упало (ударов врагов за это время: %d)" % inv_hits.size())
	var hurt := await wait_until(func(): return hero.Health.Current < hero.Health.MaxHealth, 1800)
	ok(hurt, "после неуязвимости удар врага прошёл: HP %s" % hero.Health.Current)
	await shot("s2_run_after_revive")

	print("== Воскрешение в заходе: второй раз")
	await wait_until(func(): return alive_enemies(scene).size() > 0, 600)
	var remaining0: int = rc.EnemiesRemaining
	hero.Health.TakeDamage(hero.Health.Current + 1.0)
	ok(not hero.IsDead and hero.Health.Current == hero.Health.MaxHealth and hero.Health.IsInvulnerable, "жив, HP полное, неуязвим")
	ok(revived == [1, 0] and hero_died == 0 and run_lost == 0, "Revived %s, Hero.Died %d, RunLost %d" % [revived, hero_died, run_lost])
	ok(rc.State == 1 and rc.EnemiesRemaining == remaining0, "волна продолжается: осталось %d" % rc.EnemiesRemaining)
	await frames(2)
	ok(not lives.visible, "запас 0 — счётчик скрыт")
	await wait_until(func(): return not hero.Health.IsInvulnerable, 400)

	print("== Восстановление между волнами")
	var frac: float = rc.Level.IntermissionHealFraction
	ok(abs(frac - 0.3) < 1e-6, "IntermissionHealFraction = %s" % frac)
	hero.Health.Restore()
	hero.Health.TakeDamage(60.0)
	var hp_before: float = hero.Health.Current
	await clear_wave_by_force()
	ok(rc.State == 2 and rc.CurrentWave == 1, "волна 1 пройдена, перерыв")
	var exp1: float = min(hp_before + frac * hero.Health.MaxHealth, hero.Health.MaxHealth)
	ok(abs(hero.Health.Current - exp1) < 0.5, "после волны 1: HP %s → %s (ожидалось %s ±удары за кадр зачистки)" % [hp_before, hero.Health.Current, exp1])
	await finish_choices(["crit_chance", "attack_speed", "armor"])
	rc.StartNextWave()
	await frames(2)
	hero.Health.Restore()
	hero.Health.TakeDamage(10.0)
	await clear_wave_by_force()
	ok(rc.State == 2 and rc.CurrentWave == 2 and hero.Health.Current == hero.Health.MaxHealth, "после волны 2 не выше максимума: %s / %s" % [hero.Health.Current, hero.Health.MaxHealth])
	await finish_choices(["crit_chance", "attack_speed", "armor"])
	rc.StartNextWave()
	await frames(2)

	print("== Лечение за убийство (настоящая смерть врага)")
	ok(ab.Take("heal_on_kill"), "взято лечение за убийство")
	await wait_until(func(): return alive_enemies(scene).size() > 1, 900)
	hero.Health.Restore()
	hero.Health.TakeDamage(50.0)
	var h0: float = hero.Health.Current
	ok(kill_one(), "убит один враг")
	await frames(1)
	var heal: float = load("res://data/abilities/heal_on_kill.tres").HealPerTake
	ok(hero.Health.Current == h0 + heal or hero.Health.Current > h0, "HP %s → %s (+%s за убийство)" % [h0, hero.Health.Current, heal])
	ok(abs(hero.Health.Current - (h0 + heal)) < 1e-3, "ровно +%s" % heal)
	ok(ab.Take("heal_on_kill"), "второе взятие")
	var h1: float = hero.Health.Current
	if kill_one():
		await frames(1)
		ok(abs(hero.Health.Current - (h1 + heal * 2.0)) < 1e-3, "второе взятие: убийство даёт +%s: %s → %s" % [heal * 2.0, h1, hero.Health.Current])
	await clear_wave_by_force()
	await finish_choices(["crit_chance", "attack_speed", "armor"])
	rc.StartNextWave()
	await frames(2)

	print("== Без запаса — поражение")
	ok(hero.ExtraLivesLeft == 0, "жизней не осталось")
	hero.Health.TakeDamage(hero.Health.Current + 1.0)
	await frames(2)
	ok(hero.IsDead and hero_died == 1 and run_lost == 1 and rc.State == 4, "герой мёртв, RunLost %d, State %d" % [run_lost, rc.State])
	ok(hud.get_node("%OutcomePanel").visible and hud.get_node("%DefeatTitle").visible, "панель «Поражение»")

	print("== Перезапуск сбрасывает всё")
	# Перед перезапуском — набрать побольше: жизнь, модификаторы, неуязвимость на новом заходе быть не должно.
	var old := scene
	hud.emit_signal("RestartRequested")
	await frames(5)
	ok(current_scene != old and not is_instance_valid(old), "сцена перезагружена")
	bind()
	var base_rules = load("res://data/stats/hero_stat_rules.tres").Rules
	var bases := {}
	for r in base_rules:
		bases[r.Stat] = r.Base
	var all_ids := ["fireball", "crit_chance", "split_arrow", "attack_speed", "max_health", "move_speed", "armor", "mana_regen", "heal_on_kill", "extra_life"]
	var taken_sum := 0
	for id in all_ids:
		taken_sum += ab.TimesTaken(id)
	ok(taken_sum == 0 and helper.EffectType(ab, "crit_chance") == "" and helper.EffectType(ab, "extra_life") == "", "способностей и эффектов нет")
	ok(hero.ExtraLivesLeft == 0 and hero.ExtraLivesUsed == 0 and hero.Stats.GetStat(22) == 0.0 and not lives.visible, "жизней нет, счётчик скрыт")
	ok(not hero.Health.IsInvulnerable and hero.Health.Current == 100.0 and hero.Health.MaxHealth == 100.0, "HP 100/100, не неуязвим")
	var mism := []
	for sid in [13, 14, 15, 16, 17]:
		if bases.has(sid) and abs(hero.Stats.GetStat(sid) - bases[sid]) > 1e-5:
			mism.append([sid, hero.Stats.GetStat(sid), bases[sid]])
	ok(mism.is_empty(), "характеристики без модификаторов способностей %s" % [mism])

	# ---------- Критерий шага: два захода с разным выбором ----------
	print("== Два захода с разным выбором")
	var a := await play_build("A (защита)", ["armor", "max_health", "heal_on_kill"])
	var b := await play_build("B (нападение)", ["attack_speed", "crit_chance", "split_arrow"])
	print("   A: ", a)
	print("   B: ", b)
	ok(a.stats != b.stats, "характеристики героя различаются")
	ok(a.frames != b.frames or a.taken != b.taken, "время зачистки или полученный урон различаются")
	# Удар без брони по B мог и не случиться (враги не дошли): тогда сравнивать урон за удар не с чем.
	ok(a.stats[14] > b.stats[14] and (b.hits == 0 or a.taken_per_hit < b.taken_per_hit), "защита: броня %s, урон за удар %.2f; нападение: броня %s, ударов %d (%.2f за удар)" % [a.stats[14], a.taken_per_hit, b.stats[14], b.hits, b.taken_per_hit])
	# Главное сравнение — урон по неподвижной мишени за одно и то же время с одним зерном крита: от расстановки
	# толпы, порядка смертей и многопоточного обхода (RVO) он не зависит. Время зачистки волн зависит,
	# поэтому оно только печатается: в редком прогоне защита зачищала быстрее нападения.
	ok(a.dummy_hits > 0 and b.dummy_hits > 0, "по мишени попали обе сборки: защита %d, нападение %d" % [a.dummy_hits, b.dummy_hits])
	ok(b.dummy_dealt > a.dummy_dealt * 1.2, "нападение бьёт сильнее: урон по мишени за %d кадров %.1f против %.1f" % [DUMMY_FRAMES, b.dummy_dealt, a.dummy_dealt])
	print("   справочно, время зачистки трёх волн: нападение %d, защита %d кадров" % [b.frames_total, a.frames_total])

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)

# Заход с одним зерном и разным выбором: бот стоит на месте с луком и стреляет в ближайшего врага.
# Способности сборки берутся сразу перед волной 1 (по три взятия первых двух), в перерывах — по списку сборки.
func play_build(name: String, prefer: Array) -> Dictionary:
	await load_main(5)
	await finish_choices(["fireball"])
	for id in prefer.slice(0, 2):
		for i in 3:
			ab.Take(id)
	# Лук во втором слоте. Профиль общий для всех главных сцен прогона (автозагрузка Session), и активное место
	# оружия переходит из захода в заход: слепой SwapWeapon во втором заходе давал меч.
	# Шаг 13: новый герой — воин без лука, поэтому лук ставится в слот героя напрямую (как в тестовых сценах).
	if hero.GetWeapon(1) == null:
		hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
	if hero.ActiveSlot != 1:
		hero.SwapWeapon()
	ok(hero.ActiveSlot == 1 and String(hero.Weapon.get_script().resource_path).ends_with("RangedWeapon.cs"), "%s: в руках лук" % name)
	hero.set("_aimDeadZone", 100000.0)
	var dummy := await dummy_damage()
	var taken := [0.0, 0]
	hero.get_node("HurtboxComponent").connect("HitTaken", func(d, _s): taken[0] += d; taken[1] += 1)
	var dealt := [0.0]
	hero.connect("DamageDealt", func(_t, d, _c): dealt[0] += d)
	var wave_frames := []
	var picks := []
	for w in 3:
		rc.StartNextWave()
		await frames(1)
		var f := 0
		while rc.State == 1 and f < 60 * 120:
			var target = null
			var best := 1e9
			for e in alive_enemies(scene):
				var dd: float = e.global_position.distance_to(hero.global_position)
				if dd < best:
					best = dd
					target = e
			if target != null:
				var to: Vector3 = target.global_position - hero.global_position
				hero.rotation = Vector3(0, atan2(-to.x, -to.z), 0)
				hero.TryAttack()
			await physics_frame
			f += 1
		wave_frames.append(f)
		if rc.State != 2:
			break
		picks.append_array(await finish_choices(prefer))
	var st := {}
	for sid in [10, 14, 16, 17]:
		st[sid] = snapped(hero.Stats.GetStat(sid), 0.001)
	var res := {
		"name": name, "stats": st, "frames": wave_frames, "frames_total": wave_frames.reduce(func(x, y): return x + y, 0),
		"taken": snapped(taken[0], 0.01), "hits": taken[1], "taken_per_hit": taken[0] / max(taken[1], 1),
		"dealt": snapped(dealt[0], 0.01), "hp": "%s/%s" % [snapped(hero.Health.Current, 0.1), hero.Health.MaxHealth],
		"state": rc.State, "wave": rc.CurrentWave, "picks": picks,
		"dummy_dealt": snapped(dummy[0], 0.01), "dummy_hits": dummy[1],
	}
	return res

# Урон сборки по неподвижной мишени: перерыв перед волной 1 (врагов нет, способности сборки уже взяты),
# герой стоит на месте и стреляет
# DUMMY_FRAMES кадров в мишень из melee_test.tscn в DUMMY_DIST м перед собой. Зерно крита одно для обеих сборок,
# у мишени запас здоровья, поэтому итог зависит только от характеристик героя. Возвращает [урон, попаданий].
const DUMMY_FRAMES := 480
const DUMMY_DIST := 4.0
const CRIT_SEED := 12345

func dummy_damage() -> Array:
	if rc.State != 2 or hero.IsDead:
		return [0.0, 0]
	var holder: Node = load("res://features/player/melee_test.tscn").instantiate()
	var dummy: Node3D = holder.get_node("TargetFront")
	holder.remove_child(dummy)
	dummy.owner = null
	holder.free()
	scene.add_child(dummy)
	var fwd := Vector3(0, 0, -1)
	hero.rotation = Vector3(0, atan2(-fwd.x, -fwd.z), 0)
	dummy.global_position = Vector3(hero.global_position.x, 0.0, hero.global_position.z) + fwd * DUMMY_DIST
	var health: Node = dummy.get_node("HealthComponent")
	# Запас 1e6, а не больше: здоровье во float, и мелкий урон на фоне 1e9 теряется в точности.
	health.SetMaxHealth(1e6)
	health.Restore()
	var hits := [0]
	dummy.get_node("HurtboxComponent").connect("HitTaken", func(_d, _s): hits[0] += 1)
	await frames(2)
	hero.Weapon.SetCritSeed(CRIT_SEED)
	for i in DUMMY_FRAMES:
		hero.TryAttack()
		await physics_frame
	# Стрелы, выпущенные в последние кадры, долетают.
	await frames(60)
	var dealt: float = health.MaxHealth - health.Current
	dummy.queue_free()
	return [dealt, hits[0]]
