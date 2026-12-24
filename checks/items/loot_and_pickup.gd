extends SceneTree

# Проверка ветки шага 9 «добыча и подбор»: песочница добычи и главная сцена.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
# Настоящий user://save.json не трогается: Session.SavePath подменяется на временный файл
# в папке прогона (CHECKS_TMP).

const SANDBOX := "res://features/items/pickups/pickup_sandbox.tscn"
const MAIN := "res://app/main.tscn"
const COIN := 1
const HEALTH := 2
const MANA := 3
const BUFF := 4
const ITEM := 5
const DOUBLE_DAMAGE := 1
const SPEED := 2
# StatId
const MOVE_SPEED := 15
const MELEE_POWER := 18
const RANGED_POWER := 19
const MAGIC_POWER := 20
const DAMAGE_BONUS := 23

var failures := 0
var checks := 0
var tmp_save := ""
var user_save := ""
var user_save_existed := false
var user_save_mtime := 0
var user_save_md5 := ""

var db: Resource
var map: Resource

func _initialize() -> void:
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

func of_kind(loot: Node, kind: int) -> Array:
	var res := []
	for p in loot.GetPickups():
		if is_instance_valid(p) and p.Kind == kind:
			res.append(p)
	return res

func buff_of(loot: Node, buff: int) -> Array:
	var res := []
	for p in of_kind(loot, BUFF):
		if p.Buff == buff:
			res.append(p)
	return res

func put_on(p: Node, target: Node3D) -> void:
	p.global_position = Vector3(target.global_position.x, 0.0, target.global_position.z)

func far_point(hero: Node3D, dx: float) -> Vector3:
	return Vector3(hero.global_position.x + dx, 0.0, hero.global_position.z)

func session_profile() -> Dictionary:
	var session = root.get_node("Session")
	session.SavePath = tmp_save
	ok(session.Save(), "Session.Save во временный файл")
	var text := FileAccess.get_file_as_string(tmp_save)
	var data = JSON.parse_string(text)
	return data if data is Dictionary else {}

func load_scene(path: String, props: Dictionary = {}) -> Node:
	root.size = Vector2i(1152, 648)
	if current_scene != null:
		var old := current_scene
		old.queue_free()
		await process_frame
	var scene: Node = load(path).instantiate()
	for k in props:
		scene.set(k, props[k])
		# set() молча ничего не делает, если поля нет: переименование поля должно уронить проверку.
		ok(scene.get(k) == props[k], "поле %s = %s поставлено" % [k, props[k]])
	root.add_child(scene)
	current_scene = scene
	await frames(3)
	return scene

func setup_loot(scene: Node, seed: int, free_slots: int) -> void:
	var hero = scene.get_node("Hero")
	scene.get_node("LootController").Setup(hero, hero.Health, hero.Stats, scene.get_node("Pickups"), db, map, 1, seed, free_slots)

func signature(loot: Node) -> String:
	var parts := []
	for p in loot.GetPickups():
		parts.append("%d:%d:%d:%s:%d" % [p.Kind, p.Gold, p.Buff if p.Kind == BUFF else 0, p.ItemBaseId, p.ItemRarity])
	return ",".join(parts)

func run() -> void:
	tmp_save = checks_tmp("loot").path_join("save.json")
	user_save = ProjectSettings.globalize_path("user://save.json")
	user_save_existed = FileAccess.file_exists(user_save)
	if user_save_existed:
		user_save_mtime = FileAccess.get_modified_time(user_save)
		user_save_md5 = FileAccess.get_md5(user_save)
	root.get_node("Session").SavePath = tmp_save
	db = load("res://data/items/item_database.tres")
	map = load("res://data/loot/loot_map.tres")

	await sandbox_checks()
	await main_checks()

	print("== user://save.json")
	# Одна проверка при любом состоянии настоящего сохранения: число проверок не зависит от того, есть ли файл.
	ok(FileAccess.file_exists(user_save) == user_save_existed and (not user_save_existed
		or (FileAccess.get_modified_time(user_save) == user_save_mtime and FileAccess.get_md5(user_save) == user_save_md5)),
		"файл user://save.json: был %s, есть %s, не изменён" % [user_save_existed, FileAccess.file_exists(user_save)])
	ok(root.get_node("Session").SavePath == tmp_save, "SavePath всё время временный")
	print("\nИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

# ---------------------------------------------------------------- Песочница

func sandbox_checks() -> void:
	print("== Песочница: статистика бросков")
	var scene: Node = await load_scene(SANDBOX)
	var loot: Node = scene.get_node("LootController")
	var hero: Node3D = scene.get_node("Hero")
	var far := far_point(hero, 12.0)

	setup_loot(scene, 2024, 20)
	var stats := {}
	for id in ["skeleton_minion", "elite_warrior", "skeleton_warrior", "no_such_enemy"]:
		var n := 2000 if id != "elite_warrior" else 400
		var c := {"drops": n, "gold": 0, "coins": 0, "items": 0, "health": 0, "mana": 0, "buff": 0, "max_coins": 0}
		var done := 0
		while done < n:
			var batch := mini(100, n - done)
			for i in batch:
				loot.DropFor(id, far)
			done += batch
			await frames(1)
			for p in loot.GetPickups():
				match p.Kind:
					COIN:
						c.gold += p.Gold
						c.coins += 1
					HEALTH: c.health += 1
					MANA: c.mana += 1
					BUFF: c.buff += 1
					ITEM: c.items += 1
			loot.ClearArena()
			await frames(1)
		stats[id] = c
		print("  %s: %d смертей, золото в среднем %.2f (монет %d), предмет %.1f%%, зелье здоровья %.1f%%, маны %.1f%%, усиление %.1f%%" % [
			id, n, float(c.gold) / n, c.coins, 100.0 * c.items / n, 100.0 * c.health / n, 100.0 * c.mana / n, 100.0 * c.buff / n])
	var m: Dictionary = stats["skeleton_minion"]
	var e: Dictionary = stats["elite_warrior"]
	ok(e.items == e.drops, "усиленный воин: предмет в каждой смерти (%d из %d)" % [e.items, e.drops])
	ok(m.items >= 30 and m.items <= 95, "мелкий скелет: предмет около 3%% (%d из 2000)" % m.items)
	ok(absf(float(m.gold) / m.drops - 2.0) < 0.15, "мелкий скелет: золото 1–3, в среднем около 2 (%.2f)" % (float(m.gold) / m.drops))
	ok(float(e.gold) / e.drops > 10.5 and float(e.gold) / e.drops < 12.5, "усиленный воин: золото 8–15, в среднем около 11,5 (%.2f)" % (float(e.gold) / e.drops))
	ok(absf(100.0 * m.health / m.drops - 5.0) < 1.6 and absf(100.0 * m.mana / m.drops - 5.0) < 1.6, "мелкий скелет: зелья около 5%")
	ok(absf(100.0 * e.health / e.drops - 25.0) < 6.0 and absf(100.0 * e.buff / e.drops - 20.0) < 6.0, "усиленный воин: зелье здоровья около 25%, усиление около 20%")
	ok(stats["skeleton_warrior"].items < 100 and stats["no_such_enemy"].items < 100, "воин и неизвестный враг — таблица common_enemy (предметов %d и %d)" % [stats["skeleton_warrior"].items, stats["no_such_enemy"].items])
	ok(m.coins <= m.gold and e.coins <= 5 * e.drops, "монет не больше золота и не больше 5 на смерть")

	print("== Песочница: зерно")
	setup_loot(scene, 777, 20)
	for i in 30:
		loot.DropFor("elite_warrior", far)
	await frames(1)
	var sig_a := signature(loot)
	setup_loot(scene, 777, 20)
	for i in 30:
		loot.DropFor("elite_warrior", far)
	await frames(1)
	var sig_b := signature(loot)
	setup_loot(scene, 778, 20)
	for i in 30:
		loot.DropFor("elite_warrior", far)
	await frames(1)
	var sig_c := signature(loot)
	ok(sig_a != "" and sig_a == sig_b, "одно зерно и одни смерти — та же добыча (%d объектов)" % loot.GetPickups().size())
	ok(sig_a != sig_c, "другое зерно — другая добыча")
	ok(loot.Seed == 778, "Seed = 778")

	print("== Песочница: отложенная раскладка и ClearArena")
	setup_loot(scene, 1, 20)
	loot.DropFor("elite_warrior", far)
	ok(loot.GetPickups().size() == 0, "в кадре смерти объектов ещё нет (раскладка в конце кадра)")
	loot.ClearArena()
	await frames(2)
	ok(loot.GetPickups().size() == 0 and scene.get_node("Pickups").get_child_count() == 0, "ClearArena отменил отложенную раскладку")
	loot.DropFor("elite_warrior", far)
	await frames(1)
	var spread: Array = loot.GetPickups()
	var min_d := 100.0
	for i in spread.size():
		for j in range(i + 1, spread.size()):
			min_d = minf(min_d, spread[i].global_position.distance_to(spread[j].global_position))
	ok(spread.size() >= 2 and min_d > 0.5, "объекты одного выпадения разложены с разбросом: %d шт., мин. расстояние %.2f м" % [spread.size(), min_d])
	ok(spread.all(func(p): return p.collision_layer == 32 and p.collision_mask == 2), "слой pickup (32), маска hero (2)")

	print("== Песочница: монеты")
	setup_loot(scene, 5, 20)
	var gold_signals := []
	loot.GoldChanged.connect(func(t): gold_signals.append(t))
	loot.DropFor("skeleton_minion", far_point(hero, 12.0))
	await frames(1)
	var far_coins := of_kind(loot, COIN)
	await frames(60)
	ok(far_coins.size() > 0 and far_coins.all(func(c): return is_instance_valid(c) and not c.IsFlying), "монеты в 12 м не летят к герою (%d шт.)" % far_coins.size())
	var far_gold := 0
	for c in far_coins:
		far_gold += c.Gold
	scene.DropInFront("skeleton_minion")
	await frames(1)
	var near_coins := of_kind(loot, COIN).filter(func(c): return not far_coins.has(c))
	var near_gold := 0
	for c in near_coins:
		near_gold += c.Gold
	var flew := false
	for i in 120:
		for c in near_coins:
			if is_instance_valid(c) and c.IsFlying:
				flew = true
		await physics_frame
	ok(near_coins.size() > 0 and flew, "монеты в 3 м летят к герою (%d шт., %d золота)" % [near_coins.size(), near_gold])
	ok(near_coins.all(func(c): return not is_instance_valid(c)), "все ближние монеты подобраны")
	ok(loot.GoldCollected == near_gold and loot.RunGold == near_gold, "золото захода = подобранному: %d (RunGold %d)" % [loot.GoldCollected, loot.RunGold])
	ok(gold_signals.size() > 0 and gold_signals[-1] == near_gold, "GoldChanged пришёл, последний итог %s" % str(gold_signals.back() if gold_signals.size() > 0 else -1))
	for c in far_coins:
		if is_instance_valid(c):
			put_on(c, hero)
	await frames(3)
	ok(loot.GoldCollected == near_gold + far_gold, "дальние монеты, поставленные на героя, тоже подобраны: %d" % loot.GoldCollected)

	print("== Песочница: запас объектов (элита вдали)")
	setup_loot(scene, 31337, 20)
	var guard := 0
	while (of_kind(loot, HEALTH).size() < 2 or of_kind(loot, MANA).size() < 1 or buff_of(loot, SPEED).size() < 2
			or buff_of(loot, DOUBLE_DAMAGE).size() < 2 or of_kind(loot, ITEM).size() < 1) and guard < 200:
		loot.DropFor("elite_warrior", far_point(hero, 12.0 + (guard % 5)))
		await frames(1)
		guard += 1
	ok(guard < 200, "набрали зелья, усиления и предмет за %d смертей элиты" % guard)
	# Монеты не мешают: убираем их из счёта, просто не трогаем — они в 12+ м и не летят.

	print("== Песочница: зелье здоровья")
	var health: Node = hero.Health
	ok(health.Current == health.MaxHealth and health.MaxHealth == 100.0, "HP героя полное: %s/%s" % [health.Current, health.MaxHealth])
	var potions := of_kind(loot, HEALTH)
	var p1: Node = potions[0]
	var p2: Node = potions[1]
	put_on(p1, hero)
	await frames(4)
	ok(is_instance_valid(p1) and loot.GetPickups().has(p1) and p1.IsTouched, "при полном здоровье зелье не подобрано и лежит на герое")
	health.TakeDamage(50.0)
	await frames(2)
	ok(not is_instance_valid(p1) or not loot.GetPickups().has(p1), "урон, герой стоит на зелье — зелье подобрано без нового входа")
	ok(is_equal_approx(health.Current, 75.0), "зелье лечит 25%% максимума: 50 → %s" % health.Current)
	health.TakeDamage(30.0)
	put_on(p2, hero)
	await frames(4)
	ok(is_equal_approx(health.Current, 70.0), "второе зелье при входе: 45 → %s" % health.Current)
	health.Restore()

	print("== Песочница: зелье маны")
	var mana_signals := []
	loot.ManaPotionPicked.connect(func(f): mana_signals.append(f))
	put_on(of_kind(loot, MANA)[0], hero)
	await frames(4)
	ok(mana_signals.size() == 1 and is_equal_approx(mana_signals[0], 0.25), "зелье маны подобрано, ManaPotionPicked(0.25): %s" % str(mana_signals))

	print("== Песочница: усиление скорости")
	var stats_block = hero.Stats
	var started := []
	var ended := []
	loot.BuffStarted.connect(func(k, d): started.append([k, d]))
	loot.BuffEnded.connect(func(k): ended.append(k))
	var base_speed: float = stats_block.GetStat(MOVE_SPEED)
	var dist_plain: float = await measure_run(hero)
	var speeds := buff_of(loot, SPEED)
	put_on(speeds[0], hero)
	await frames(3)
	ok(is_equal_approx(stats_block.GetStat(MOVE_SPEED), base_speed * 1.5), "MoveSpeed %s → %s (+50%%)" % [base_speed, stats_block.GetStat(MOVE_SPEED)])
	ok(started.size() == 1 and started[0][0] == SPEED and is_equal_approx(started[0][1], 10.0), "BuffStarted(Speed, 10): %s" % str(started))
	var dist_fast: float = await measure_run(hero)
	ok(dist_fast > dist_plain * 1.4, "герой бежит быстрее: %.2f м против %.2f м за 0,5 с" % [dist_fast, dist_plain])
	var t0 := 0
	while loot.BuffTimeLeft(SPEED) > 5.0 and t0 < 1000:
		await physics_frame
		t0 += 1
	put_on(speeds[1], hero)
	await frames(2)
	ok(loot.BuffTimeLeft(SPEED) > 9.9, "второй подбор продлевает таймер до 10 с: %.2f" % loot.BuffTimeLeft(SPEED))
	ok(is_equal_approx(stats_block.GetStat(MOVE_SPEED), base_speed * 1.5), "модификатор не удвоился: MoveSpeed %s" % stats_block.GetStat(MOVE_SPEED))
	ok(started.size() == 2 and ended.size() == 0, "второй BuffStarted, BuffEnded ещё не было")
	var n := 0
	while ended.size() == 0 and n < 1200:
		await physics_frame
		n += 1
	ok(ended == [SPEED] and absf(n / 60.0 - 10.0) < 0.15, "усиление кончилось через %.2f с после продления" % (n / 60.0))
	ok(is_equal_approx(stats_block.GetStat(MOVE_SPEED), base_speed), "MoveSpeed вернулась: %s" % stats_block.GetStat(MOVE_SPEED))

	print("== Песочница: двойной урон и смерть героя")
	var melee0: float = stats_block.GetStat(MELEE_POWER)
	# Мишень перед героем: удар мечом без усиления и с ним, отношение урона (без учёта крита) ровно 2.
	var dummy := make_dummy(scene, hero.global_position - hero.global_basis.z * 1.4)
	var crit_mult: float = load("res://data/stats/combat_rules.tres").CritMultiplier
	var plain_hit: float = await sword_hit(hero, crit_mult)
	var dd_pick: Node = buff_of(loot, DOUBLE_DAMAGE)[0]
	dd_pick.global_position = hero.global_position
	put_on(dd_pick, hero)
	await frames(3)
	ok(is_equal_approx(stats_block.GetStat(DAMAGE_BONUS), 1.0) and is_equal_approx(stats_block.GetStat(MELEE_POWER), melee0)
		and is_equal_approx(stats_block.GetStat(RANGED_POWER), 0.0),
		"DamageBonus 0 → %s, MeleePower не изменилась (%s)" % [stats_block.GetStat(DAMAGE_BONUS), stats_block.GetStat(MELEE_POWER)])
	var buffed_hit: float = await sword_hit(hero, crit_mult)
	ok(plain_hit > 0.0 and is_equal_approx(buffed_hit / plain_hit, 2.0),
		"удар мечом при Силе 10 (MeleePower %s): %.3f → %.3f, ×%.4f" % [melee0, plain_hit, buffed_hit, buffed_hit / maxf(plain_hit, 0.0001)])
	var guard_dd := 0
	while buff_of(loot, DOUBLE_DAMAGE).size() == 0 and guard_dd < 200:
		loot.DropFor("elite_warrior", far_point(hero, 10.0))
		await frames(1)
		guard_dd += 1
	put_on(buff_of(loot, DOUBLE_DAMAGE)[0], hero)
	await frames(3)
	ok(is_equal_approx(stats_block.GetStat(DAMAGE_BONUS), 1.0) and loot.BuffTimeLeft(DOUBLE_DAMAGE) > 9.9,
		"второй подбор продлевает, а не удваивает: DamageBonus %s, осталось %.2f с" % [stats_block.GetStat(DAMAGE_BONUS), loot.BuffTimeLeft(DOUBLE_DAMAGE)])
	dummy.queue_free()
	ended.clear()
	health.TakeDamage(1000.0)
	await frames(2)
	ok(ended == [DOUBLE_DAMAGE] and is_equal_approx(stats_block.GetStat(DAMAGE_BONUS), 0.0), "смерть героя снимает усиление: BuffEnded %s, DamageBonus %s" % [str(ended), stats_block.GetStat(DAMAGE_BONUS)])
	var guard_dd2 := 0
	while buff_of(loot, DOUBLE_DAMAGE).size() == 0 and guard_dd2 < 200:
		loot.DropFor("elite_warrior", far_point(hero, 10.0))
		await frames(1)
		guard_dd2 += 1
	var dd2: Node = buff_of(loot, DOUBLE_DAMAGE)[0]
	put_on(dd2, hero)
	await frames(4)
	ok(is_instance_valid(dd2) and loot.GetPickups().has(dd2), "мёртвый герой ничего не подбирает")
	health.Restore()
	await frames(4)

	print("== Песочница: предмет")
	var picked := []
	loot.ItemPicked.connect(func(nm, r, _named, icon): picked.append([nm, r, icon]))
	var item: Node = of_kind(loot, ITEM)[0]
	var item_id: String = item.ItemBaseId
	var item_rarity: int = item.ItemRarity
	put_on(item, hero)
	await frames(4)
	ok(loot.RunItemCount == 1 and loot.GetRunItemIds()[0] == item_id, "предмет %s в рюкзаке захода" % item_id)
	ok(picked.size() == 1 and picked[0][0] == display_name(item_id) and picked[0][1] == item_rarity, "ItemPicked(%s, %d): название %s" % [item_id, item_rarity, picked[0][0] if picked.size() > 0 else "?"])
	ok(picked.size() == 1 and picked[0][2] != null and picked[0][2] == base_icon(item_id), "ItemPicked(%s): значок базы" % item_id)
	ok(loot.FreeItemSlots == 19, "свободно 19 мест")

	print("== Песочница: новый заход (R)")
	put_on(buff_of(loot, SPEED)[0] if buff_of(loot, SPEED).size() > 0 else buff_of(loot, DOUBLE_DAMAGE)[0], hero)
	await frames(3)
	ok(loot.BuffTimeLeft(SPEED) > 0.0 or loot.BuffTimeLeft(DOUBLE_DAMAGE) > 0.0, "перед перезапуском действует усиление")
	var press := InputEventKey.new()
	press.keycode = KEY_R
	press.pressed = true
	Input.parse_input_event(press)
	await frames(3)
	ok(loot.GetPickups().size() == 0 and scene.get_node("Pickups").get_child_count() == 0, "перезапуск: арена чистая")
	ok(loot.BuffTimeLeft(SPEED) == 0.0 and loot.BuffTimeLeft(DOUBLE_DAMAGE) == 0.0
		and is_equal_approx(stats_block.GetStat(MOVE_SPEED), base_speed) and is_equal_approx(stats_block.GetStat(DAMAGE_BONUS), 0.0),
		"перезапуск: усиления сняты, характеристики базовые")
	ok(loot.RunItemCount == 0 and loot.GoldCollected == 0, "перезапуск: добыча захода пуста")

# Бег вправо 0,5 с: сколько метров прошёл герой.
func measure_run(hero: Node3D) -> float:
	var start := hero.global_position
	Input.action_press("move_right")
	await frames(30)
	Input.action_release("move_right")
	var d := hero.global_position.distance_to(start)
	await frames(30)
	# Назад, чтобы не упереться в стену при следующем замере.
	Input.action_press("move_left")
	await frames(30)
	Input.action_release("move_left")
	await frames(20)
	return d

# ---------------------------------------------------------------- Главная сцена

func kill_wave_enemies(scene: Node) -> void:
	for e in scene.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			h.TakeDamage(1000000.0)

func pick_all_near(loot: Node, hero: Node3D, radius: float) -> void:
	for p in loot.GetPickups():
		if is_instance_valid(p) and p.global_position.distance_to(hero.global_position) < radius:
			put_on(p, hero)
	await frames(4)

# ПРАВКА ПАЧКИ 1 ШАГА 8: бот не берёт «Запас здоровья» (пересчёт максимума снимает бессмертие 1e6)
# и «Дополнительную жизнь» (перехватывает смерть); иначе первая карточка.
func bot_pick(r: Node) -> String:
	for a in r.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life":
			return a.Id
	return r.CurrentChoice[0].Id

# ПРАВКА ШАГА 8: выборы способностей в перерыве делает бот (первая карточка).
func finish_choices(rc: Node) -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(bot_pick(rc))
		await frames(1)

func main_checks() -> void:
	print("== Главная сцена: победа")
	var before := session_profile()
	var gold0: int = int(before.get("gold", 0))
	var bp0: int = before.get("backpack", []).size()
	print("  профиль до: золото %d, предметов %d" % [gold0, bp0])

	var scene: Node = await load_scene(MAIN, {"_lootSeed": 4242})
	var loot: Node = scene.get_node("LootController")
	var hero: Node3D = scene.get_node("Hero")
	var rc: Node = scene.get_node("Run")
	var hud: Node = scene.get_node("HudRoot")
	ok(loot.IsSetUp and loot.Seed == 4242 and loot.Tier == 1, "добыча настроена: зерно 4242, ступень 1")
	ok(loot.FreeItemSlots == 20 - bp0, "мест в рюкзаке захода = свободным в профиле: %d" % loot.FreeItemSlots)
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()

	var died := []
	rc.EnemyDied.connect(func(id, pos): died.append([id, pos]))

	var picked := []
	loot.ItemPicked.connect(func(nm, r, _named, icon): picked.append([nm, r, icon]))
	loot.DropFor("elite_warrior", hero.global_position)
	await frames(1)
	await pick_all_near(loot, hero, 3.0)
	ok(picked.size() == 1, "предмет элиты, упавший рядом, подобран сразу")
	var item1: String = picked[-1][0] if picked.size() > 0 else "?"
	var rarity1: int = picked[-1][1] if picked.size() > 0 else 1
	ok(loot.RunItemCount == 1 and loot.GoldCollected > 0, "элита у героя: предмет %s и %d золота подобраны" % [item1, loot.GoldCollected])
	var toast: Node = hud.get_node("%LootToast")
	var names := ["Обычный", "Необычный", "Редкий", "Эпический"]
	ok(toast.IsShown and toast.Message == "Подобран: %s (%s)" % [item1, names[rarity1 - 1]], "HUD: «%s»" % toast.Message)
	ok(picked.size() > 0 and toast.ShownIcon != null and toast.ShownIcon == picked[-1][2], "HUD: значок подобранного предмета")
	ok(hud.get_node("%GoldCounter").Text == "Золото: %d" % loot.GoldCollected, "HUD: «%s»" % hud.get_node("%GoldCounter").Text)

	# Волны: убиваем всех, как в check_main_run5.
	var killed := 0
	# ПРАВКА ШАГА 8: перед волной 1 перерыв с выбором применяемой способности.
	if rc.State == 2 and rc.CurrentWave == 0:
		await finish_choices(rc)
		rc.StartNextWave()
		await frames(2)
	for wave in range(1, rc.TotalWaves + 1):
		var g := 0
		while rc.State == 1 and g < 3600:
			for e in scene.get_node("Enemies").get_children():
				var h = e.get_node_or_null("HealthComponent")
				if h != null and not h.IsDead:
					h.TakeDamage(1000000.0)
					killed += 1
			await physics_frame
			g += 1
		await frames(2)
		if rc.State == 2:
			await finish_choices(rc)  # ПРАВКА ШАГА 8
			rc.StartNextWave()
			await frames(2)
	ok(rc.State == 3, "заход выигран")
	ok(died.size() == killed and killed > 0, "EnemyDied на каждую смерть: %d из %d" % [died.size(), killed])
	# Шаг 7: в волнах все виды врагов; призванные боссом EnemyDied не дают.
	var kinds := {}
	for d in died: kinds[d[0]] = kinds.get(d[0], 0) + 1
	ok(kinds.keys().size() == 6 and kinds.get("skeleton_boss", 0) == 1 and kinds.get("elite_warrior", 0) == 2, "Id врагов в EnemyDied — все шесть видов: %s" % [kinds])
	var gold_won: int = loot.GoldCollected
	ok(loot.RunGold == 0 and loot.RunItemCount == 0, "после RunWon добыча захода забрана (RunGold %d, предметов %d)" % [loot.RunGold, loot.RunItemCount])
	var after_win := session_profile()
	ok(after_win.get("gold", 0) == gold0 + gold_won, "золото в профиле: %d + %d = %d" % [gold0, gold_won, after_win.get("gold", 0)])
	ok(after_win.get("backpack", []).size() == bp0 + 1 and display_name(after_win.backpack[-1].baseId) == item1 and int(after_win.backpack[-1].rarity) == rarity1,
		"предмет %s в рюкзаке профиля (%d предметов)" % [item1, after_win.get("backpack", []).size()])
	ok(loot.FreeItemSlots == 20 - bp0 - 1, "после переноса мест в рюкзаке захода: %d" % loot.FreeItemSlots)

	print("== Главная сцена: подбор после победы и перезапуск")
	loot.DropFor("elite_warrior", hero.global_position)
	await frames(1)
	await pick_all_near(loot, hero, 3.0)
	var item2: String = picked[-1][0]
	var gold_after_win: int = loot.GoldCollected - gold_won
	ok(loot.RunItemCount == 1 and gold_after_win > 0, "после победы подобраны предмет %s и %d золота" % [item2, gold_after_win])
	var lying_before_restart: int = loot.GetPickups().size()
	hud.get_node("%RestartButton").pressed.emit()
	await frames(5)
	scene = current_scene
	loot = scene.get_node("LootController")
	hero = scene.get_node("Hero")
	hud = scene.get_node("HudRoot")
	var after_restart := session_profile()
	ok(after_restart.get("gold", 0) == gold0 + gold_won + gold_after_win, "перезапуск перенёс золото после победы: %d" % after_restart.get("gold", 0))
	ok(after_restart.get("backpack", []).size() == bp0 + 2 and display_name(after_restart.backpack[-1].baseId) == item2, "перезапуск перенёс предмет %s, всего +2, без повторов" % item2)
	ok(lying_before_restart > 0 and loot.GetPickups().size() == 0 and scene.get_node("Pickups").get_child_count() == 0, "новый заход: лежавшее (%d) убрано" % lying_before_restart)
	ok(loot.GoldCollected == 0 and loot.FreeItemSlots == 20 - bp0 - 2, "новый заход: золото 0, мест %d" % loot.FreeItemSlots)
	ok(hud.get_node("%GoldCounter").Text == "Золото: 0" and hud.get_node("%BuffIcons").ShownCount == 0, "HUD нового захода: золото 0, значков нет")

	print("== Главная сцена: рюкзак полон")
	setup_loot(scene, 99, 0)
	var full := []
	loot.BackpackFull.connect(func(): full.append(1))
	loot.DropFor("elite_warrior", hero.global_position)
	await frames(1)
	var stuck: Node = of_kind(loot, ITEM)[0]
	put_on(stuck, hero)
	await frames(4)
	toast = hud.get_node("%LootToast")
	ok(full.size() >= 1 and is_instance_valid(stuck) and loot.GetPickups().has(stuck) and loot.RunItemCount == 0, "предмет при полном рюкзаке лежит, BackpackFull пришёл")
	ok(toast.IsShown and toast.Message == "Рюкзак полон", "HUD: «%s»" % toast.Message)
	await frames(170)
	ok(not toast.IsShown, "подсказка скрылась через ~2,5 с")
	await pick_all_near(loot, hero, 3.0)
	var buffs_shown: int = hud.get_node("%BuffIcons").ShownCount
	var speed_left: float = loot.BuffTimeLeft(SPEED) + loot.BuffTimeLeft(DOUBLE_DAMAGE)
	ok((buffs_shown > 0) == (speed_left > 0.0), "значки усилений в HUD: %d" % buffs_shown)

	print("== Главная сцена: смерть героя с лежащей добычей")
	setup_loot(scene, 4243, 20 - bp0 - 2)
	var before_death := session_profile()
	var picked3 := []
	loot.ItemPicked.connect(func(nm, r, _named, _icon): picked3.append(nm))
	loot.DropFor("elite_warrior", hero.global_position)
	await frames(1)
	await pick_all_near(loot, hero, 3.0)
	var item3: String = picked3[-1] if picked3.size() > 0 else "?"
	var picked_gold: int = loot.GoldCollected
	ok(loot.RunItemCount == 1, "подобран предмет %s и %d золота" % [item3, picked_gold])
	# Усиление перед смертью — чтобы проверить снятие.
	var guard := 0
	while buff_of(loot, SPEED).size() == 0 and guard < 100:
		loot.DropFor("elite_warrior", far_point(hero, 10.0))
		await frames(1)
		guard += 1
	var lying_items := of_kind(loot, ITEM)
	var lying_gold := 0
	for c in of_kind(loot, COIN):
		lying_gold += c.Gold
	put_on(buff_of(loot, SPEED)[0], hero)
	await frames(3)
	var base_speed: float = 6.0
	ok(is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), base_speed * 1.5) and hud.get_node("%BuffIcons").GetIconText(SPEED).begins_with("Скорость: "),
		"усиление скорости действует, HUD: «%s»" % hud.get_node("%BuffIcons").GetIconText(SPEED))
	# Значок берёт секунды из модели: после 2 с число совпадает с BuffTimeLeft, на паузе дерева оба стоят.
	await frames(120)
	var icons: Node = hud.get_node("%BuffIcons")
	var left: float = loot.BuffTimeLeft(SPEED)
	ok(icons.GetIconText(SPEED) == "Скорость: %d с" % int(ceil(left)), "значок по модели: «%s», осталось %.2f с" % [icons.GetIconText(SPEED), left])
	var text_before: String = icons.GetIconText(SPEED)
	paused = true
	for i in 150:
		await process_frame
	ok(is_equal_approx(loot.BuffTimeLeft(SPEED), left) and icons.GetIconText(SPEED) == text_before,
		"пауза: таймер %.2f → %.2f, значок «%s» → «%s»" % [left, loot.BuffTimeLeft(SPEED), text_before, icons.GetIconText(SPEED)])
	paused = false
	await frames(2)
	hero.Health.TakeDamage(1000000.0)
	await frames(3)
	rc = scene.get_node("Run")
	ok(rc.State == 4, "заход проигран")
	ok(is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), base_speed) and hud.get_node("%BuffIcons").ShownCount == 0, "смерть сняла усиление и значок")
	var after_death := session_profile()
	ok(after_death.get("gold", 0) == before_death.get("gold", 0) + picked_gold, "после поражения перенесено подобранное золото: +%d" % picked_gold)
	ok(after_death.get("backpack", []).size() == before_death.get("backpack", []).size() + 1 and display_name(after_death.backpack[-1].baseId) == item3, "после поражения перенесён подобранный предмет %s" % item3)
	ok(lying_items.size() > 0 and lying_items.all(func(p): return is_instance_valid(p)), "лежащие предметы (%d) и монеты (%d золота) остались на арене" % [lying_items.size(), lying_gold])
	put_on(lying_items[0], hero)
	for c in of_kind(loot, COIN):
		put_on(c, hero)
	await frames(4)
	ok(loot.RunItemCount == 0 and loot.RunGold == 0 and is_instance_valid(lying_items[0]), "мёртвый герой лежащее не подбирает")
	hud.get_node("%RestartButton").pressed.emit()
	await frames(5)
	var after_lost_restart := session_profile()
	ok(after_lost_restart.get("gold", 0) == after_death.get("gold", 0) and after_lost_restart.get("backpack", []).size() == after_death.get("backpack", []).size(),
		"перезапуск после поражения ничего не добавил: лежавшее не перенесено")
	scene = current_scene
	ok(scene.get_node("Pickups").get_child_count() == 0 and is_equal_approx(scene.get_node("Hero").Stats.GetStat(MOVE_SPEED), base_speed), "новый заход: арена пуста, скорость базовая")


# Значок базы из данных: его шлёт LootController.ItemPicked для обычного предмета.
func base_icon(base_id: String) -> Texture2D:
	var db = load("res://data/items/item_database.tres")
	for b in db.Bases:
		if b.Id == base_id:
			return b.Icon
	return null

# Название базы для интерфейса (как шлёт LootController.ItemPicked): DisplayName, а без него — Id.
func display_name(base_id: String) -> String:
	var db = load("res://data/items/item_database.tres")
	for b in db.Bases:
		if b.Id == base_id:
			return b.DisplayName if b.DisplayName != "" else base_id
	return base_id


# Мишень на слое зон врагов: здоровье, зона получения урона, без брони.
func make_dummy(scene: Node, pos: Vector3) -> Node3D:
	var root := Node3D.new()
	root.name = "DamageDummy"
	var health: Node = load("res://shared/components/HealthComponent.cs").new()
	health.name = "HealthComponent"
	health.set("MaxHealth", 100000.0)
	root.add_child(health)
	var hurtbox: Area3D = load("res://shared/components/HurtboxComponent.cs").new()
	hurtbox.name = "HurtboxComponent"
	hurtbox.set("_health", health)
	hurtbox.collision_layer = 16
	var shape := CollisionShape3D.new()
	var sphere := SphereShape3D.new()
	sphere.radius = 0.8
	shape.shape = sphere
	shape.position = Vector3(0, 1.0, 0)
	hurtbox.add_child(shape)
	root.add_child(hurtbox)
	scene.add_child(root)
	root.global_position = pos
	return root

# Один удар мечом героя по мишени: урон без крита (критический делится на множитель крита).
func sword_hit(hero: Node, crit_mult: float) -> float:
	var hits := []
	var cb := func(_t, dmg, crit): hits.append(dmg / crit_mult if crit else dmg)
	hero.DamageDealt.connect(cb)
	var started: bool = hero.TryAttack()
	var n := 0
	while hits.size() == 0 and n < 180:
		await physics_frame
		n += 1
	hero.DamageDealt.disconnect(cb)
	await frames(90)
	if not started or hits.size() == 0:
		return 0.0
	return hits[0]

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
