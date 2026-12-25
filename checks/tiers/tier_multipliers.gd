extends SceneTree
# Шаг 11: множители ступени в заходе. Запуск из корня репозитория (проба app/probes/TierProbe.cs):
# godot-mono --headless --path . --fixed-fps 60 -s tier_multipliers.gd -- --tier=N [--only=run,kinds,boss]
# Настоящий user://save.json не трогается: путь сохранения Session подменён до первого экрана (заход и так не пишет).

const MAIN := "res://app/main.tscn"
const RULES := "res://data/difficulty/difficulty_rules.tres"
const WAVE9 := "res://data/levels/level_01/wave_09.tres"
const WAVE10 := "res://data/levels/level_01/wave_10.tres"
const ELITE := "res://features/enemies/elite/elite_warrior.tscn"
const BOSS := "res://features/enemies/boss/skeleton_boss.tscn"
var save_path := checks_tmp("tiers").path_join("save.json")
const MAX_HEALTH := 10
const ARMOR := 14
const DAMAGE_BONUS := 23

# Здоровье по данным: 20 + 10 × Выносливость (enemy_stat_rules.tres) — с ним сравнивается база.
const BASE_HP := {"skeleton_minion": 40.0, "skeleton_archer": 30.0, "skeleton_mage": 20.0, "skeleton_warrior": 140.0,
	"elite_warrior": 400.0, "skeleton_boss": 1400.0}
# Урон по данным (EnemyDef): ближний, рывок, круг, стрела.
const BASE_DMG := {"skeleton_minion/melee": 10.0, "skeleton_warrior/melee": 20.0, "elite_warrior/melee": 25.0,
	"elite_warrior/dash": 30.0, "skeleton_archer/arrow": 12.0, "skeleton_mage/area": 15.0, "skeleton_boss/melee": 30.0,
	"skeleton_boss/dash": 35.0, "skeleton_boss/area": 25.0}

var checks := 0
var fails := 0
var tier := 1
var only := ""
var h := 1.0
var d := 1.0
var x := 1.0
var session
var probe
var sc
var rc
var hero
var hits := {}      # "id/kind" -> [урон...]
var spawned := []   # [id, summoned, max, current, bonus]
var kill_summoned := false

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if not cond:
		fails += 1
	print(("PASS " if cond else "FAIL ") + msg)

func frames(n: int) -> void:
	for i in n:
		await physics_frame
		keep_hero()

func keep_hero() -> void:
	if hero != null and is_instance_valid(hero):
		if hero.Health.MaxHealth < 1e6:
			hero.Health.SetMaxHealth(1e7)
		hero.Health.Restore()

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--tier="): tier = int(a.substr(7))
		if a.begins_with("--only="): only = a.substr(7)
	run.call_deferred()

func want(name: String) -> bool:
	return only == "" or name in only.split(",")

func run() -> void:
	root.size = Vector2i(1152, 648)
	session = root.get_node("Session")
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	session.SavePath = save_path
	probe = load("res://app/probes/TierProbe.cs").new()
	var rules = load(RULES)
	ok(rules.Tiers.size() == 5, "в правилах 5 ступеней")
	var td = rules.Tiers[tier - 1]
	h = td.EnemyHealthMultiplier
	d = td.EnemyDamageMultiplier
	x = td.ExperienceMultiplier
	print("ступень %d: здоровье ×%s, урон ×%s, опыт ×%s" % [tier, h, d, x])
	ok(probe.Unlock(session, tier) and session.SelectedTier == tier, "Session: выбрана ступень %d" % tier)
	var packed: PackedScene = load(MAIN)
	change_scene_to_packed(packed)
	await frames(6)
	sc = current_scene
	rc = sc.get_node("Run")
	hero = sc.get_node("Hero")
	hero.set("_aimDeadZone", 100000)
	var spawner = rc.get_node("WaveSpawner")
	ok(rc.Tier == tier and is_equal_approx(rc.EnemyHealthMultiplier, h) and is_equal_approx(rc.EnemyDamageMultiplier, d),
		"заход: ступень %d, ×%s здоровья, ×%s урона" % [rc.Tier, rc.EnemyHealthMultiplier, rc.EnemyDamageMultiplier])
	ok(is_equal_approx(spawner.EnemyHealthMultiplier, h) and is_equal_approx(spawner.EnemyDamageMultiplier, d), "спаунер захода получил множители")
	var hud = sc.get_node("HudRoot")
	ok(hud.get_node("%TierLabel").text == "Ступень %d" % tier, "HUD: «%s»" % hud.get_node("%TierLabel").text)
	var loot = sc.get_node("LootController")
	ok(loot.Tier == tier, "добыча: ступень (уровень предметов) %d" % loot.Tier)
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	print("герой: броня %s, HP %s" % [hero.Stats.GetStat(ARMOR), hero.Health.MaxHealth])
	if want("run"):
		await check_run_wave(loot)
	# Пределы времени — с запасом: ожидание кончается, как только каждый вид попал хоть раз. Воин в толпе волны 9
	# на ступени 5 изредка не дотягивался до героя за 50 с, поэтому ждём до 120 с; так же для волны босса.
	if want("kinds"):
		await check_kinds(load(WAVE9), 60 * 120, ["skeleton_minion/melee", "skeleton_warrior/melee", "elite_warrior/melee", "skeleton_archer/arrow", "skeleton_mage/area"])
	if want("boss"):
		await check_kinds(load(WAVE10), 60 * 120, ["skeleton_boss/melee", "skeleton_boss/area", "summoned:skeleton_minion/melee"])
	# Рывок: враг один, в толпе до окна рывка он не доходит. Рывок на ступени 5 изредка не успевал за 40 с
	# (обход соседей в движке многопоточный, путь врага от прогона к прогону немного разный).
	if want("dash"):
		await check_kinds(single(ELITE), 60 * 90, ["elite_warrior/dash"])
		kill_summoned = true
		await check_kinds(single(BOSS), 60 * 120, ["skeleton_boss/dash"])
		kill_summoned = false
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	for i in 20:
		await process_frame
	quit(1 if fails > 0 else 0)

# Волна 1 захода: здоровье и множитель урона мелких, опыт за убийство, золото и уровень предметов.
func check_run_wave(loot) -> void:
	var exp0: int = probe.TotalExperience(session)
	rc.StartNextWave()
	var minions := []
	for i in 60 * 20:
		await frames(1)
		minions = sc.get_node("Enemies").get_children().filter(func(e): return not e.IsDead)
		if minions.size() >= 4: break
	ok(minions.size() == 4, "волна 1: появились 4 мелких")
	for e in minions:
		var want_hp: float = BASE_HP[e.Def.Id] * h
		if not (is_equal_approx(e.Health.MaxHealth, want_hp) and is_equal_approx(e.Health.Current, want_hp)
				and is_equal_approx(e.Stats.GetStat(DAMAGE_BONUS), d - 1.0) and is_equal_approx(e.DamageMultiplier, d)):
			ok(false, "мелкий волны: здоровье %s/%s (ждём %s), DamageBonus %s" % [e.Health.Current, e.Health.MaxHealth, want_hp, e.Stats.GetStat(DAMAGE_BONUS)])
			return
	ok(true, "мелкие волны 1: здоровье %s полное, DamageBonus %s" % [minions[0].Health.MaxHealth, minions[0].Stats.GetStat(DAMAGE_BONUS)])
	for e in minions:
		e.Health.TakeDamage(1e6)
	await frames(10)
	var gained: int = probe.TotalExperience(session) - exp0
	var per: int = int(round(10 * x + 0.0001))
	ok(gained == 4 * per, "опыт за 4 мелких: %d (ждём 4 × %d, таблица common_enemy 10 × %s)" % [gained, per, x])
	var gold := 0
	var coins := 0
	for p in loot.GetPickups():
		if p.Kind == 1:
			gold += p.Gold
			coins += 1
	# Золото с множителем ступени (round, половина вверх, не меньше 1).
	var gm: float = loot.GoldMultiplier
	var lo: int = 4 * maxi(1, roundi(1 * gm))
	var hi: int = 4 * roundi(3 * gm)
	ok(gold >= lo and gold <= hi, "золото с 4 мелких: %d в %d монетах (таблица 1–3 за врага × %s: %d–%d)" % [gold, coins, gm, lo, hi])
	# Предмет: таблица босса даёт его всегда; уровень — ступень.
	loot.DropFor("skeleton_boss", hero.global_position + Vector3(2, 0, 0))
	await frames(3)
	var levels := []
	for p in loot.GetPickups():
		if p.ItemBaseId != "":
			levels.append(probe.ItemLevel(p))
	ok(levels.size() >= 1 and levels.all(func(l): return l == tier), "уровень выпавших предметов %s = ступень %d" % [levels, tier])
	await frames(30)
	ok(rc.State == 2, "после волны 1 — перерыв (State %d)" % rc.State)
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)

# Свой спаунер с множителями спаунера захода: все виды волны, их здоровье и урон каждого приёма по герою.
# Волна из одного врага сцены path.
func single(path: String):
	var w = load("res://features/run/WaveDef.cs").new()
	var g = load("res://features/run/WaveGroupDef.cs").new()
	g.EnemyScene = load(path)
	g.Count = 1
	w.Groups.append(g)
	return w

func check_kinds(wave, limit: int, need: Array) -> void:
	hits.clear()
	spawned.clear()
	var run_spawner = rc.get_node("WaveSpawner")
	var sp = load("res://features/run/WaveSpawner.cs").new()
	sp.name = "TierSpawner"
	sc.add_child(sp)
	sp.Setup(hero, sc.get_node("Enemies"), sc.get_node("Stage/Arena01").SpawnPoints)
	sp.SetDifficulty(run_spawner.EnemyHealthMultiplier, run_spawner.EnemyDamageMultiplier)
	sp.MaxAliveSummoned = 6
	sp.connect("EnemySpawned", func(e): on_spawned(sp, e))
	var on_added := func(n):
		if n.name == "HitboxComponent" and n.get_parent() != null and n.get_parent().get_script() != null:
			var path: String = n.get_parent().get_script().resource_path
			if path.ends_with("AreaStrike.cs"):
				n.connect("HitLanded", func(_t, dmg, _c): record(n, "area", dmg))
			elif path.ends_with("Projectile.cs"):
				n.connect("HitLanded", func(_t, dmg, _c): record(n, "arrow", dmg))
	node_added.connect(on_added)
	sp.StartWave(wave, 0.2)
	var t := 0
	while t < limit:
		await frames(30)
		t += 30
		var missing := need.filter(func(k): return not hits.has(k))
		if missing.is_empty():
			break
	node_added.disconnect(on_added)
	var armor: float = hero.Stats.GetStat(ARMOR)
	var factor: float = 100.0 / (100.0 + max(armor, 0.0))
	# Здоровье каждого вида (и призванных).
	var by_kind := {}
	for s in spawned:
		var key: String = ("summoned:" if s[1] else "") + s[0]
		if not by_kind.has(key): by_kind[key] = s
		elif not (is_equal_approx(s[2], by_kind[key][2]) and is_equal_approx(s[4], by_kind[key][4])):
			ok(false, "%s: разное здоровье или множитель у одного вида" % key)
	for key in by_kind:
		var s = by_kind[key]
		var base: float = BASE_HP[s[0]]
		ok(is_equal_approx(s[2], base * h) and is_equal_approx(s[3], s[2]) and is_equal_approx(s[4], d - 1.0),
			"%s: здоровье %s/%s = %s × %s, DamageBonus %s" % [key, s[3], s[2], base, h, s[4]])
	for k in need:
		var base_key: String = k.trim_prefix("summoned:")
		if not hits.has(k):
			ok(false, "%s: за %.0f с ни одного попадания" % [k, t / 60.0])
			continue
		var want_dmg: float = BASE_DMG[base_key] * d * factor
		var all_eq: bool = hits[k].all(func(v): return abs(v - want_dmg) < 0.01)
		ok(all_eq, "%s: попаданий %d, урон %s (ждём %s = %s × %s × броня %s)" % [k, hits[k].size(), hits[k].slice(0, 3), want_dmg, BASE_DMG[base_key], d, factor])
	# Уборка: стоп спаунера, все враги насмерть.
	sp.Stop()
	for e in sc.get_node("Enemies").get_children():
		if not e.IsDead:
			e.Health.TakeDamage(1e9)
	await frames(90)
	sp.queue_free()
	await frames(3)

func on_spawned(sp, e) -> void:
	var summoned: bool = sp.IsSummoned(e)
	spawned.append([e.Def.Id, summoned, e.Health.MaxHealth, e.Health.Current, e.Stats.GetStat(DAMAGE_BONUS)])
	if summoned and kill_summoned:
		e.Health.TakeDamage.call_deferred(1e9)
	var prefix := "summoned:" if summoned else ""
	var id: String = e.Def.Id
	e.Hitbox.connect("HitLanded", func(_t, dmg, _c): add_hit(prefix + id + "/melee", dmg))
	if e.has_node("DashHitbox"):
		e.get_node("DashHitbox").connect("HitLanded", func(_t, dmg, _c): add_hit(prefix + id + "/dash", dmg))

func record(hitbox, kind: String, dmg: float) -> void:
	var stats = hitbox.AttackerStats
	var id := "?"
	if stats != null and is_instance_valid(stats) and stats.get_parent() != null:
		id = stats.get_parent().Def.Id
	add_hit(id + "/" + kind, dmg)

func add_hit(key: String, dmg: float) -> void:
	if not hits.has(key): hits[key] = []
	hits[key].append(dmg)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
