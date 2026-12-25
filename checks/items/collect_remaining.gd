extends SceneTree
# Шаг 14, линия 14.F1: LootController.CollectRemaining() — подбор разом всего, что лежит, при выходе из комнаты.
# Песочница добычи features/items/pickups/pickup_sandbox.tscn, зерно фиксировано.
#   1. Вызов из обработчика сигнала физики (body_entered зоны на герое), дважды подряд: первый подбирает монеты
#      и предметы теми же сигналами, что касание (GoldChanged на монету, ItemPicked на предмет), лишние предметы
#      пропадают с BackpackFull, зелья и усиления пропадают без эффекта; второй возвращает ноль. Ошибок физики нет.
#   2. Мёртвый герой ничего не подбирает, лежащее остаётся. После оживления — подбирает; рюкзак полон — предметы
#      пропадают с BackpackFull.
#   3. Добыча, выпавшая в этом кадре, ещё не лежит: CollectRemaining её не берёт, она появляется в конце кадра.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/items/collect_remaining.gd"

const SANDBOX := "res://features/items/pickups/pickup_sandbox.tscn"
const COIN := 1
const HEALTH := 2
const MANA := 3
const BUFF := 4
const ITEM := 5
const ENEMY := "elite_warrior"
const SEED := 2468
const DROPS := 8
const FREE_SLOTS := 2
const HERO_LAYER := 2
const FAR := Vector3(40, 0, 40)

var checks := 0
var failures := 0
var scene: Node
var loot: Node
var hero: Node3D
var db: Resource
var map: Resource

# Счётчики сигналов добычи.
var gold_changed := 0
var item_names := []
var backpack_full := 0
var potion_signals := 0
var buff_started := 0

# Что случилось в обработчике сигнала физики.
var in_handler := {}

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

func _initialize() -> void:
	run.call_deferred()

func reset_counters() -> void:
	gold_changed = 0
	item_names = []
	backpack_full = 0
	potion_signals = 0
	buff_started = 0

func of_kind(kind: int) -> Array:
	var res := []
	for p in loot.GetPickups():
		if is_instance_valid(p) and p.Kind == kind:
			res.append(p)
	return res

func gold_lying() -> int:
	var sum := 0
	for p in of_kind(COIN):
		sum += p.Gold
	return sum

func drop_series(n: int) -> void:
	for i in n:
		loot.DropFor(ENEMY, FAR + Vector3(3 * i, 0, 0))
	await pframes(2)

func on_trigger(_body: Node3D) -> void:
	if not in_handler.is_empty():
		return
	in_handler["physics"] = Engine.is_in_physics_frame()
	in_handler["first"] = loot.CollectRemaining()
	in_handler["second"] = loot.CollectRemaining()
	in_handler["left"] = loot.GetPickups().size()

func run() -> void:
	root.size = Vector2i(1152, 648)
	db = load("res://data/items/item_database.tres")
	map = load("res://data/loot/loot_map.tres")
	scene = load(SANDBOX).instantiate()
	root.add_child(scene)
	current_scene = scene
	await pframes(3)
	loot = scene.get_node("LootController")
	hero = scene.get_node("Hero")
	loot.GoldChanged.connect(func(_t): gold_changed += 1)
	loot.ItemPicked.connect(func(n, _r, _named, _icon): item_names.append(n))
	loot.BackpackFull.connect(func(): backpack_full += 1)
	loot.HealthPotionPicked.connect(func(_f): potion_signals += 1)
	loot.ManaPotionPicked.connect(func(_f): potion_signals += 1)
	loot.BuffStarted.connect(func(_k, _d): buff_started += 1)
	loot.Setup(hero, hero.Health, hero.Stats, scene.get_node("Pickups"), db, map, 1, SEED, FREE_SLOTS)

	print("== 1. Из обработчика сигнала физики, дважды подряд")
	await drop_series(DROPS)
	var coins := of_kind(COIN).size()
	var gold := gold_lying()
	var items := of_kind(ITEM)
	var others: int = of_kind(HEALTH).size() + of_kind(MANA).size() + of_kind(BUFF).size()
	var first_ids := []
	for i in mini(FREE_SLOTS, items.size()):
		first_ids.append(items[i].ItemBaseId)
	ok(coins > 0 and items.size() == DROPS and others > 0,
		"лежат монеты (%d, золото %d), предметы (%d), зелья и усиления (%d)" % [coins, gold, items.size(), others])
	hero.Health.TakeDamage(30.0)
	await pframes(1)
	var hp: float = hero.Health.Current
	ok(hp < hero.Health.MaxHealth, "герой ранен (%s из %s): зелье здоровья подействовало бы" % [hp, hero.Health.MaxHealth])
	reset_counters()
	# Зона на слое «никто», ищет тело героя: её body_entered приходит, пока движок рассылает события физики.
	var trigger := Area3D.new()
	trigger.collision_layer = 0
	trigger.collision_mask = HERO_LAYER
	var shape := CollisionShape3D.new()
	var sphere := SphereShape3D.new()
	sphere.radius = 1.0
	shape.shape = sphere
	trigger.add_child(shape)
	scene.add_child(trigger)
	trigger.global_position = hero.global_position + Vector3(0, 1, 20)
	trigger.body_entered.connect(on_trigger)
	await pframes(2)
	trigger.global_position = hero.global_position + Vector3(0, 1, 0)
	for i in 10:
		if not in_handler.is_empty():
			break
		await physics_frame
	var expected_items := mini(FREE_SLOTS, items.size())
	ok(in_handler.get("physics", false), "вызов пришёл в кадре физики, из body_entered")
	ok(in_handler.get("first", Vector2i(-1, -1)) == Vector2i(gold, expected_items),
		"первый вызов: золото %s, предметов %s (ждали %d и %d)" % [in_handler.get("first", Vector2i(-1, -1)).x, in_handler.get("first", Vector2i(-1, -1)).y, gold, expected_items])
	ok(in_handler.get("second", Vector2i(-1, -1)) == Vector2i.ZERO and in_handler.get("left", -1) == 0,
		"второй вызов в том же кадре: %s, в списке лежащего %s" % [in_handler.get("second"), in_handler.get("left")])
	ok(gold_changed == coins and loot.GoldCollected == gold and loot.RunGold == gold,
		"GoldChanged на каждую монету (%d из %d), золото захода %d" % [gold_changed, coins, loot.GoldCollected])
	ok(item_names.size() == expected_items and loot.RunItemCount == expected_items and Array(loot.GetRunItemIds()) == first_ids,
		"ItemPicked на каждый подобранный предмет (%s), в рюкзаке захода %s — первые по порядку" % [item_names, loot.GetRunItemIds()])
	ok(backpack_full == items.size() - expected_items and loot.FreeItemSlots == 0,
		"лишние предметы пропали с BackpackFull: %d (ждали %d)" % [backpack_full, items.size() - expected_items])
	ok(potion_signals == 0 and buff_started == 0 and hero.Health.Current == hp and loot.BuffTimeLeft(1) == 0.0 and loot.BuffTimeLeft(2) == 0.0,
		"зелья и усиления пропали без эффекта: здоровье %s, сигналов зелий %d, усилений %d" % [hero.Health.Current, potion_signals, buff_started])
	await pframes(2)
	ok(scene.get_node("Pickups").get_child_count() == 0 and loot.GetPickups().is_empty(), "через кадр на арене ничего нет")
	ok(loot.CollectRemaining() == Vector2i.ZERO, "повторный вызов в следующем кадре: ноль")
	trigger.queue_free()

	print("== 2. Мёртвый герой; рюкзак полон")
	await drop_series(3)
	var lying_before: int = loot.GetPickups().size()
	var gold2 := gold_lying()
	var items2 := of_kind(ITEM).size()
	hero.Health.TakeDamage(100000.0)
	await pframes(1)
	reset_counters()
	var dead_r: Vector2i = loot.CollectRemaining()
	ok(hero.IsDead and dead_r == Vector2i.ZERO and loot.GetPickups().size() == lying_before and gold_changed == 0,
		"мёртвый герой: %s, лежит по-прежнему %d" % [dead_r, loot.GetPickups().size()])
	hero.Health.Restore()
	await pframes(1)
	var gold_before: int = loot.GoldCollected
	var full_r: Vector2i = loot.CollectRemaining()
	ok(not hero.IsDead and full_r == Vector2i(gold2, 0) and loot.GoldCollected == gold_before + gold2,
		"после оживления: %s (ждали золото %d, предметов 0)" % [full_r, gold2])
	ok(backpack_full == items2 and item_names.is_empty() and loot.RunItemCount == FREE_SLOTS and loot.GetPickups().is_empty(),
		"рюкзак полон: %d предметов пропали с BackpackFull, в рюкзаке по-прежнему %d" % [backpack_full, loot.RunItemCount])

	print("== 3. Выпавшее в этом кадре ещё не лежит")
	await pframes(2)
	loot.DropFor(ENEMY, FAR)
	var pending_r: Vector2i = loot.CollectRemaining()
	await pframes(2)
	ok(pending_r == Vector2i.ZERO and loot.GetPickups().size() > 0,
		"бросок и сбор в одном кадре: %s, добыча появилась в конце кадра (%d объектов)" % [pending_r, loot.GetPickups().size()])
	loot.ClearArena()
	await pframes(2)

	current_scene = null
	scene.queue_free()
	await pframes(3)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
