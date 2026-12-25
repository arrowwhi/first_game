extends SceneTree
# Проверка шага 13, этап 2: топор (воин) и арбалет (лучник), стартовые характеристики классов (DESIGN.md, 6.6).
# Запуск из корня репозитория: godot-mono --headless --path . --fixed-fps 60 -s checks/weapons/axe_crossbow.gd [-- --only=<раздел>]
#   stats    — новая игра каждым классом: 10 в главной характеристике класса, остальные 0, производные от них;
#   equip    — топор надевается только воином, арбалет только лучником, чужому отказ WrongClass,
#              в инвентаре лагеря — «Не тот класс:»;
#   change   — смена класса: база следует за классом, разложенные очки возвращаются;
#   save     — сохранение версии 3 и перевод версии 1 (маг по посоху) дают базу класса;
#   run      — заход лучником с арбалетом и воином с топором: оружие и модель в руке, клип атаки, урон по врагу
#              по формуле, характеристики героя = профиль (база класса);
#   abilities — ability_test.tscn: широкий замах и отбрасывание с топором, пробивание, рикошет и раздвоение с арбалетом.
# Пробы: app/probes/ClassProbe.cs (профиль Session), features/dev_tools/probes/AbilityProbe.cs (бой).
# Настоящий user://save.json не трогается: путь Session подменён.

const ABILITY_SCENE := "res://features/dev_tools/ability_test.tscn"
const AXE := "res://data/weapons/axe.tres"
const CROSSBOW := "res://data/weapons/crossbow.tres"
const EQUIPMENT := 0
const BACKPACK := 1
const W1 := 1
const W2 := 2
const WARRIOR := "warrior"
const ARCHER := "archer"
const MAGE := "mage"
const STR := 1
const AGI := 2
const INT := 3
const END := 4
const MAX_HEALTH := 10
const MAX_MANA := 12
const ARMOR := 14
const ATTACK_SPEED := 16
const CRIT := 17
const MELEE_POWER := 18
const RANGED_POWER := 19
const MAGIC_POWER := 20
const SHIELD_DURABILITY := 21
const HOLD := "Model/Rig/Skeleton3D/handslot_r/WeaponHold"

var base_dir := checks_tmp("axe_crossbow")
var failures := 0
var checks := 0
var only := ""
var session
var router
var probe
var helper: Node
var keep_hero = null

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--only="):
			only = arg.substr(7)
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func near(a: float, b: float, eps := 1e-3) -> bool:
	return absf(a - b) <= eps

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func _physics_process(_delta: float) -> bool:
	# Герой захода не умирает: враги волны бьют его, пока сценарий целится.
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e8:
		keep_hero.Health.SetMaxHealth(1e9)
		keep_hero.Health.Restore()
	return false

func fresh_save(name: String) -> String:
	var path := base_dir + "/" + name + ".json"
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	session.SavePath = path
	return path

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

func bases() -> Array:
	return [probe.BaseStat(session, STR), probe.BaseStat(session, AGI), probe.BaseStat(session, INT), probe.BaseStat(session, END)]

func run() -> void:
	root.size = Vector2i(1152, 648)
	await process_frame
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	probe = load("res://app/probes/ClassProbe.cs").new()
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)
	fresh_save("start")
	for sec in ["stats", "equip", "change", "save", "run", "abilities"]:
		if only == "" or only == sec:
			await call("sec_" + sec)
	print("== Итог")
	ok(FileAccess.file_exists(user_save) == user_save_existed, "настоящий user://save.json не создан и не удалён")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	keep_hero = null
	if current_scene != null:
		current_scene.queue_free()
	await frames(5)
	quit(1 if failures > 0 else 0)

# ---------- Стартовые характеристики ----------

func sec_stats() -> void:
	print("== Стартовые характеристики классов")
	var expected := {WARRIOR: [10.0, 0.0, 0.0, 0.0], ARCHER: [0.0, 10.0, 0.0, 0.0], MAGE: [0.0, 0.0, 10.0, 0.0]}
	for cls in [WARRIOR, ARCHER, MAGE]:
		fresh_save("stats_%s" % cls)
		session.NewGame(cls)
		ok(bases() == expected[cls], "класс %s: базы Сила/Ловкость/Интеллект/Выносливость %s" % [cls, bases()])
		ok(probe.StartingPrimary(session, STR) == expected[cls][0] and probe.StartingPrimary(session, INT) == expected[cls][2],
			"класс %s: стартовая база профиля из данных класса" % cls)
		# Производные от главной (hero_stat_rules.tres): по 0,02 силы оружия за единицу, Ловкость — 0,01 скорости атаки,
		# Интеллект — 5 маны. Здоровье от Выносливости, у всех 100.
		var main_power := {WARRIOR: MELEE_POWER, ARCHER: RANGED_POWER, MAGE: MAGIC_POWER}
		ok(near(probe.Stat(session, main_power[cls]), 0.2), "класс %s: сила своего типа оружия 0,2 (%s)" % [cls, probe.Stat(session, main_power[cls])])
		for other in [MELEE_POWER, RANGED_POWER, MAGIC_POWER]:
			if other != main_power[cls]:
				ok(near(probe.Stat(session, other), 0.0), "класс %s: сила чужого типа %d — 0" % [cls, other])
		ok(near(probe.Stat(session, MAX_HEALTH), 100.0), "класс %s: здоровье 100 (%s)" % [cls, probe.Stat(session, MAX_HEALTH)])
		ok(near(probe.Stat(session, MAX_MANA), 100.0 if cls == MAGE else 50.0), "класс %s: мана %s" % [cls, probe.Stat(session, MAX_MANA)])
		ok(near(probe.Stat(session, ATTACK_SPEED), 1.1 if cls == ARCHER else 1.0), "класс %s: скорость атаки %s" % [cls, probe.Stat(session, ATTACK_SPEED)])

# ---------- Надеть: только свой класс ----------

func sec_equip() -> void:
	print("== Топор и арбалет надеваются только своим классом")
	var cases := [
		[WARRIOR, "axe", "None"], [WARRIOR, "crossbow", "WrongClass"],
		[ARCHER, "crossbow", "None"], [ARCHER, "axe", "WrongClass"],
		[MAGE, "axe", "WrongClass"], [MAGE, "crossbow", "WrongClass"],
	]
	for c in cases:
		fresh_save("equip")
		session.NewGame(c[0])
		var got: String = probe.EquipNew(session, c[1], W2)
		ok(got == c[2], "класс %s, %s во второе место: %s" % [c[0], c[1], got])
		var kit: String = probe.Kit(session)
		ok(kit.contains("Weapon2=" + c[1]) == (c[2] == "None"), "класс %s: надето «%s»" % [c[0], kit])
	# Топор в первое место воина: меч уходит в рюкзак.
	fresh_save("equip")
	session.NewGame(WARRIOR)
	ok(probe.EquipNew(session, "axe", W1) == "None" and probe.Kit(session) == "Weapon1=axe,Shield=wooden_shield" and probe.Bag(session) == "sword",
		"топор вместо меча: надето «%s», в рюкзаке «%s»" % [probe.Kit(session), probe.Bag(session)])

	print("== Инвентарь лагеря: арбалет у воина")
	fresh_save("inventory")
	session.NewGame(WARRIOR)
	probe.AddToBag(session, "crossbow")
	var camp: Node = await go(router.GoToCamp)
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	var from := Vector2i(BACKPACK, probe.BagIndexOf(session, "crossbow"))
	var w2 := Vector2i(EQUIPMENT, W2)
	inv.CellAt(w2).Dropped.emit(from, w2)
	await frames(1)
	ok(inv.StatusText.begins_with("Не тот класс:") and inv.StatusText.contains("для класса Лучник"), "арбалет воину: " + inv.StatusText)
	ok(probe.Kit(session) == "Weapon1=sword,Shield=wooden_shield", "второе место пусто: %s" % probe.Kit(session))
	probe.AddToBag(session, "axe")
	var axe_from := Vector2i(BACKPACK, probe.BagIndexOf(session, "axe"))
	inv.CellAt(w2).Dropped.emit(axe_from, w2)
	await frames(1)
	ok(probe.Kit(session) == "Weapon1=sword,Weapon2=axe,Shield=wooden_shield", "топор воину надет перетаскиванием: %s (%s)" % [probe.Kit(session), inv.StatusText])
	await go(router.GoToMainMenu)

# ---------- Смена класса ----------

func sec_change() -> void:
	print("== Смена класса: база следует за классом")
	fresh_save("change")
	session.NewGame(WARRIOR)
	var points: int = probe.LevelUpAndAllocateAll(session, STR)
	ok(points > 0 and bases() == [10.0 + points, 0.0, 0.0, 0.0], "воин уровня 2: %d очков в Силу, базы %s" % [points, bases()])
	ok(probe.ChangeClass(session, ARCHER) == "Changed", "воин → лучник")
	ok(bases() == [0.0, 10.0, 0.0, 0.0] and probe.Unspent(session) == points and probe.Allocated(session, STR) == 0,
		"лучник: базы %s, очки вернулись (%d свободных)" % [bases(), probe.Unspent(session)])
	ok(near(probe.Stat(session, RANGED_POWER), 0.2) and near(probe.Stat(session, MELEE_POWER), 0.0), "лучник: сила дальнего боя 0,2, ближнего 0")
	ok(probe.ChangeClass(session, MAGE) == "Changed" and bases() == [0.0, 0.0, 10.0, 0.0], "лучник → маг без очков: базы %s" % [bases()])
	ok(near(probe.Stat(session, MAX_MANA), 100.0), "маг: мана 100")
	ok(probe.ChangeClass(session, WARRIOR) == "Changed" and bases() == [10.0, 0.0, 0.0, 0.0], "маг → воин: базы %s" % [bases()])

# ---------- Сохранение ----------

func sec_save() -> void:
	print("== Сохранение версии 3: база класса после загрузки")
	var path := fresh_save("v3_archer")
	session.NewGame(ARCHER)
	var points: int = probe.LevelUpAndAllocateAll(session, AGI)
	var before := bases()
	ok(session.Save(), "лучник с %d очками в Ловкости сохранён" % points)
	var text := FileAccess.get_file_as_string(path)
	ok(text.contains("\"version\": 3") and text.contains("\"class\": \"archer\""), "файл версии 3 с классом лучника")
	session.NewGame(WARRIOR)
	ok(bases() == [10.0, 0.0, 0.0, 0.0], "новая игра воином перед загрузкой")
	var loaded: String = probe.DoLoad(session)
	ok(loaded.begins_with("ok=True") and probe.Class(session) == ARCHER, "загружено: %s, класс %s" % [loaded, probe.Class(session)])
	ok(bases() == before and before == [0.0, 10.0 + points, 0.0, 0.0], "базы после загрузки %s = до сохранения %s" % [bases(), before])

	print("== Сохранение версии 1: маг по посоху")
	path = fresh_save("v1_mage")
	session.NewGame(MAGE)
	probe.LevelUpAndAllocate(session)  # одно очко в Силу
	probe.WriteVersion1(session, path, "staff", "", W1)
	session.NewGame(WARRIOR)
	loaded = probe.DoLoad(session)
	ok(loaded.begins_with("ok=True") and loaded.contains("ClassMissing") and probe.Class(session) == MAGE,
		"версия 1 с посохом в руках: %s, класс %s" % [loaded, probe.Class(session)])
	ok(bases() == [1.0, 0.0, 10.0, 0.0], "маг из версии 1: Интеллект 10 (база мага), Сила 1 — только очко, а не 10 воина: %s" % [bases()])

# ---------- Заход ----------

func dealt_damage(hero: Node) -> Array:
	var dealt := []
	hero.connect("DamageDealt", func(t, d, c): dealt.append([t, d, c]))
	return dealt

func start_run(cls: String, base_id: String) -> Node:
	fresh_save("run_%s" % base_id)
	session.NewGame(cls)
	ok(probe.EquipNew(session, base_id, W1) == "None", "%s надет в первое место класса %s" % [base_id, cls])
	var main: Node = await go(router.GoToRun)
	var rc: Node = main.get_node("Run")
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	rc.StartNextWave()
	await frames(3)
	main.get_node("Pickups").process_mode = Node.PROCESS_MODE_DISABLED
	return main

# Один враг волны — мишень на месте target: остальные убиты, у неё +2000 здоровья, кадр физики выключен.
func alive_enemies(main: Node) -> Array:
	var enemies: Array = []
	for e in main.get_tree().get_nodes_in_group("enemies"):
		if not e.IsDead:
			enemies.append(e)
	return enemies

func target_enemy(main: Node, target: Vector3) -> Node:
	# Враги волны появляются не сразу после её начала.
	await wait_until(func(): return alive_enemies(main).size() > 0, 60 * 10)
	var enemies := alive_enemies(main)
	if enemies.is_empty():
		return null
	var e = enemies[0]
	for other in enemies.slice(1):
		other.set_physics_process(false)
		other.global_position = Vector3(30, 0, 30)
	e.set_physics_process(false)
	helper.AddFlat(e.Stats, MAX_HEALTH, 2000.0)
	e.Health.Restore()
	e.global_position = target
	await frames(2)
	return e

func hit(hero: Node, e: Node, dealt: Array) -> bool:
	var n0 := dealt.size()
	for i in 240:
		if dealt.size() > n0:
			return true
		if not hero.Weapon.IsBusy:
			hero.AimAtWorldPoint(e.global_position + Vector3(0, 1, 0))
			hero.TryAttack()
		await physics_frame
	return dealt.size() > n0

func check_hand(hero: Node, def_id: String, model_file: String, clip: StringName) -> void:
	var model: Node3D = hero.get_node_or_null(HOLD + "/Weapon1Model")
	ok(model != null and model.scene_file_path.ends_with(model_file) and model.visible,
		"%s: модель %s видна под handslot_r/WeaponHold" % [def_id, model.scene_file_path if model != null else "нет"])
	if model != null:
		ok(model.transform.is_equal_approx(Transform3D.IDENTITY), "%s: модель в хвате без поворота и сдвига, как меч и лук" % def_id)
	var tree: AnimationTree = hero.get_node("AnimationTree")
	var node = tree.tree_root.get_node("AttackClip")
	ok(node.animation == clip and tree.has_animation(clip), "%s: клип атаки %s" % [def_id, node.animation])
	print("  INFO %s: клип %s, %.3f с" % [def_id, clip, tree.get_animation(clip).length])

func sec_run() -> void:
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	print("== Заход лучником с арбалетом")
	var main: Node = await start_run(ARCHER, "crossbow")
	main.add_child(helper)
	var hero: Node = main.get_node("Hero")
	keep_hero = hero
	ok(hero.GetWeapon(0).Def.Id == "crossbow" and hero.Weapon == hero.GetWeapon(0) and hero.GetWeapon(0).Def.Type == 2, "в руках арбалет (дальнобойное)")
	ok(near(hero.Stats.GetStat(AGI), 10.0) and near(hero.Stats.GetStat(STR), 0.0), "герой в заходе: Ловкость 10, Сила 0 (база лучника)")
	check_hand(hero, "crossbow", "crossbow_2handed.gltf", &"1H_Ranged_Shoot")
	helper.AddFlat(hero.Stats, CRIT, -10.0)
	var dealt := dealt_damage(hero)
	hero.global_position = Vector3.ZERO
	var e = await target_enemy(main, Vector3(0, 0, -7))
	ok(e != null, "мишень есть")
	if e != null:
		ok(await hit(hero, e, dealt), "болт попал во врага")
		var expected: float = hero.GetWeapon(0).Damage * (1.0 + hero.Stats.GetStat(RANGED_POWER)) * 100.0 / (100.0 + e.Stats.GetStat(ARMOR))
		ok(dealt.size() > 0 and near(dealt[-1][1], expected, 0.01) and not dealt[-1][2],
			"урон болта %s = 28 × (1 + %s) × 100/(100 + %s) = %s" % [dealt[-1][1] if dealt.size() > 0 else -1, hero.Stats.GetStat(RANGED_POWER), e.Stats.GetStat(ARMOR), expected])
	keep_hero = null
	await go(router.GoToMainMenu)

	print("== Заход воином с топором")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	main = await start_run(WARRIOR, "axe")
	main.add_child(helper)
	hero = main.get_node("Hero")
	keep_hero = hero
	ok(hero.GetWeapon(0).Def.Id == "axe" and hero.Weapon == hero.GetWeapon(0) and hero.GetWeapon(0).Def.Type == 1, "в руках топор (ближний бой)")
	ok(hero.Shield.IsEquipped and hero.Shield.Available, "щит воина доступен с топором")
	ok(near(hero.Stats.GetStat(STR), 10.0) and near(hero.Stats.GetStat(AGI), 0.0), "герой в заходе: Сила 10 (база воина)")
	check_hand(hero, "axe", "axe_1handed.gltf", &"1H_Melee_Attack_Chop")
	helper.AddFlat(hero.Stats, CRIT, -10.0)
	dealt = dealt_damage(hero)
	hero.global_position = Vector3.ZERO
	hero.rotation = Vector3.ZERO
	e = await target_enemy(main, Vector3(0, 0, -1.6))
	ok(e != null, "мишень есть")
	if e != null:
		ok(await hit(hero, e, dealt), "топор попал во врага")
		var expected: float = hero.GetWeapon(0).Damage * (1.0 + hero.Stats.GetStat(MELEE_POWER)) * 100.0 / (100.0 + e.Stats.GetStat(ARMOR))
		ok(dealt.size() > 0 and near(dealt[-1][1], expected, 0.01),
			"урон топора %s = 32 × (1 + %s) × 100/(100 + %s) = %s" % [dealt[-1][1] if dealt.size() > 0 else -1, hero.Stats.GetStat(MELEE_POWER), e.Stats.GetStat(ARMOR), expected])
		# Зона удара по дальности топора: ближний край 0,4 м, дальняя грань 2,1 м (у меча 1,9 м).
		ok(near(hero.GetWeapon(0).SwingSize.z, 1.7), "глубина зоны удара топора %s (2,1 − 0,4)" % hero.GetWeapon(0).SwingSize.z)
	keep_hero = null
	await go(router.GoToMainMenu)

# ---------- Способности оружия ----------

var scene: Node
var hero_a: Node
var ab: Node

func target(letter: String) -> Node3D:
	return scene.get_node("Target" + letter)

func tdmg(letter: String) -> float:
	return 1000.0 - target(letter).get_node("HealthComponent").Current

func park_targets() -> void:
	var i := 0
	for l in ["A", "B", "C", "D"]:
		target(l).global_position = Vector3(30 + 4 * i, 0, 30)
		target(l).get_node("HealthComponent").Restore()
		i += 1

func load_ability_scene() -> void:
	change_scene_to_file(ABILITY_SCENE)
	await frames(6)
	scene = current_scene
	hero_a = scene.get_node("Hero")
	ab = scene.get_node("Abilities")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	helper.AddFlat(hero_a.Stats, CRIT, -10.0)
	helper.AddFlat(hero_a.Stats, SHIELD_DURABILITY, 100000.0)
	helper.Watch(scene)
	helper.WatchShots(scene)
	helper.TrackProjectiles(scene)
	hero_a.Health.InvulnerableFor(100000.0)
	hero_a.set("_aimDeadZone", 100000.0)
	# Слот 1 — арбалет (в руках), слот 2 — топор.
	hero_a.SetWeaponInSlot(0, load(CROSSBOW))
	hero_a.SetWeaponInSlot(1, load(AXE))
	if hero_a.ActiveSlot != 0:
		hero_a.SwapWeapon()
	await frames(2)
	hero_a.global_position = Vector3.ZERO
	hero_a.rotation = Vector3.ZERO
	park_targets()

func hold(def_id: String) -> void:
	if hero_a.Weapon.Def.Id != def_id:
		hero_a.SwapWeapon()
		await frames(2)
	hero_a.rotation = Vector3.ZERO

func swing_once() -> bool:
	var axe = hero_a.Weapon
	await wait_until(func(): return not axe.IsBusy, 120)
	await frames(30)
	var started: bool = axe.TryAttackAt(Vector3(0, 1, -5), Vector3(0, 0, -5))
	await frames(50)
	return started

func fire_and_wait(point: Vector3, frames_after := 90) -> bool:
	var l0: int = helper.Launched
	var fired := false
	for i in 120:
		hero_a.AimAtWorldPoint(point)
		if hero_a.TryAttack():
			fired = true
			break
		await physics_frame
	await wait_until(func(): return helper.Launched > l0, 60)
	await frames(frames_after)
	return fired

func arrows() -> Array:
	var res := []
	for c in scene.get_node("Projectiles").get_children():
		if c.has_method("SetPierce") and not c.is_queued_for_deletion():
			res.append(c)
	return res

func sec_abilities() -> void:
	print("== Широкий замах с топором")
	await load_ability_scene()
	ok(hero_a.GetWeapon(0).Def.Id == "crossbow" and hero_a.GetWeapon(1).Def.Id == "axe", "в слотах арбалет и топор")
	ok(hero_a.get_node(HOLD + "/Weapon1Model").scene_file_path.ends_with("crossbow_2handed.gltf")
		and hero_a.get_node(HOLD + "/Weapon2Model").scene_file_path.ends_with("axe_1handed.gltf"), "модели обоих слотов под WeaponHold")
	await hold("axe")
	var axe = hero_a.Weapon
	ok(axe.Def.Id == "axe" and axe.ArcScale == 1.0, "топор в руках, множитель дуги 1")
	ok(hero_a.get_node(HOLD + "/Weapon2Model").visible and not hero_a.get_node(HOLD + "/Weapon1Model").visible, "видна только модель топора")
	target("A").global_position = Vector3(1.75, 0, -1.2)
	target("B").global_position = Vector3(0, 0, -2.9)
	await frames(2)
	ok(await swing_once(), "удар топором начат")
	var size0: Vector3 = axe.SwingSize
	ok(near(size0.z, 1.7) and near(size0.x, 2.0), "зона без способности %s: ширина как у меча, глубина 1,7 (дальность 2,1)" % size0)
	ok(tdmg("A") == 0.0 and tdmg("B") == 0.0, "без способности мишени сбоку и впереди не задеты (A %.1f, B %.1f)" % [tdmg("A"), tdmg("B")])
	ok(scene.TakeAbility("wide_swing") and scene.TakeAbility("wide_swing") and scene.TakeAbility("wide_swing"), "широкий замах взят трижды")
	ok(near(axe.ArcScale, 1.75) and near(axe.RangeScale, 1.75), "×1,75 на топоре")
	ok(await swing_once(), "удар")
	ok(axe.SwingSize.is_equal_approx(Vector3(size0.x * 1.75, size0.y, size0.z * 1.75)), "зона ×1,75: %s" % axe.SwingSize)
	ok(tdmg("A") > 0.0 and tdmg("B") > 0.0, "мишени сбоку и впереди задеты (A %.1f, B %.1f)" % [tdmg("A"), tdmg("B")])

	print("== Отбрасывание с топором")
	await load_ability_scene()
	await hold("axe")
	ok(scene.TakeAbility("knockback"), "отбрасывание взято")
	hero_a.global_position = Vector3(0, 0, 4)
	var e = scene.SpawnEnemyOfKind(0, Vector3(0, 0, 2.2))
	await frames(2)
	helper.AddFlat(e.Stats, MAX_HEALTH, 5000.0)
	e.Health.Restore()
	await frames(20)
	var hits0: int = helper.WeaponHits
	var k0: float = helper.Number(ab, "knockback", "KnockCount")
	var had_status := false
	for i in 200:
		if helper.KnockbackCount(e) > 0:
			had_status = true
		if helper.WeaponHits > hits0 and i > 60:
			break
		if not hero_a.Weapon.IsBusy:
			hero_a.AimAtWorldPoint(e.global_position + Vector3(0, 1, 0))
			hero_a.TryAttack()
		await physics_frame
	for i in 30:
		if helper.KnockbackCount(e) > 0:
			had_status = true
		await physics_frame
	ok(helper.WeaponHits > hits0, "топор попал (%d попаданий)" % (helper.WeaponHits - hits0))
	ok(had_status and helper.Number(ab, "knockback", "KnockCount") > k0, "враг отброшен ударом топора (отбросов %s)" % helper.Number(ab, "knockback", "KnockCount"))

	print("== Пробивание с арбалетом")
	await load_ability_scene()
	await hold("crossbow")
	for i in 3:
		target(["A", "B", "C"][i]).global_position = Vector3(0.27, 0, -6.0 - 2.0 * i)
	await frames(2)
	ok(await fire_and_wait(Vector3(0.27, 1, -30)), "болт без способности")
	var d0 := tdmg("A")
	ok(d0 > 0.0 and tdmg("B") == 0.0, "без пробивания: A %.2f, B не задета" % d0)
	ok(scene.TakeAbility("pierce"), "пробивание взято")
	park_targets()
	for i in 3:
		target(["A", "B", "C"][i]).global_position = Vector3(0.27, 0, -6.0 - 2.0 * i)
	await frames(30)
	helper.ResetProjectiles()
	ok(await fire_and_wait(Vector3(0.27, 1, -30)), "болт с пробиванием")
	ok(helper.ProjPierce.size() == 1 and helper.ProjPierce[0] == 2, "болту поставлено пробивание 2 (%s)" % [helper.ProjPierce])
	ok(near(tdmg("A"), d0) and near(tdmg("B"), d0) and near(tdmg("C"), d0), "A, B, C по %.2f" % d0)

	print("== Рикошет с арбалетом")
	await load_ability_scene()
	await hold("crossbow")
	ok(scene.TakeAbility("ricochet"), "рикошет взят")
	target("A").global_position = Vector3(0.27, 0, -6)
	target("B").global_position = Vector3(3.27, 0, -7)
	await frames(2)
	helper.ResetProjectiles()
	ok(await fire_and_wait(Vector3(0.27, 1, -20)), "болт с рикошетом")
	ok(helper.ProjRicochet.size() == 1 and helper.ProjRicochet[0] == 1, "болту поставлен 1 рикошет (%s)" % [helper.ProjRicochet])
	ok(tdmg("A") > 0.0 and near(tdmg("B"), tdmg("A")), "A %.2f → рикошет в B %.2f" % [tdmg("A"), tdmg("B")])

	print("== Раздвоение с арбалетом")
	await load_ability_scene()
	await hold("crossbow")
	ok(scene.TakeAbility("split_arrow"), "раздвоение взято")
	var shots := [0]
	hero_a.connect("ShotFired", func(_w, _p): shots[0] += 1)
	await wait_until(func(): return not hero_a.Weapon.IsBusy, 120)
	await frames(80)
	ok(hero_a.TryAttack(), "выстрел с раздвоением")
	await frames(30)
	var arr := arrows()
	ok(arr.size() == 2 and shots[0] == 1, "два болта (%d), ShotFired %d" % [arr.size(), shots[0]])
	var factor: float = load("res://data/abilities/split_arrow.tres").DamageFactor
	if arr.size() == 2:
		var a0: float = arr[0].get_node("HitboxComponent").Damage
		var a1: float = arr[1].get_node("HitboxComponent").Damage
		ok(is_equal_approx(min(a0, a1), max(a0, a1) * factor) and is_equal_approx(max(a0, a1), hero_a.Weapon.Damage),
			"урон второго болта %s = %s × %s" % [min(a0, a1), max(a0, a1), factor])
	await frames(90)
	await go(router.GoToMainMenu)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
