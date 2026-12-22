extends SceneTree

# Шаг 8, этап 2: общие пассивные, лечение за убийство, дополнительная жизнь — в ability_test.tscn.
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const SCENE := "res://features/dev_tools/ability_test.tscn"
var failures := 0
var checks := 0
var shots_dir := ""
var packed_keep: Array = []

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
var helper: Node
var hud: Node
var lives: Node

func stat(id: int) -> float:
	return hero.Stats.GetStat(id)

func def(id: String) -> Resource:
	return load("res://data/abilities/%s.tres" % id)

# Числовая пассивная: k-е взятие даёт base + k*v (Flat) или base*(1 + k*v) (Percent).
func expected(base: float, d: Resource, k: int) -> float:
	if d.ModifierKind == 1:
		return base + d.ValuePerTake * k
	return base * (1.0 + d.ValuePerTake * k)

func check_stat_ability(id: String, stat_id: int) -> void:
	var d := def(id)
	ok(d.get_script().resource_path.ends_with("StatModifierAbilityDef.cs") and d.Stat == stat_id, "%s: StatModifierAbilityDef, Stat %d" % [id, d.Stat])
	var base := stat(stat_id)
	for k in range(1, d.MaxTakes + 1):
		ok(ab.CanTake(id) and scene.TakeAbility(id), "%s: взято %d" % [id, k])
		ok(abs(stat(stat_id) - expected(base, d, k)) < 1e-4, "  %d: %s → %s (ожидалось %s)" % [stat_id, base, stat(stat_id), expected(base, d, k)])
	ok(helper.EffectType(ab, id) == "StatModifierEffect" and helper.EffectAttached(ab, id), "%s: эффект StatModifierEffect, подключён" % id)
	ok(not ab.CanTake(id) and not scene.TakeAbility(id), "%s: после предела %d взять нельзя" % [id, d.MaxTakes])
	ok(abs(stat(stat_id) - expected(base, d, d.MaxTakes)) < 1e-4, "%s: характеристика не изменилась: %s" % [id, stat(stat_id)])
	var seen := false
	for i in 20:
		seen = seen or helper.RegularOfferIds(ab).has(id)
	ok(not seen, "%s: после предела в 20 предложениях нет" % id)

var hero_died := 0
var health_died := 0
var revived := []

func run() -> void:
	root.size = Vector2i(1152, 648)
	var packed: PackedScene = load(SCENE)
	packed_keep.append(packed)
	change_scene_to_file(SCENE)
	await frames(5)
	scene = current_scene
	hero = scene.get_node("Hero")
	ab = scene.get_node("Abilities")
	hud = scene.get_node("HudRoot")
	lives = hud.get_node("%ExtraLivesCounter")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	hero.connect("Died", func(): hero_died += 1)
	hero.Health.connect("Died", func(): health_died += 1)
	hero.connect("Revived", func(n): revived.append(n))

	print("== Набор")
	var pool = load("res://data/abilities/ability_pool.tres")
	var ids := []
	for d in pool.Abilities:
		ids.append(d.Id)
	# Правка под пачку 1 шага 8: набор из 29, первые 10 — прежние в том же порядке.
	ok(ids.size() == 29 and ids.slice(0, 10) == ["fireball", "crit_chance", "split_arrow", "attack_speed", "max_health", "move_speed", "armor", "mana_regen", "heal_on_kill", "extra_life"], "набор (%d): %s" % [ids.size(), ids])
	ok(def("extra_life").Weight < def("armor").Weight and def("extra_life").MaxTakes == 2, "доп. жизнь редкая: вес %s против %s, предел %d" % [def("extra_life").Weight, def("armor").Weight, def("extra_life").MaxTakes])
	# Редкость в предложении: частота доп. жизни среди обычных выборов при свежем состоянии (взвешенная выборка Core).
	ok(not lives.visible and hero.ExtraLivesLeft == 0, "на старте жизней нет, счётчик скрыт")

	print("== Скорость атаки")
	check_stat_ability("attack_speed", 16)
	ok(abs(hero.Weapon.AttackSpeed - stat(16)) < 1e-4 and abs(hero.GetWeapon(1).AttackSpeed - stat(16)) < 1e-4, "оружие обоих слотов получило скорость %s" % hero.Weapon.AttackSpeed)

	print("== Запас здоровья")
	hero.Health.TakeDamage(30.0)
	var cur0: float = hero.Health.Current
	var max0: float = hero.Health.MaxHealth
	check_stat_ability("max_health", 10)
	var dmh: float = def("max_health").ValuePerTake * def("max_health").MaxTakes
	ok(abs(hero.Health.MaxHealth - (max0 + dmh)) < 1e-3 and abs(hero.Health.Current - (cur0 + dmh)) < 1e-3, "HP %s/%s → %s/%s: текущее выросло на ту же прибавку" % [cur0, max0, hero.Health.Current, hero.Health.MaxHealth])
	hero.Health.Heal(1000.0)

	print("== Скорость бега")
	check_stat_ability("move_speed", 15)
	hero.global_position = Vector3(0, 0, 4)
	Input.action_press("move_right")
	await frames(10)
	var vx: float = hero.velocity.x
	Input.action_release("move_right")
	await frames(5)
	ok(abs(vx - stat(15)) < 0.01, "бег вправо: скорость %s = MoveSpeed %s" % [vx, stat(15)])
	hero.global_position = Vector3(0, 0, 0)

	print("== Броня")
	var turret_scene: PackedScene = load("res://features/dev_tools/test_turret.tscn")
	packed_keep.append(turret_scene)
	var turret = turret_scene.instantiate()
	turret.set("_target", hero)
	turret.set("_projectileParent", scene.get_node("Projectiles"))
	scene.add_child(turret)
	turret.global_position = Vector3(0, 0, 6)
	await frames(2)
	var dmg_shots := []
	hero.get_node("HurtboxComponent").connect("HitTaken", func(d, _s): dmg_shots.append(d))
	var turret_dmg: float = turret.get("_damage")
	var rules = load("res://data/stats/combat_rules.tres")
	ok(turret.get_node("StatsComponent").GetStat(17) <= 0.0, "у турели нет шанса крита")
	turret.Fire()
	await frames(40)
	ok(dmg_shots.size() == 1 and abs(dmg_shots[0] - turret_dmg) < 1e-3, "без брони снаряд снял %s (урон %s)" % [dmg_shots, turret_dmg])
	check_stat_ability("armor", 14)
	ok(hero.get_node("HurtboxComponent").Stats.GetStat(14) == stat(14), "зона получения урона читает броню героя: %s" % stat(14))
	dmg_shots.clear()
	turret.Fire()
	await frames(40)
	var exp_armor: float = turret_dmg * rules.ArmorConstant / (rules.ArmorConstant + stat(14))
	ok(dmg_shots.size() == 1 and abs(dmg_shots[0] - exp_armor) < 1e-3, "с бронёй %s снаряд снял %s (ожидалось %s)" % [stat(14), dmg_shots, exp_armor])
	turret.queue_free()
	hero.Health.Heal(1000.0)

	print("== Восстановление маны")
	var regen0: float = hero.Mana.Regen
	check_stat_ability("mana_regen", 13)
	ok(abs(hero.Mana.Regen - stat(13)) < 1e-4 and hero.Mana.Regen > regen0, "ManaComponent.Regen %s → %s" % [regen0, hero.Mana.Regen])
	hero.Mana.TrySpend(hero.Mana.Current)
	var m0: float = hero.Mana.Current
	await frames(60)
	ok(abs(hero.Mana.Current - (m0 + stat(13))) < 0.05, "за 1 с восстановилось %s (ManaRegen %s)" % [hero.Mana.Current - m0, stat(13)])
	hero.Mana.Refill()

	print("== Шанс крита (общая схема)")
	check_stat_ability("crit_chance", 17)

	print("== Лечение за убийство")
	var hpd = def("heal_on_kill")
	ok(hpd.get_script().resource_path.ends_with("HealOnKillDef.cs"), "heal_on_kill — HealOnKillDef")
	hero.Health.TakeDamage(60.0)
	var h0: float = hero.Health.Current
	scene.SimulateKill()
	ok(hero.Health.Current == h0, "до взятия убийство не лечит: %s" % hero.Health.Current)
	for k in range(1, 4):
		ok(scene.TakeAbility("heal_on_kill"), "взято %d" % k)
		var before: float = hero.Health.Current
		scene.SimulateKill()
		ok(abs(hero.Health.Current - (before + hpd.HealPerTake * k)) < 1e-3, "  убийство: %s → %s (+%s)" % [before, hero.Health.Current, hpd.HealPerTake * k])
	ok(not scene.TakeAbility("heal_on_kill"), "четвёртое взятие отклонено")
	hero.Health.Heal(hero.Health.MaxHealth - hero.Health.Current - 4.0)
	scene.SimulateKill()
	ok(hero.Health.Current == hero.Health.MaxHealth, "не выше максимума: %s / %s" % [hero.Health.Current, hero.Health.MaxHealth])
	ok(helper.EffectType(ab, "heal_on_kill") == "HealOnKillEffect", "эффект HealOnKillEffect")

	print("== Дополнительная жизнь")
	var inv: float = load("res://data/heroes/hero.tres").ReviveInvulnerability
	ok(abs(inv - 2.5) < 1e-6, "HeroDef.ReviveInvulnerability = %s" % inv)
	ok(scene.TakeAbility("extra_life"), "взята доп. жизнь")
	await frames(1)
	ok(stat(22) == 1.0 and hero.ExtraLivesLeft == 1, "ExtraLives %s, запас %d" % [stat(22), hero.ExtraLivesLeft])
	ok(lives.visible and lives.ShownLives == 1 and lives.Text == "♥ ×1", "счётчик HUD: «%s», виден %s" % [lives.Text, lives.visible])
	await shot("s2_lives_hud")
	hero.Health.TakeDamage(40.0)
	ok(scene.DealLethalDamage(), "смертельный удар: герой жив")
	var revive_frame := Engine.get_physics_frames()
	ok(not hero.IsDead and hero.Health.Current == hero.Health.MaxHealth, "HP полное: %s / %s" % [hero.Health.Current, hero.Health.MaxHealth])
	ok(hero.Health.IsInvulnerable and abs(hero.Health.InvulnerableTimeLeft - inv) < 1e-4, "неуязвим %s с" % hero.Health.InvulnerableTimeLeft)
	ok(revived == [0] and hero_died == 0 and health_died == 0, "Revived %s, Died героя %d, Died здоровья %d" % [revived, hero_died, health_died])
	await frames(1)
	ok(hero.ExtraLivesLeft == 0 and hero.ExtraLivesUsed == 1 and not lives.visible, "запас 0 (сгорела 1), счётчик скрыт")
	ok(not hud.get_node("%OutcomePanel").visible, "панели «Вы погибли» нет")
	# Мигание модели.
	var model: Node3D = hero.get_node("Model")
	var vis_seen := {}
	for i in 30:
		await physics_frame
		vis_seen[model.visible] = true
	ok(vis_seen.has(true) and vis_seen.has(false), "модель мигает во время неуязвимости")
	if shots_dir != "":
		# Кадр со скрытой моделью не показателен: ждём видимую фазу.
		while not model.visible:
			await physics_frame
	await shot("s2_invulnerable")
	# Урон во время неуязвимости не проходит.
	var hp_full: float = hero.Health.Current
	hero.Health.TakeDamage(50.0)
	ok(hero.Health.Current == hp_full, "удар во время неуязвимости не прошёл: %s" % hero.Health.Current)
	ok(scene.DealLethalDamage() and not hero.IsDead, "и смертельный тоже")
	# Отсчёт: 2,5 с = 150 кадров физики от воскрешения (счёт по движку: снимок окна добавляет кадры).
	while hero.Health.IsInvulnerable and Engine.get_physics_frames() - revive_frame < 400:
		await physics_frame
	var waited := Engine.get_physics_frames() - revive_frame
	ok(abs(waited - int(inv * 60.0)) <= 1, "неуязвимость кончилась через %d кадров (%s с)" % [waited, waited / 60.0])
	ok(model.visible, "после неуязвимости модель видна")
	hero.Health.TakeDamage(10.0)
	ok(hero.Health.Current == hp_full - 10.0, "урон снова проходит: %s" % hero.Health.Current)

	print("== Вторая жизнь и предел")
	ok(scene.TakeAbility("extra_life"), "взята вторая")
	await frames(1)
	ok(stat(22) == 2.0 and hero.ExtraLivesLeft == 1 and lives.ShownLives == 1, "ExtraLives %s, сгорела 1 → запас %d" % [stat(22), hero.ExtraLivesLeft])
	ok(not ab.CanTake("extra_life") and not scene.TakeAbility("extra_life"), "третью не взять")
	ok(scene.DealLethalDamage(), "второе воскрешение")
	ok(revived == [0, 0] and hero.ExtraLivesLeft == 0, "Revived %s" % [revived])
	while hero.Health.IsInvulnerable:
		await physics_frame
	ok(not scene.DealLethalDamage() and hero.IsDead, "без запаса — смерть")
	ok(hero_died == 1 and health_died == 1, "Died героя %d, здоровья %d" % [hero_died, health_died])
	await frames(2)
	ok(hud.get_node("%OutcomePanel").visible and hud.get_node("%DeathTitle").visible, "панель «Вы погибли»")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)
