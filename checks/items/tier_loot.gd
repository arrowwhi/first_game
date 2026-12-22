extends SceneTree
# Шаг 11, «ступень в добыче»: пол редкости и множитель золота через LootController, магазин по высшей ступени,
# полный цикл через лагерь на ступени 2. Проба: app/probes/TierProbe.cs.
# Запуск из корня репозитория: godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --only=dist,shop,cycle]
# Настоящий user://save.json не трогается: путь сохранения Session подменён до первого экрана.

var run_dir := checks_tmp("tier_loot")
const SANDBOX := "res://features/items/pickups/pickup_sandbox.tscn"
const COIN := 1
const ITEM := 5
const ENEMIES := {"skeleton_minion": 60000, "elite_warrior": 3000, "skeleton_boss": 3000}

var checks := 0
var fails := 0
var only := ""
var session
var router
var probe
var db
var map

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if not cond:
		fails += 1
	print(("PASS " if cond else "FAIL ") + msg)

func frames(n: int) -> void:
	for i in n:
		await process_frame

func physics(n: int) -> void:
	for i in n:
		await physics_frame

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--only="):
			only = arg.substr(7)
	run.call_deferred()

func want(part: String) -> bool:
	return only == "" or only.split(",").has(part)

func run() -> void:
	root.size = Vector2i(1152, 648)
	DirAccess.make_dir_recursive_absolute(run_dir)
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = run_dir + "/save.json"
	if FileAccess.file_exists(session.SavePath):
		DirAccess.remove_absolute(session.SavePath)
	probe = load("res://app/probes/TierProbe.cs").new()
	db = load("res://data/items/item_database.tres")
	map = load("res://data/loot/loot_map.tres")

	if want("dist"):
		await distribution()
	if want("shop"):
		await shop()
	if want("cycle"):
		await cycle()

	ok(FileAccess.file_exists(user_save) == user_save_existed, "настоящий user://save.json не создан и не удалён (был: %s)" % user_save_existed)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	if current_scene != null:
		current_scene.queue_free()
	await frames(10)
	quit(1 if fails > 0 else 0)

# ---------- Распределение и золото через LootController ----------

func distribution() -> void:
	print("== распределение редкостей и золото через LootController (песочница добычи)")
	var scene: Node = load(SANDBOX).instantiate()
	root.add_child(scene)
	current_scene = scene
	await frames(3)
	var loot: Node = scene.get_node("LootController")
	var hero: Node3D = scene.get_node("Hero")

	# Прежний Setup из GDScript (9 аргументов) по-прежнему виден скриптам: без ступени, золото ×1.
	loot.Setup(hero, hero.Health, hero.Stats, scene.get_node("Pickups"), db, map, 1, 4242, 100000)
	ok(loot.IsSetUp and not loot.HasRarityFloor and loot.GoldMultiplier == 1.0, "Setup из GDScript: без пола, золото ×1")
	var plain: String = probe.Fingerprint(loot, "skeleton_boss", 3000)
	var plain_common: String = probe.Fingerprint(loot, "skeleton_minion", 3000)
	probe.SetupTier(loot, scene, db, map, 1, 4242)
	ok(loot.HasRarityFloor and loot.GoldMultiplier == 1.0 and loot.Tier == 1, "Setup со ступенью 1: пол есть, золото ×1")
	var tier1: String = probe.Fingerprint(loot, "skeleton_boss", 3000)
	var tier1_common: String = probe.Fingerprint(loot, "skeleton_minion", 3000)
	ok(plain == tier1 and plain_common == tier1_common, "ступень 1: 6000 бросков подряд те же, что без ступени (тот же расход генератора)")

	for tier in [1, 3, 5]:
		probe.SetupTier(loot, scene, db, map, tier, 1000 + tier)
		print("-- ступень %d: золото ×%s" % [tier, loot.GoldMultiplier])
		for enemy in ENEMIES:
			var n: int = ENEMIES[enemy]
			var total := PackedInt64Array([0, 0, 0, 0, 0, 0, 0])
			var done := 0
			while done < n:
				var batch: int = mini(2000, n - done)
				var r: PackedInt64Array = probe.RollBatch(loot, enemy, batch)
				for i in 7:
					total[i] += r[i]
				done += batch
				await physics(1)
			var items: int = total[1] + total[2] + total[3] + total[4]
			var expected: PackedFloat64Array = probe.Expected(map, enemy, tier)
			var shares := []
			var good := true
			for k in 4:
				var p: float = float(total[k + 1]) / items
				shares.append("%.1f" % (100.0 * p))
				var e: float = expected[k]
				var tol: float = 4.0 * sqrt(maxf(e * (1.0 - e), 0.0) / items) + 0.003
				if absf(p - e) > tol:
					good = false
					print("   %s редкость %d: %.4f, ожидалось %.4f ± %.4f" % [enemy, k + 1, p, e, tol])
			var exp_str := []
			for k in 4:
				exp_str.append("%.1f" % (100.0 * expected[k]))
			ok(good, "ступень %d, %s: %d смертей, %d предметов, доли %s %% (формула %s)" % [tier, enemy, n, items, "/".join(shares), "/".join(exp_str)])
			var avg_gold: float = float(total[5]) / n
			var exp_gold: float = probe.ExpectedGold(map, enemy, tier)
			ok(absf(avg_gold - exp_gold) < maxf(0.03 * exp_gold, 0.05), "ступень %d, %s: золото в среднем %.3f (ожидалось %.3f)" % [tier, enemy, avg_gold, exp_gold])
	current_scene = null
	scene.queue_free()
	await frames(3)

# ---------- Магазин ----------

func shop() -> void:
	print("== магазин: уровень и редкость по высшей открытой ступени")
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	var camp: Node = await go(router.GoToCamp)
	ok(camp.name == "CampScreen", "лагерь новой игры")
	var levels: PackedInt32Array = probe.ShopLevels(session)
	ok(levels.size() == 6 and Array(levels).all(func(l): return l == 1), "ступень 1: 6 товаров уровня 1 (%s), редкости %s" % [levels, probe.ShopRarities(session)])
	ok(probe.Tier1SameAsWithoutFloor(session, db, 77), "ступень 1: ассортимент с полом тот же, что без пола, при одном зерне")
	var s1: PackedFloat64Array = probe.RestockShares(session, db, 2000, 5)
	var e1: PackedFloat64Array = probe.ExpectedShop(1)
	ok(shares_close(s1, e1), "ступень 1: 12000 товаров, доли %s (формула %s), уровни %d–%d" % [fmt(s1), fmt(e1), s1[4], s1[5]])

	probe.Unlock(session, 5)
	ok(probe.HighestOverall(session) == 5, "открыта ступень 5")
	session.ShopRestockDue = true
	camp = await go(router.GoToCamp)
	levels = probe.ShopLevels(session)
	ok(levels.size() == 6 and Array(levels).all(func(l): return l == 5), "лагерь после открытия ступени 5: товары уровня 5 (%s), редкости %s" % [levels, probe.ShopRarities(session)])
	var s5: PackedFloat64Array = probe.RestockShares(session, db, 2000, 6)
	var e5: PackedFloat64Array = probe.ExpectedShop(5)
	ok(shares_close(s5, e5) and s5[4] == 5 and s5[5] == 5, "ступень 5: 12000 товаров, доли %s (формула %s), уровни %d–%d" % [fmt(s5), fmt(e5), s5[4], s5[5]])
	await go(router.GoToMainMenu)

func shares_close(s: PackedFloat64Array, e: PackedFloat64Array) -> bool:
	var n: float = s[6]
	for k in 4:
		var tol: float = 4.0 * sqrt(maxf(e[k] * (1.0 - e[k]), 0.0) / n) + 0.003
		if absf(s[k] - e[k]) > tol:
			return false
	return true

func fmt(s: PackedFloat64Array) -> String:
	return "%.1f/%.1f/%.1f/%.1f" % [100 * s[0], 100 * s[1], 100 * s[2], 100 * s[3]]

# ---------- Полный цикл через лагерь на ступени 2 ----------

func cycle() -> void:
	print("== цикл: лагерь → заход на ступени 2 → добыча → лагерь")
	if FileAccess.file_exists(session.SavePath):
		DirAccess.remove_absolute(session.SavePath)
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	probe.Unlock(session, 2)
	var camp: Node = await go(router.GoToCamp)
	var opt: OptionButton = camp.get("_tierSelect")
	print("  пункты: ", opt.get_item_text(0), " | ", opt.get_item_text(1))
	ok(opt.get_item_text(0) == "Ступень 1: враги ×1 здоровья, ×1 урона, опыт ×1, золото ×1", "подпись ступени 1: «%s»" % opt.get_item_text(0))
	ok(opt.get_item_text(1) == "Ступень 2: враги ×1,4 здоровья, ×1,5 урона, опыт ×1,5, золото ×1,4", "подпись ступени 2: «%s»" % opt.get_item_text(1))
	ok(session.SelectedTier == 2, "выбрана ступень 2")
	var gold0: int = probe.Gold(session)
	var bag0: int = probe.BagCount(session)

	var sc: Node = await go(camp.get_node("Layout/TopBar/Row/Run").pressed.emit)
	var rc = sc.get_node("Run")
	var hero = sc.get_node("Hero")
	var loot = sc.get_node("LootController")
	var hud_gold = sc.get_node("HudRoot/%GoldCounter")
	ok(rc.Tier == 2 and loot.Tier == 2 and loot.HasRarityFloor and is_equal_approx(loot.GoldMultiplier, 1.4),
		"заход: ступень %d, добыча ступени %d, пол %s, золото ×%s" % [rc.Tier, loot.Tier, loot.HasRarityFloor, loot.GoldMultiplier])

	# Золото каждой смерти по LastDrop (после броска LootController: Main подписан раньше скрипта).
	var dropped := {"gold": 0, "deaths": 0, "bad_range": 0}
	var on_died := func(enemy_id: String, _pos: Vector3):
		var g: int = probe.LastDropGold(loot)
		dropped.gold += g
		dropped.deaths += 1
		var t = map.TableDefFor(enemy_id)
		var lo := maxi(1, roundi(t.GoldMin * 1.4)) if t.GoldMin > 0 else 0
		var hi := roundi(t.GoldMax * 1.4)
		if g < lo or g > hi:
			dropped.bad_range += 1
			print("  золото %d вне [%d, %d] у %s" % [g, lo, hi, enemy_id])
	rc.EnemyDied.connect(on_died)

	var checked := {}
	var frames_left := 60 * 60 * 8
	while rc.State != 3 and frames_left > 0:
		if hero.Health.MaxHealth < 1e6:
			hero.Health.SetMaxHealth(1e7)
		hero.Health.Restore()
		if rc.State == 2:
			if rc.IsChoosingAbility:
				rc.ChooseAbility(rc.CurrentChoice[0].Id)
			else:
				rc.StartNextWave()
		for e in sc.get_node("Enemies").get_children():
			if e.IsDead or checked.has(e.get_instance_id()):
				continue
			checked[e.get_instance_id()] = true
			if e.Def.IsBoss:
				var boss = e
				create_timer(15.0, true, true).timeout.connect(func(): if is_instance_valid(boss) and not boss.IsDead: boss.Health.TakeDamage(1e9))
				continue
			e.Health.TakeDamage(1e9)
		await collect(loot, hero, 3)
		await physics_frame
		frames_left -= 1
	ok(rc.State == 3, "заход на ступени 2 выигран (волна %d)" % rc.CurrentWave)

	# Добрать лежащее: монеты и предметы.
	for i in 20:
		await collect(loot, hero, 1000)
		await physics(5)
	var left_coins := 0
	var left_items := 0
	for p in loot.GetPickups():
		if p.Kind == COIN: left_coins += 1
		if p.Kind == ITEM: left_items += 1
	ok(left_coins == 0 and left_items == 0, "на арене не осталось монет (%d) и предметов (%d)" % [left_coins, left_items])
	ok(dropped.deaths > 100 and dropped.bad_range == 0, "смертей с добычей %d, золото каждой в пределах таблицы × 1,4 (вне: %d)" % [dropped.deaths, dropped.bad_range])
	ok(loot.GoldCollected == dropped.gold, "подобрано золота %d = выпало %d" % [loot.GoldCollected, dropped.gold])
	ok(hud_gold.Text.find(str(loot.GoldCollected)) >= 0, "HUD: «%s», подобрано %d" % [hud_gold.Text, loot.GoldCollected])
	var picked_levels: PackedInt32Array = probe.RunItemLevels(loot)
	var picked_after_win: int = picked_levels.size()
	rc.EnemyDied.disconnect(on_died)

	camp = await go(router.GoToCamp)
	ok(camp.name == "CampScreen", "возврат в лагерь")
	var gold1: int = probe.Gold(session)
	var bag_levels: PackedInt32Array = probe.BagLevels(session)
	ok(gold1 - gold0 == dropped.gold, "кошелёк профиля: +%d = выпавшему и подобранному %d" % [gold1 - gold0, dropped.gold])
	var new_levels := Array(bag_levels).slice(bag0)
	ok(new_levels.size() > 0 and new_levels.all(func(l): return l == 2), "в рюкзаке +%d предметов уровня 2 (%s)" % [new_levels.size(), new_levels])
	# Файл сохранения лагеря помнит то же золото.
	var text := FileAccess.get_file_as_string(session.SavePath)
	ok(text.find("\"gold\": %d" % gold1) >= 0 or text.find("\"gold\":%d" % gold1) >= 0, "сохранение на диске: золото %d" % gold1)
	print("  выпало золота %d за %d смертей, предметов в рюкзаке +%d, подобрано после победы ещё %d" % [dropped.gold, dropped.deaths, new_levels.size(), picked_after_win])
	await go(router.GoToMainMenu)

# Герой обходит лежащие монеты и предметы (до limit штук за вызов): касание подбирает.
func collect(loot, hero, limit: int) -> void:
	var n := 0
	for p in loot.GetPickups():
		if n >= limit:
			break
		if not is_instance_valid(p) or (p.Kind != COIN and p.Kind != ITEM):
			continue
		hero.global_position = Vector3(p.global_position.x, hero.global_position.y, p.global_position.z)
		await physics(2)
		n += 1

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
