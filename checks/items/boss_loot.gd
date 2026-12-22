extends SceneTree
# У босса шанс именного 0,1 (именной в дополнение к обычному), считаются только обычные предметы.
# Добыча босса: строка skeleton_boss → boss.tres в карте добычи.
# Песочница: 400 бросков DropFor("skeleton_boss"). Главная сцена: настоящий босс через EnemySpawned захода, убит — что упало.
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
const SANDBOX := "res://features/items/pickups/pickup_sandbox.tscn"
const MAIN := "res://app/main.tscn"
const COIN := 1
const ITEM := 5
const UNCOMMON := 2
var fails := 0
var checks := 0
var db: Resource
var map: Resource

func ok(c: bool, m: String) -> void:
	checks += 1
	if not c: fails += 1
	print(("PASS " if c else "FAIL ") + m)

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func load_scene(path: String, props: Dictionary = {}) -> Node:
	root.size = Vector2i(1152, 648)
	if current_scene != null:
		current_scene.queue_free()
		await process_frame
	var s: Node = load(path).instantiate()
	for k in props:
		s.set(k, props[k])
		# set() молча ничего не делает, если поля нет: переименование поля должно уронить проверку.
		ok(s.get(k) == props[k], "поле %s = %s поставлено" % [k, props[k]])
	root.add_child(s)
	current_scene = s
	await frames(3)
	return s

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	root.get_node("Session").SavePath = checks_tmp("boss_loot").path_join("save.json")
	db = load("res://data/items/item_database.tres")
	map = load("res://data/loot/loot_map.tres")
	var table = load("res://data/loot/boss.tres")

	print("== карта добычи")
	var found := false
	for e in map.Entries:
		if e.EnemyId == "skeleton_boss":
			found = e.Table == table
	ok(found, "в loot_map.tres строка skeleton_boss → boss.tres")

	print("== песочница: 400 смертей босса")
	var scene: Node = await load_scene(SANDBOX)
	var loot: Node = scene.get_node("LootController")
	var hero: Node3D = scene.get_node("Hero")
	loot.Setup(hero, hero.Health, hero.Stats, scene.get_node("Pickups"), db, map, 1, 777, 1000)
	var far: Vector3 = hero.global_position + Vector3(12, 0, 0)
	var n := 400
	var items := 0
	var low := 0
	var gold_min := 1 << 30
	var gold_max := 0
	var gold_sum := 0
	var rar := {}
	for i in n:
		loot.DropFor("skeleton_boss", far)
		await frames(1)
		var g := 0
		for p in loot.GetPickups():
			if p.Kind == COIN: g += p.Gold
			elif p.Kind == ITEM and p.ItemNamedId == "":
				items += 1
				rar[p.ItemRarity] = rar.get(p.ItemRarity, 0) + 1
				if p.ItemRarity < UNCOMMON: low += 1
		gold_min = mini(gold_min, g)
		gold_max = maxi(gold_max, g)
		gold_sum += g
		loot.ClearArena()
		await frames(1)
	print("  предметов %d, редкости %s, золото %d–%d, в среднем %.2f" % [items, rar, gold_min, gold_max, float(gold_sum) / n])
	ok(items == n, "предмет в каждой смерти (%d из %d)" % [items, n])
	ok(low == 0, "предмет не ниже необычного (CommonWeight 0)")
	ok(gold_min >= table.GoldMin and gold_max <= table.GoldMax, "золото %d–%d в пределах %d–%d" % [gold_min, gold_max, table.GoldMin, table.GoldMax])
	ok(absf(float(gold_sum) / n - 50.0) < 2.0, "золото в среднем около 50 (%.2f)" % (float(gold_sum) / n))
	ok(rar.get(3, 0) > rar.get(2, 0) and rar.get(3, 0) > rar.get(4, 0), "чаще всего редкий (веса 30/50/20)")

	print("== главная сцена: настоящий босс убит")
	scene = await load_scene(MAIN, {"_lootSeed": 4242})
	loot = scene.get_node("LootController")
	hero = scene.get_node("Hero")
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	var rc: Node = scene.get_node("Run")
	var died := []
	rc.EnemyDied.connect(func(id, pos): died.append([id, pos]))
	# Шаг 8: перед волной 1 идёт перерыв с выбором способности; бот берёт первую карточку и начинает волну.
	if rc.State == 2 and rc.CurrentWave == 0:
		while rc.IsChoosingAbility:
			rc.ChooseAbility(rc.CurrentChoice[0].Id)
			await frames(1)
		rc.StartNextWave()
		await frames(2)
	var boss = load("res://features/enemies/boss/skeleton_boss.tscn").instantiate()
	boss.Setup(hero)
	scene.get_node("Enemies").add_child(boss)
	boss.global_position = hero.global_position + Vector3(14, 0, 0)
	rc.get_node("WaveSpawner").emit_signal("EnemySpawned", boss)
	await frames(30)
	var before := {}
	for p in loot.GetPickups(): before[p.get_instance_id()] = true
	var bpos: Vector3 = boss.global_position
	boss.Health.TakeDamage(10000000.0)
	await frames(3)
	var got_items := []
	var got_gold := 0
	var near := true
	for p in loot.GetPickups():
		if before.has(p.get_instance_id()): continue
		if p.global_position.distance_to(Vector3(bpos.x, p.global_position.y, bpos.z)) > 4.0: near = false
		if p.Kind == ITEM and p.ItemNamedId == "": got_items.append([p.ItemBaseId, p.ItemRarity])
		elif p.Kind == COIN: got_gold += p.Gold
	print("  EnemyDied %s; упало: предметы %s, золото %d" % [died, got_items, got_gold])
	ok(died.size() == 1 and died[0][0] == "skeleton_boss", "заход сообщил смерть skeleton_boss")
	ok(got_items.size() == 1 and got_items[0][1] >= UNCOMMON, "упал один предмет не ниже необычного")
	ok(got_gold >= 40 and got_gold <= 60, "упало 40–60 золота (%d)" % got_gold)
	ok(near, "добыча лежит у места смерти босса")
	print("\nИТОГ: проверок %d, провалов %d" % [checks, fails])
	current_scene.queue_free()
	await frames(5)
	quit(1 if fails > 0 else 0)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
