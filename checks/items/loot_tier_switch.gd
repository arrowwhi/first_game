extends SceneTree
# Шаг 14, линия 14.F1: LootController.SetLootTier(itemLevel, TierSpec) посреди захода, в песочнице добычи
# (features/items/pickups/pickup_sandbox.tscn). Ступень собирает проба features/dev_tools/probes/LootTierProbe.cs:
# TierSpec — класс C#, GDScript его не видит.
#   1. Эталон: заход со ступенью 1 и зерном SEED, две серии по SERIES смертей усиленного воина.
#   2. Тот же заход: первая серия та же; подобраны монета, предмет и усиление; SetLootTier(9, пол «только обычный»,
#      золото ×3) не трогает лежащее, золото и предметы захода, усиления и не шлёт сигналов.
#   3. Вторая серия после смены: редкости те же, что в эталоне (тот же расход генератора), золото ×3, предметы уровня 9;
#      лежавшее до смены — прежнее (уровень 1).
#   4. Пол «только эпический», уровень 4: все предметы эпические уровня 4. Ступень 5 из данных: множитель и пол из
#      difficulty_rules.tres.
#   5. Ошибки: уровень 0 → 1, null — ничего не меняется. Setup после SetLootTier ставит свои параметры, как раньше.
#   6. Повтор с тем же зерном и теми же вызовами даёт ту же добычу.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/items/loot_tier_switch.gd"

const SANDBOX := "res://features/items/pickups/pickup_sandbox.tscn"
const COIN := 1
const BUFF := 4
const ITEM := 5
const EPIC := 4
const ENEMY := "elite_warrior"
const SEED := 4321
const SERIES := 6
const FAR := Vector3(40, 0, 40)

var checks := 0
var failures := 0
var scene: Node
var loot: Node
var hero: Node3D
var probe
var db: Resource
var map: Resource
var signals := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func pframes(n: int) -> void:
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

func on_signal(_a = null, _b = null, _c = null, _d = null) -> void:
	signals += 1

func setup_tier1() -> void:
	probe.SetupTier(loot, hero, hero.Health, hero.Stats, scene.get_node("Pickups"), db, map, 1, SEED, 100)

func of_kind(kind: int) -> Array:
	var res := []
	for p in loot.GetPickups():
		if is_instance_valid(p) and p.Kind == kind:
			res.append(p)
	return res

# Что лежит: по объекту — Id узла, вид, золото, усиление, база, редкость, уровень предмета, место.
func lying() -> Array:
	var res := []
	for p in loot.GetPickups():
		if is_instance_valid(p):
			res.append([p.get_instance_id(), p.Kind, p.Gold, p.Buff if p.Kind == BUFF else 0, p.ItemBaseId,
				p.ItemRarity, probe.ItemLevel(p), p.global_position])
	return res

func loot_state() -> Array:
	return [loot.RunGold, loot.GoldCollected, loot.RunItemCount, loot.GetRunItemIds(), loot.FreeItemSlots]

func golds(r: PackedInt32Array) -> Array:
	var res := []
	for i in r.size() / 2:
		res.append(r[2 * i])
	return res

func rarities(r: PackedInt32Array) -> Array:
	var res := []
	for i in r.size() / 2:
		res.append(r[2 * i + 1])
	return res

# Уровни предметов на арене, которых не было в списке before (по Id узла).
func new_item_levels(before: Array) -> Array:
	var ids := {}
	for e in before:
		ids[e[0]] = true
	var res := []
	for p in of_kind(ITEM):
		if not ids.has(p.get_instance_id()):
			res.append(probe.ItemLevel(p))
	return res

# Подобрать объект: поставить на героя и дождаться, пока его не станет в списке.
func pick(p: Node) -> bool:
	p.global_position = Vector3(hero.global_position.x, 0.0, hero.global_position.z)
	return await wait_until(func(): return not loot.GetPickups().has(p), 10)

func run() -> void:
	root.size = Vector2i(1152, 648)
	db = load("res://data/items/item_database.tres")
	map = load("res://data/loot/loot_map.tres")
	probe = load("res://features/dev_tools/probes/LootTierProbe.cs").new()
	scene = load(SANDBOX).instantiate()
	root.add_child(scene)
	current_scene = scene
	await pframes(3)
	loot = scene.get_node("LootController")
	hero = scene.get_node("Hero")
	for s in ["GoldChanged", "ItemPicked", "BackpackFull", "BuffStarted", "BuffEnded", "ManaPotionPicked", "HealthPotionPicked"]:
		loot.connect(s, on_signal)

	print("== 1. Эталон: ступень 1, зерно %d, две серии по %d смертей" % [SEED, SERIES])
	setup_tier1()
	var ref_a: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	var ref_b: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	ok(loot.IsSetUp and loot.ItemLevel == 1 and loot.Tier == 1 and loot.GoldMultiplier == 1.0 and loot.HasRarityFloor,
		"Setup со ступенью 1: уровень предметов %d, золото ×%s, пол есть" % [loot.ItemLevel, loot.GoldMultiplier])
	ok(not rarities(ref_b).has(0), "у усиленного воина предмет в каждой смерти: %s" % [rarities(ref_b)])
	loot.ClearArena()
	await pframes(2)

	print("== 2. Тот же заход: подбор, затем SetLootTier(9, «только обычный», ×3)")
	setup_tier1()
	var a: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	ok(a == ref_a, "первая серия та же, что в эталоне: %s" % [golds(a)])
	await pframes(2)
	var coins := of_kind(COIN)
	var items := of_kind(ITEM)
	var buffs := of_kind(BUFF)
	ok(coins.size() > 0 and items.size() == SERIES and buffs.size() > 0,
		"на арене монеты (%d), предметы (%d) и усиление (%d)" % [coins.size(), items.size(), buffs.size()])
	var buff_kind: int = buffs[0].Buff if buffs.size() > 0 else 1
	var picked := true
	if coins.size() > 0:
		picked = await pick(coins[0]) and picked
	picked = await pick(items[0]) and picked
	if buffs.size() > 0:
		picked = await pick(buffs[0]) and picked
	ok(picked and loot.RunGold > 0 and loot.RunItemCount == 1 and loot.BuffTimeLeft(buff_kind) > 0.0,
		"подобраны монета, предмет и усиление: золото %d, предметов %d, усиление %d ещё %.2f с"
		% [loot.RunGold, loot.RunItemCount, buff_kind, loot.BuffTimeLeft(buff_kind)])
	# Герой — в стороне от лежащего, чтобы следующие проверки ничего не подобрали.
	var before := lying()
	var state := loot_state()
	var buff_left: float = loot.BuffTimeLeft(buff_kind)
	var hp: float = hero.Health.Current
	signals = 0
	probe.SetCustomTier(loot, 9, 100.0, 0.0, 0.0, 0.0, 3.0)
	ok(loot.ItemLevel == 9 and loot.Tier == 9 and loot.GoldMultiplier == 3.0 and loot.HasRarityFloor,
		"после SetLootTier: уровень предметов %d, золото ×%s, пол есть" % [loot.ItemLevel, loot.GoldMultiplier])
	ok(lying() == before, "лежащее не изменилось (%d объектов)" % before.size())
	ok(loot_state() == state and loot.BuffTimeLeft(buff_kind) == buff_left and hero.Health.Current == hp,
		"золото (%d, всего %d), предметы захода (%s), усиление (%.2f с) и здоровье прежние" % [state[0], state[1], state[3], buff_left])
	ok(signals == 0, "SetLootTier не шлёт сигналов добычи (%d)" % signals)

	print("== 3. Вторая серия после смены")
	var b: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	var tripled := []
	for g in golds(ref_b):
		tripled.append(g * 3)
	ok(rarities(b) == rarities(ref_b), "редкости те же, что в эталоне (пол «только обычный» генератор не тратит): %s" % [rarities(b)])
	ok(golds(b) == tripled, "золото ×3: %s (в эталоне %s)" % [golds(b), golds(ref_b)])
	await pframes(2)
	var levels := new_item_levels(before)
	ok(levels.size() == SERIES and levels.all(func(l): return l == 9), "новые предметы уровня 9: %s" % [levels])
	var still := []
	var ids := {}
	for e in before:
		ids[e[0]] = true
	for e in lying():
		if ids.has(e[0]):
			still.append(e)
	ok(still == before, "лежавшее до смены на месте и прежнее (%d объектов)" % still.size())
	var old_levels := []
	for e in before:
		if e[1] == ITEM:
			old_levels.append(e[6])
	ok(old_levels.size() == SERIES - 1 and old_levels.all(func(l): return l == 1), "лежавшие предметы — уровня 1: %s" % [old_levels])
	ok(loot_state() == state and loot.BuffTimeLeft(buff_kind) > 0.0,
		"добыча захода прежняя, усиление идёт (%.2f с)" % loot.BuffTimeLeft(buff_kind))

	print("== 4. Пол «только эпический», уровень 4; ступень 5 из данных")
	var before_c := lying()
	probe.SetCustomTier(loot, 4, 0.0, 0.0, 0.0, 1.0, 1.0)
	var c: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	ok(rarities(c).all(func(r): return r == EPIC), "все предметы эпические: %s" % [rarities(c)])
	ok(golds(c).all(func(g): return g >= 8 and g <= 15), "золото ×1 в пределах таблицы 8–15: %s" % [golds(c)])
	await pframes(2)
	var levels_c := new_item_levels(before_c)
	ok(levels_c.size() == SERIES and levels_c.all(func(l): return l == 4), "новые предметы уровня 4: %s" % [levels_c])
	probe.SetTierFromRules(loot, 5, 5)
	ok(loot.ItemLevel == 5 and is_equal_approx(loot.GoldMultiplier, probe.RulesGoldMultiplier(5)) and loot.HasRarityFloor,
		"ступень 5 из данных: уровень %d, золото ×%s (в данных %s), веса пола %s"
		% [loot.ItemLevel, loot.GoldMultiplier, probe.RulesGoldMultiplier(5), probe.RulesWeights(5)])

	print("== 5. Ошибки и Setup после смены")
	probe.SetCustomTier(loot, 0, 100.0, 0.0, 0.0, 0.0, 2.0)
	ok(loot.ItemLevel == 1 and loot.GoldMultiplier == 2.0, "уровень 0 → 1 (ошибка в журнале), золото ×%s" % loot.GoldMultiplier)
	probe.SetNullTier(loot, 7)
	ok(loot.ItemLevel == 1 and loot.GoldMultiplier == 2.0, "SetLootTier с null ничего не меняет: уровень %d, ×%s" % [loot.ItemLevel, loot.GoldMultiplier])
	loot.Setup(hero, hero.Health, hero.Stats, scene.get_node("Pickups"), db, map, 1, SEED, 100)
	await pframes(2)
	ok(loot.ItemLevel == 1 and loot.GoldMultiplier == 1.0 and not loot.HasRarityFloor and loot.GetPickups().is_empty()
		and loot.RunGold == 0 and loot.RunItemCount == 0 and loot.BuffTimeLeft(buff_kind) == 0.0,
		"Setup без ступени после SetLootTier: уровень 1, ×1, без пола, арена и добыча пусты, усиление снято")

	print("== 6. Повтор с тем же зерном")
	setup_tier1()
	var a2: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	probe.SetCustomTier(loot, 9, 100.0, 0.0, 0.0, 0.0, 3.0)
	var b2: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	probe.SetCustomTier(loot, 4, 0.0, 0.0, 0.0, 1.0, 1.0)
	var c2: PackedInt32Array = probe.Drops(loot, ENEMY, FAR, SERIES)
	ok(a2 == a and b2 == b and c2 == c, "та же добыча при том же зерне и тех же сменах")
	loot.ClearArena()
	await pframes(2)

	current_scene = null
	scene.queue_free()
	await pframes(3)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
