extends SceneTree

# Проверка ветки шага 9 «герой в заходе на профиле» на главной сцене.
# Проба: app/probes/ProfileRunProbe.cs. Запуск из корня репозитория:
#   godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
#   godot-mono --path . --fixed-fps 60 -s <этот файл> -- --shots=<папка>    # снимки из окна
# Session.Save не вызывается; в конце проверяется, что user://save.json не появился.

const MAIN := "res://app/main.tscn"
const ITEM := 5
const BUFF := 4
const SPEED := 2
# StatId
const STRENGTH := 1
const ENDURANCE := 4
const AGILITY := 2
const MAX_HEALTH := 10
const MOVE_SPEED := 15
const SHIELD_DURABILITY := 21
const MELEE_POWER := 18
const ARMOR := 14
const INTELLIGENCE := 3
const MAX_MANA := 12
const MANA_REGEN := 13
const CRIT := 17
const AMULET := 7
# EquipSlot
const W1 := 1
const W2 := 2
const SHIELD := 3
# Rarity
const COMMON := 1
const UNCOMMON := 2
const RARE := 3
const EPIC := 4

var failures := 0
var checks := 0
var probe
var db: Resource
var shots_dir := ""
var user_save := ""
var user_save_existed := false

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

func base_index(id: String) -> int:
	for i in db.Bases.size():
		if db.Bases[i].Id == id:
			return i
	return -1

func put_on(p: Node, target: Node3D) -> void:
	p.global_position = Vector3(target.global_position.x, 0.0, target.global_position.z)

func of_kind(loot: Node, kind: int) -> Array:
	return loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == kind)

func block(pressed: bool) -> void:
	var ev := InputEventAction.new()
	ev.action = "block"
	ev.pressed = pressed
	Input.parse_input_event(ev)
	if pressed:
		Input.action_press("block")
	else:
		Input.action_release("block")

# CLAUDE.md, «Проверено на шаге 7»: сцену, которую создают повторно, держат загруженной, иначе гонка
# сборщика мусора с кешем ресурсов (Handle is not initialized).
var main_packed: PackedScene
var boss_packed: PackedScene

func load_main() -> Node:
	root.size = Vector2i(1152, 648)
	if current_scene != null:
		var old := current_scene
		old.queue_free()
		await process_frame
	if main_packed == null:
		main_packed = load(MAIN)
	var scene: Node = main_packed.instantiate()
	scene.set("_lootSeed", 9001)
	# set() молча ничего не делает, если поля нет: переименование поля должно уронить проверку.
	ok(scene.get("_lootSeed") == 9001, "зерно добычи поставлено")
	root.add_child(scene)
	current_scene = scene
	await frames(3)
	await pass_wave1_choice(scene)
	# Враги не мешают проверкам: заход идёт, но их обработка выключена, а герой почти бессмертен.
	scene.get_node("Enemies").process_mode = Node.PROCESS_MODE_DISABLED
	return scene

func primary_row(panel: Node, name: String) -> Node:
	return panel.get_node("%PrimaryRows").get_node(name)

# Настоящий удар оружием в руках по мишени из melee_test.tscn (здоровье 1000, правила врага, зона на слое 5),
# поставленной перед героем. Враги волны выключены, поэтому мишень своя.
# Возвращает [урон, крит, ожидаемый урон по формуле core/Combat с текущим MeleePower героя, нормированный урон] или [].
var dummy: Node3D = null

func strike(scene: Node, hero: Node3D, seed: int) -> Array:
	if dummy == null or not is_instance_valid(dummy):
		var holder: Node = load("res://features/player/melee_test.tscn").instantiate()
		dummy = holder.get_node("TargetFront")
		holder.remove_child(dummy)
		dummy.owner = null
		holder.free()
		scene.add_child(dummy)
	var fwd: Vector3 = -hero.global_basis.z
	fwd.y = 0
	dummy.global_position = Vector3(hero.global_position.x, 0.0, hero.global_position.z) + fwd.normalized() * 1.2
	dummy.get_node("HealthComponent").Restore()
	await frames(2)
	var weapon: Node = hero.Weapon
	var hitbox: Node = weapon.get_node("HitboxComponent")
	var hits := []
	var on_hit := func(t, d, c): hits.append([t, d, c])
	hitbox.HitLanded.connect(on_hit)
	var result := []
	for attempt in 4:
		hits.clear()
		weapon.SetCritSeed(seed + attempt)
		var started: bool = hero.TryAttack()
		await frames(40)
		if started and hits.size() >= 1:
			var t: Node = hits[0][0]
			var dmg: float = hits[0][1]
			var crit: bool = hits[0][2]
			var armor: float = max(0.0, t.Stats.GetStat(ARMOR))
			var rules = hitbox.CombatRules
			var factor: float = (rules.CritMultiplier if crit else 1.0) * rules.ArmorConstant / (rules.ArmorConstant + armor)
			var exp: float = hitbox.Damage * (1.0 + hero.Stats.GetStat(MELEE_POWER)) * factor
			result = [dmg, crit, exp, dmg / factor]
			break
		print("    удар не попал: попытка %d, начат %s" % [attempt, started])
		await frames(30)
	hitbox.HitLanded.disconnect(on_hit)
	return result

func alive_enemies(scene: Node) -> Array:
	var res := []
	for e in scene.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

# Шаг 8: перед волной 1 перерыв с выбором применяемой — выбираем первую и начинаем волну 1 (как в run/run_and_restart.gd).
func finish_choices(sc: Node) -> void:
	var r: Node = sc.get_node("Run")
	while r.IsChoosingAbility:
		r.ChooseAbility(r.CurrentChoice[0].Id)
		await frames(1)

func pass_wave1_choice(sc: Node) -> void:
	var r: Node = sc.get_node("Run")
	if r.State == 2 and r.CurrentWave == 0:
		await finish_choices(sc)
		r.StartNextWave()
		await frames(1)

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	img.save_png(shots_dir.path_join(name + ".png"))
	print("  снимок ", shots_dir.path_join(name + ".png"))

func run() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="):
			shots_dir = a.substr(8)
			DirAccess.make_dir_recursive_absolute(shots_dir)
	probe = load("res://app/probes/ProfileRunProbe.cs").new()
	db = load("res://data/items/item_database.tres")
	user_save = ProjectSettings.globalize_path("user://save.json")
	user_save_existed = FileAccess.file_exists(user_save)

	print("== Стартовый набор: новая игра")
	probe.NewGame(root, 1)  # воин (HeroClass.Warrior)
	# Шаг 13: стартовый набор воина — меч и щит, второе место оружия пусто (лук — у лучника).
	ok(probe.Item(root, W1).begins_with("sword/L1/Common[]") and probe.Item(root, W2) == "",
		"новый профиль воина: меч уровня 1, обычный, без бонусов, второе место пусто: %s | %s" % [probe.Item(root, W1), probe.Item(root, W2)])
	ok(probe.Item(root, SHIELD) == "wooden_shield/L1/Common[]" and probe.ShieldActive(root), "стартовый деревянный щит L1 Common надет, бонусы щита действуют: %s" % probe.Item(root, SHIELD))
	ok(probe.BackpackCount(root) == 0, "рюкзак пуст")

	var scene: Node = await load_main()
	var hero: Node3D = scene.get_node("Hero")
	var panel: Node = scene.get_node("DebugPanel")
	var rc: Node = scene.get_node("Run")
	var loot: Node = scene.get_node("LootController")
	var hud: Node = scene.get_node("HudRoot")
	var toast: Node = hud.get_node("%LootToast")
	var shield: Node = hero.Shield
	ok(hero.GetWeapon(0) != null and hero.GetWeapon(0).Def.Id == "sword" and hero.GetWeapon(1) == null,
		"герой в заходе с мечом, второй слот пуст")
	ok(hero.ActiveSlot == 0 and probe.ActiveWeapon(root) == W1, "в руках слот 1, активное место профиля Weapon1")
	var dmg_start: float = probe.ItemDamage(root, W1)
	ok(is_equal_approx(hero.GetWeapon(0).Damage, dmg_start),
		"урон оружия = урон предмета: меч %s" % hero.GetWeapon(0).Damage)
	ok(probe.StatsDiff(hero, root) == "", "характеристики героя = профиля (экран лагеря): %s" % probe.StatsDiff(hero, root))
	ok(is_equal_approx(hero.Stats.GetStat(STRENGTH), 10.0), "Сила 10 — база воина (warrior.tres)")

	print("== Стартовый щит: блок с мечом в главной сцене")
	ok(shield.IsEquipped and shield.Available, "щит надет и доступен с мечом в руках")
	ok(is_equal_approx(shield.MaxDurability, hero.Stats.GetStat(SHIELD_DURABILITY)) and is_equal_approx(hero.Stats.GetStat(SHIELD_DURABILITY), 50.0 + probe.ItemShieldDurability(root)),
		"прочность щита %s = 50 от Силы + %s от предмета" % [shield.MaxDurability, probe.ItemShieldDurability(root)])
	block(true)
	await frames(5)
	ok(shield.IsRaised, "ПКМ — стартовый щит поднят")
	ok(not hero.TryAttack(), "с поднятым щитом атаки нет")
	var dur0: float = shield.Durability
	var front: Vector3 = hero.global_position - hero.global_basis.z * 2.0
	var passed: float = shield.Filter(10.0, front)
	ok(passed < 10.0 and shield.Durability < dur0, "удар спереди перехвачен щитом: прошло %s из 10, прочность %s → %s" % [passed, dur0, shield.Durability])
	var behind: Vector3 = hero.global_position + hero.global_basis.z * 2.0
	ok(is_equal_approx(shield.Filter(10.0, behind), 10.0), "удар сзади проходит целиком")
	block(false)
	await frames(5)
	ok(not shield.IsRaised, "ПКМ отпущена — щит опущен")
	var r0: String = panel.UnequipCommand(SHIELD)
	await frames(2)
	ok(r0.begins_with("снят") and not shield.IsEquipped, "стартовый щит снят в рюкзак: %s" % r0)
	probe.ClearBackpack(root)

	print("== Щит: без щита-предмета блока нет")
	ok(not shield.IsEquipped and not shield.Available, "щит не надет, недоступен")
	block(true)
	await frames(5)
	ok(not shield.IsRaised, "ПКМ зажата — щит не поднят")
	ok(hero.TryAttack(), "атака мечом с зажатой ПКМ идёт (щита нет)")
	block(false)
	await frames(40)

	print("== Оружие: надеть через отладку, урон предмета")
	var sword := base_index("sword")
	var r: String = panel.CreateItemCommand(sword, RARE, 5, 0)
	await frames(2)
	ok(r.begins_with("надет") and probe.Item(root, W1).begins_with("sword/L5/Rare"), "отладка: надет редкий меч ур. 5 (%s)" % r)
	ok(probe.BackpackIds(root) == "sword", "прежний меч ушёл в рюкзак: %s" % probe.BackpackIds(root))
	var dmg5: float = hero.GetWeapon(0).Damage
	ok(is_equal_approx(dmg5, probe.ItemDamage(root, W1)) and dmg5 > dmg_start, "урон меча ур. 5 = %s (предмет %s)" % [dmg5, probe.ItemDamage(root, W1)])
	ok(probe.StatsDiff(hero, root) == "", "бонусы меча на герое = профиль: %s" % probe.StatsDiff(hero, root))
	r = panel.CreateItemCommand(sword, COMMON, 1, 0)
	await frames(2)
	var dmg1: float = hero.GetWeapon(0).Damage
	ok(dmg1 < dmg5 and is_equal_approx(dmg1, probe.ItemDamage(root, W1)), "обычный меч ур. 1: урон %s < %s" % [dmg1, dmg5])
	r = panel.CreateItemCommand(sword, EPIC, 10, 0)
	await frames(2)
	var dmg10: float = hero.GetWeapon(0).Damage
	ok(dmg10 > dmg5 and is_equal_approx(dmg10, probe.ItemDamage(root, W1)), "эпический меч ур. 10: урон %s" % dmg10)
	ok(probe.StatsDiff(hero, root) == "", "после замен характеристики совпадают: %s" % probe.StatsDiff(hero, root))

	print("== Щит-предмет")
	var shield_base := base_index("wooden_shield")
	var sd0: float = hero.Stats.GetStat(SHIELD_DURABILITY)
	r = panel.CreateItemCommand(shield_base, UNCOMMON, 3, 0)
	await frames(2)
	var item_sd: float = probe.ItemShieldDurability(root)
	ok(r.begins_with("надет") and shield.IsEquipped and shield.Available, "щит-предмет надет, щит доступен с мечом (%s)" % r)
	ok(is_equal_approx(shield.MaxDurability, hero.Stats.GetStat(SHIELD_DURABILITY)) and hero.Stats.GetStat(SHIELD_DURABILITY) >= sd0 + item_sd - 0.001,
		"прочность щита %s = характеристике (была %s, предмет +%s)" % [shield.MaxDurability, sd0, item_sd])
	ok(probe.StatsDiff(hero, root) == "", "бонусы щита на герое = профиль: %s" % probe.StatsDiff(hero, root))
	block(true)
	await frames(5)
	ok(shield.IsRaised, "ПКМ — щит поднят")
	await shot("hero_shield_sword")
	block(false)
	await frames(5)
	var with_shield: float = hero.Stats.GetStat(SHIELD_DURABILITY)
	# Шаг 13: лук воину не надеть, во второе место отладкой кладётся второй меч. Щит без меча в руках
	# проверяют раздел «Пустые слоты оружия» и тесты Core (Equipment).
	r = panel.CreateItemCommand(sword, COMMON, 2, 1)
	await frames(2)
	ok(r.begins_with("надет") and probe.Item(root, W2).begins_with("sword/L2/Common") and hero.GetWeapon(1) != null, "отладка: второй меч во втором месте (%s)" % r)
	hero.SwapWeapon()
	await frames(2)
	ok(hero.ActiveSlot == 1 and probe.ActiveWeapon(root) == W2 and probe.ShieldActive(root), "второй меч в руках: активное место Weapon2, бонусы щита в профиле действуют")
	ok(is_equal_approx(hero.Stats.GetStat(SHIELD_DURABILITY), with_shield) and shield.Available, "со вторым мечом прочность щита та же: %s, щит доступен" % hero.Stats.GetStat(SHIELD_DURABILITY))
	ok(probe.StatsDiff(hero, root) == "", "со вторым мечом характеристики совпадают: %s" % probe.StatsDiff(hero, root))
	hero.SwapWeapon()
	await frames(2)
	ok(is_equal_approx(hero.Stats.GetStat(SHIELD_DURABILITY), with_shield) and shield.Available and probe.ShieldActive(root), "первый меч снова в руках: бонусы щита на месте (%s)" % hero.Stats.GetStat(SHIELD_DURABILITY))
	r = panel.UnequipCommand(SHIELD)
	await frames(2)
	ok(r.begins_with("снят") and not shield.IsEquipped and probe.BackpackIds(root).ends_with("wooden_shield"), "щит снят в рюкзак: %s" % r)
	block(true)
	await frames(5)
	ok(not shield.IsRaised, "без щита ПКМ ничего не делает")
	block(false)
	r = panel.EquipFirstCommand(SHIELD)
	await frames(2)
	ok(r.begins_with("надет из рюкзака") and shield.IsEquipped and probe.StatsDiff(hero, root) == "", "щит надет из рюкзака: %s" % r)

	print("== Опыт за убийства и новый уровень")
	var far := Vector3(hero.global_position.x + 40.0, 0.0, hero.global_position.z + 40.0)
	ok(probe.Level(root) == 1 and probe.Experience(root) == 0, "уровень 1, опыта 0")
	for i in 9:
		rc.EnemyDied.emit("skeleton_minion", far)
	await frames(1)
	ok(probe.Level(root) == 1 and probe.Experience(root) == 90, "9 обычных врагов: опыт 90, уровень 1 (%d/%d)" % [probe.Level(root), probe.Experience(root)])
	ok(not toast.IsShown or not toast.Message.begins_with("Новый уровень"), "сообщения об уровне ещё нет")
	rc.EnemyDied.emit("skeleton_minion", far)
	await frames(1)
	ok(probe.Level(root) == 2 and probe.Unspent(root) == 3, "10-й враг: уровень 2, свободных очков 3")
	ok(toast.IsShown and toast.Message == "Новый уровень 2: +3 очков", "HUD: «%s»" % toast.Message)
	await shot("level_up")
	rc.EnemyDied.emit("elite_warrior", far)
	await frames(1)
	ok(probe.Experience(root) == 50, "усиленный воин: +50 опыта (%d)" % probe.Experience(root))
	ok(probe.StatsDiff(hero, root) == "", "очки не разложены — характеристики те же")

	print("== Очки характеристик на лету")
	var hp0: float = hero.Health.MaxHealth
	ok(probe.Allocate(root, STRENGTH, 2) and probe.Allocate(root, ENDURANCE, 1), "разложено: Сила +2, Выносливость +1")
	await frames(1)
	ok(is_equal_approx(hero.Stats.GetStat(STRENGTH), probe.ProfileStat(root, STRENGTH)) and probe.StatsDiff(hero, root) == "",
		"Сила героя %s, характеристики = профиль: %s" % [hero.Stats.GetStat(STRENGTH), probe.StatsDiff(hero, root)])
	ok(hero.Health.MaxHealth > hp0 and is_equal_approx(hero.Health.Current, hero.Health.MaxHealth),
		"здоровье: максимум %s → %s, текущее выросло на ту же прибавку (%s)" % [hp0, hero.Health.MaxHealth, hero.Health.Current])

	print("== Модификаторы захода не попадают в профиль")
	var speed_profile: float = probe.ProfileStat(root, MOVE_SPEED)
	var guard := 0
	while loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == BUFF and p.Buff == SPEED).size() == 0 and guard < 300:
		loot.DropFor("elite_warrior", far)
		await frames(1)
		guard += 1
	var speeds: Array = loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == BUFF and p.Buff == SPEED)
	ok(speeds.size() > 0, "выпало ускорение за %d смертей" % guard)
	put_on(speeds[0], hero)
	await frames(4)
	ok(is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), speed_profile * 1.5) and is_equal_approx(probe.ProfileStat(root, MOVE_SPEED), speed_profile),
		"ускорение: герой %s, профиль %s" % [hero.Stats.GetStat(MOVE_SPEED), probe.ProfileStat(root, MOVE_SPEED)])
	ok(probe.StatsDiff(hero, root).begins_with("MoveSpeed") and not probe.StatsDiff(hero, root).contains(";"), "отличается только скорость: %s" % probe.StatsDiff(hero, root))
	r = panel.CreateItemCommand(base_index("leather_boots"), RARE, 2, 0)
	await frames(2)
	ok(r.begins_with("надет"), "сапоги надеты при ускорении: %s" % r)
	ok(probe.StatsDiff(hero, root).begins_with("MoveSpeed") and not probe.StatsDiff(hero, root).contains(";"), "после смены сапог отличается только скорость: %s" % probe.StatsDiff(hero, root))
	loot.ClearBuffs()
	await frames(1)
	ok(probe.StatsDiff(hero, root) == "", "ускорение снято — характеристики снова = профиль: %s" % probe.StatsDiff(hero, root))

	print("== Отладочная панель при профиле: «+» Силы — модификатор, переживает пересчёт")
	var str_row: Node = primary_row(panel, "Strength")
	var p_str: float = probe.ProfileStat(root, STRENGTH)
	var mp_profile: float = probe.ProfileStat(root, MELEE_POWER)
	var base0: String = str_row.get_node("Base").text
	var before_hit: Array = await strike(scene, hero, 11)
	ok(before_hit.size() == 4 and abs(before_hit[0] - before_hit[2]) < 0.001, "удар до правки: урон %s = формула" % [str(before_hit)])
	str_row.get_node("Plus").emit_signal("pressed")
	str_row.get_node("Plus").emit_signal("pressed")
	await frames(1)
	ok(is_equal_approx(hero.Stats.GetStat(STRENGTH), p_str + 2.0) and is_equal_approx(probe.ProfileStat(root, STRENGTH), p_str),
		"«+» ×2: Сила героя %s, профиль %s (не изменился)" % [hero.Stats.GetStat(STRENGTH), probe.ProfileStat(root, STRENGTH)])
	ok(is_equal_approx(hero.Stats.GetPrimaryBase(STRENGTH), probe.ProfileBase(root, STRENGTH)), "база Силы героя не тронута — правка модификатором")
	var tv: float = snappedf(hero.Stats.GetStat(STRENGTH), 0.01)
	var want_total: String = "итог " + (str(int(tv)) if is_equal_approx(tv, roundf(tv)) else str(tv).replace(".", ","))
	ok(str_row.get_node("Base").text == base0 and str_row.get_node("Total").visible and str_row.get_node("Total").text == want_total,
		"строка панели: база «%s», «%s»" % [str_row.get_node("Base").text, str_row.get_node("Total").text])
	ok(hero.Stats.GetStat(MELEE_POWER) > mp_profile, "MeleePower героя %s > профиля %s" % [hero.Stats.GetStat(MELEE_POWER), mp_profile])
	var after_hit: Array = await strike(scene, hero, 21)
	ok(after_hit.size() == 4 and abs(after_hit[0] - after_hit[2]) < 0.001 and before_hit.size() == 4 and after_hit[3] > before_hit[3] + 0.001,
		"сила в панели меняет урон меча: нормированный урон %s → %s (урон %s, формула %s)" % [before_hit[3] if before_hit.size() == 4 else -1, after_hit[3] if after_hit.size() == 4 else -1, after_hit[0] if after_hit.size() == 4 else -1, after_hit[2] if after_hit.size() == 4 else -1])
	# Новый уровень и раскладка очка: зеркало переписывает базы, правка панели остаётся.
	var lvl0: int = probe.Level(root)
	probe.AddExperience(root, 1000)
	ok(probe.Level(root) > lvl0 and probe.Allocate(root, STRENGTH, 1), "новый уровень %d, очко в Силу" % probe.Level(root))
	await frames(1)
	p_str = probe.ProfileStat(root, STRENGTH)
	ok(is_equal_approx(hero.Stats.GetStat(STRENGTH), p_str + 2.0), "после нового уровня: Сила героя %s = профиль %s + 2" % [hero.Stats.GetStat(STRENGTH), p_str])
	var rh: String = panel.CreateItemCommand(base_index("iron_helmet"), RARE, 3, 0)
	await frames(2)
	ok(rh.begins_with("надет") and is_equal_approx(hero.Stats.GetStat(STRENGTH), probe.ProfileStat(root, STRENGTH) + 2.0),
		"после смены шлема: Сила героя %s = профиль %s + 2 (%s)" % [hero.Stats.GetStat(STRENGTH), probe.ProfileStat(root, STRENGTH), rh])
	ok(shield.IsEquipped and probe.ShieldActive(root), "щит надет, бонусы щита действуют")
	hero.SwapWeapon()
	await frames(2)
	ok(probe.ActiveWeapon(root) == W2 and probe.ShieldActive(root) and is_equal_approx(hero.Stats.GetStat(STRENGTH), probe.ProfileStat(root, STRENGTH) + 2.0),
		"смена на второй меч при надетом щите: бонусы щита действуют, Сила героя %s = профиль + 2" % hero.Stats.GetStat(STRENGTH))
	hero.SwapWeapon()
	await frames(2)
	ok(probe.ShieldActive(root) and is_equal_approx(hero.Stats.GetStat(STRENGTH), probe.ProfileStat(root, STRENGTH) + 2.0),
		"меч снова в руках: бонусы щита включены, правка панели на месте (%s)" % hero.Stats.GetStat(STRENGTH))
	var after_swap: Array = await strike(scene, hero, 31)
	ok(after_swap.size() == 4 and abs(after_swap[0] - after_swap[2]) < 0.001 and hero.Stats.GetStat(MELEE_POWER) > probe.ProfileStat(root, MELEE_POWER),
		"удар после нового уровня и смены оружия: урон %s = формула с Силой из панели (MeleePower героя %s, профиля %s)" % [after_swap[0] if after_swap.size() == 4 else -1, hero.Stats.GetStat(MELEE_POWER), probe.ProfileStat(root, MELEE_POWER)])
	str_row.get_node("Minus").emit_signal("pressed")
	str_row.get_node("Minus").emit_signal("pressed")
	await frames(1)
	ok(probe.StatsDiff(hero, root) == "", "«−» ×2: правка снята, характеристики = профиль: %s" % probe.StatsDiff(hero, root))
	dummy.queue_free()
	await frames(2)

	print("== Критерий шага 9: предмет с усиленного воина → рюкзак → надеть → бонусы в характеристиках")
	loot.ClearArena()
	# Рюкзак пуст: «надеть из рюкзака» возьмёт именно подобранный предмет (первый подходящий).
	probe.ClearBackpack(root)
	await frames(1)
	var bp0: int = probe.BackpackCount(root)
	var items := []
	guard = 0
	while items.size() == 0 and guard < 20:
		rc.EnemyDied.emit("elite_warrior", far)
		await frames(1)
		items = of_kind(loot, ITEM)
		guard += 1
	ok(items.size() > 0, "усиленный воин уронил предмет")
	var picked: Node = items[0]
	put_on(picked, hero)
	await frames(4)
	ok(loot.RunItemCount == 1, "предмет подобран в рюкзак захода: %s" % str(loot.GetRunItemIds()))
	var picked_id: String = loot.GetRunItemIds()[0]
	rc.RunWon.emit()
	await frames(2)
	ok(probe.BackpackCount(root) == bp0 + 1 and probe.BackpackIds(root).ends_with(picked_id), "после победы предмет в рюкзаке профиля: %s" % probe.BackpackIds(root))
	var slot := -1
	var slot_of := {"sword": W1, "axe": W1, "bow": W1, "crossbow": W1, "staff": W1, "meteor_staff": W1, "wooden_shield": SHIELD, "iron_helmet": 4, "chainmail": 5, "leather_boots": 6, "amulet": 7}
	slot = slot_of.get(picked_id, -1)
	var before := {}
	for id in [1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22]:
		before[id] = hero.Stats.GetStat(id)
	r = panel.EquipFirstCommand(slot)
	await frames(2)
	ok(probe.Item(root, slot).begins_with(picked_id + "/"), "надет из рюкзака: %s (%s)" % [probe.Item(root, slot), r])
	var changed := []
	for id in probe.ItemStats(root, slot):
		if not is_equal_approx(hero.Stats.GetStat(id), before.get(id, 0.0)):
			changed.append(id)
	ok(probe.ItemStats(root, slot).size() == 0 or changed.size() > 0, "бонусы предмета видны в характеристиках героя: статы %s, изменились %s" % [str(probe.ItemStats(root, slot)), str(changed)])
	ok(probe.StatsDiff(hero, root) == "", "характеристики героя = экран лагеря: %s" % probe.StatsDiff(hero, root))

	print("== Мана героя от характеристик героя")
	ok(is_equal_approx(hero.Mana.Max, hero.Stats.GetStat(MAX_MANA)) and is_equal_approx(hero.Mana.Regen, hero.Stats.GetStat(MANA_REGEN)),
		"мана: максимум %s, восстановление %s = характеристики героя" % [hero.Mana.Max, hero.Mana.Regen])
	var mana0: float = hero.Mana.Max
	var regen0: float = hero.Mana.Regen
	probe.AddExperience(root, 1000)
	ok(probe.Allocate(root, INTELLIGENCE, 2), "очки в Интеллект: +2")
	await frames(1)
	ok(hero.Mana.Max > mana0 and hero.Mana.Regen > regen0 and is_equal_approx(hero.Mana.Max, probe.ProfileStat(root, MAX_MANA)) and is_equal_approx(hero.Mana.Regen, probe.ProfileStat(root, MANA_REGEN)),
		"Интеллект из профиля: мана %s → %s, восстановление %s → %s (профиль %s / %s)" % [mana0, hero.Mana.Max, regen0, hero.Mana.Regen, probe.ProfileStat(root, MAX_MANA), probe.ProfileStat(root, MANA_REGEN)])
	var amulet_ok := false
	var tries := 0
	while not amulet_ok and tries < 30:
		tries += 1
		probe.ClearBackpack(root)
		panel.CreateItemCommand(base_index("amulet"), EPIC, 5, 0)
		await frames(1)
		var st: Array = Array(probe.ItemStats(root, AMULET))
		amulet_ok = st.has(MAX_MANA) or st.has(INTELLIGENCE)
	probe.ClearBackpack(root)
	ok(amulet_ok, "эпический амулет с бонусом маны или Интеллекта надет (попыток %d): %s" % [tries, probe.Item(root, AMULET)])
	ok(is_equal_approx(hero.Mana.Max, hero.Stats.GetStat(MAX_MANA)) and is_equal_approx(hero.Mana.Max, probe.ProfileStat(root, MAX_MANA)) and hero.Mana.Max > mana0,
		"с амулетом: максимум маны героя %s = профиль %s" % [hero.Mana.Max, probe.ProfileStat(root, MAX_MANA)])
	ok(probe.StatsDiff(hero, root) == "", "характеристики героя = профиль: %s" % probe.StatsDiff(hero, root))

	print("== Предметы, усиления и способности вместе")
	# После критерия в слоте 1 может лежать посох: для правила щита нужен меч в руках.
	panel.CreateItemCommand(base_index("sword"), COMMON, 1, 0)
	probe.ClearBackpack(root)
	await frames(2)
	ok(hero.ActiveSlot == 0 and hero.Weapon.Def.Id == "sword" and probe.ShieldActive(root), "меч в слоте 1 в руках, бонусы щита действуют")
	var abilities: Node = rc.Abilities
	var crit_profile: float = probe.ProfileStat(root, CRIT)
	ok(abilities.Take("crit_chance"), "взята способность «шанс крита»")
	await frames(1)
	ok(is_equal_approx(hero.Stats.GetStat(CRIT), crit_profile + 0.05) and is_equal_approx(probe.ProfileStat(root, CRIT), crit_profile),
		"шанс крита: герой %s, профиль %s" % [hero.Stats.GetStat(CRIT), probe.ProfileStat(root, CRIT)])
	var speed_p: float = probe.ProfileStat(root, MOVE_SPEED)
	guard = 0
	while loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == BUFF and p.Buff == SPEED).size() == 0 and guard < 300:
		loot.DropFor("elite_warrior", far)
		await frames(1)
		guard += 1
	var sp: Array = loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == BUFF and p.Buff == SPEED)
	put_on(sp[0], hero)
	await frames(4)
	# Прибавка ускорения к скорости считается от базы (MoveSpeed 6 у hero_stat_rules), сапоги дают плоскую прибавку:
	# поэтому сравниваем разницу героя и профиля до и после пересчётов.
	var buff_delta: float = hero.Stats.GetStat(MOVE_SPEED) - probe.ProfileStat(root, MOVE_SPEED)
	var all_three := func() -> bool:
		return is_equal_approx(hero.Stats.GetStat(CRIT), probe.ProfileStat(root, CRIT) + 0.05) \
			and buff_delta > 0.5 and absf(hero.Stats.GetStat(MOVE_SPEED) - probe.ProfileStat(root, MOVE_SPEED) - buff_delta) < 0.001
	ok(all_three.call(), "ускорение и способность вместе: скорость %s (профиль %s), крит %s" % [hero.Stats.GetStat(MOVE_SPEED), speed_p, hero.Stats.GetStat(CRIT)])
	r = panel.CreateItemCommand(base_index("leather_boots"), EPIC, 6, 0)
	await frames(2)
	ok(r.begins_with("надет") and all_three.call(), "новые сапоги (пересчёт зеркала): скорость %s = профиль %s + прибавка ускорения, крит %s = профиль + 0,05" % [hero.Stats.GetStat(MOVE_SPEED), probe.ProfileStat(root, MOVE_SPEED), hero.Stats.GetStat(CRIT)])
	hero.SwapWeapon()
	await frames(2)
	ok(all_three.call() and probe.ActiveWeapon(root) == W2, "второй меч в руках: усиление и способность на месте")
	hero.SwapWeapon()
	await frames(2)
	ok(all_three.call() and probe.ActiveWeapon(root) == W1 and probe.ShieldActive(root), "первый меч в руках (бонусы щита включены): усиление и способность на месте")
	probe.AddExperience(root, 1000)
	probe.Allocate(root, AGILITY, 1)
	await frames(1)
	ok(all_three.call(), "очко в Ловкость (пересчёт баз): усиление и способность на месте")
	var diff: String = probe.StatsDiff(hero, root)
	ok(diff.contains("CritChance") and diff.contains("MoveSpeed") and diff.split(";").size() == 2, "герой отличается от профиля только скоростью и критом: %s" % diff)
	loot.ClearBuffs()
	await frames(1)
	ok(is_equal_approx(hero.Stats.GetStat(CRIT), probe.ProfileStat(root, CRIT) + 0.05) and probe.StatsDiff(hero, root).begins_with("CritChance"),
		"ускорение снято, способность осталась: %s" % probe.StatsDiff(hero, root))
	probe.RemoveBySource(hero, abilities)
	await frames(1)
	ok(probe.StatsDiff(hero, root) == "", "модификаторы способности сняты (для дальнейших проверок): %s" % probe.StatsDiff(hero, root))

	print("== Критерий шага 9 на настоящем боссе: предмет → рюкзак → надеть → бонусы; опыт 200")
	loot.ClearArena()
	probe.ClearBackpack(root)
	await frames(1)
	var enemies_root: Node = scene.get_node("Enemies")
	enemies_root.process_mode = Node.PROCESS_MODE_INHERIT
	boss_packed = load("res://features/enemies/boss/skeleton_boss.tscn")
	var boss = boss_packed.instantiate()
	boss.Setup(hero)
	enemies_root.add_child(boss)
	boss.global_position = hero.global_position + Vector3(14, 0, 0)
	rc.get_node("WaveSpawner").emit_signal("EnemySpawned", boss)
	await frames(10)
	var boss_died := []
	var on_died := func(id, pos): boss_died.append(id)
	rc.EnemyDied.connect(on_died)
	var exp_before: int = probe.TotalExperience(root)
	var loot_before := {}
	for p in loot.GetPickups(): loot_before[p.get_instance_id()] = true
	boss.Health.TakeDamage(10000000.0)
	await frames(3)
	enemies_root.process_mode = Node.PROCESS_MODE_DISABLED
	rc.EnemyDied.disconnect(on_died)
	ok(boss_died == ["skeleton_boss"], "заход сообщил смерть skeleton_boss: %s" % str(boss_died))
	ok(probe.TotalExperience(root) - exp_before == 200, "опыт за босса: +%d (boss.tres Experience = 200)" % (probe.TotalExperience(root) - exp_before))
	var boss_items: Array = of_kind(loot, ITEM).filter(func(p): return not loot_before.has(p.get_instance_id()))
	ok(boss_items.size() == 1, "босс уронил предмет (%d)" % boss_items.size())
	print("    до подбора: свободно ячеек %d, предметов захода %d, герой %s, предмет %s, мёртв %s" % [loot.FreeItemSlots, loot.RunItemCount, hero.global_position, boss_items[0].global_position, hero.IsDead])
	for i in 60:
		if not is_instance_valid(boss_items[0]):
			break
		put_on(boss_items[0], hero)
		await frames(1)
	print("    после: свободно ячеек %d, предметов захода %d, предмет на месте %s" % [loot.FreeItemSlots, loot.RunItemCount, is_instance_valid(boss_items[0])])
	ok(loot.RunItemCount >= 1, "предмет босса подобран в рюкзак захода: %s" % str(loot.GetRunItemIds()))
	var boss_item_id: String = loot.GetRunItemIds()[loot.RunItemCount - 1] if loot.RunItemCount > 0 else "sword"
	rc.RunWon.emit()
	await frames(2)
	ok(probe.BackpackIds(root).split(",").has(boss_item_id), "после захода предмет босса в рюкзаке профиля: %s" % probe.BackpackIds(root))
	var bslot: int = slot_of.get(boss_item_id, -1)
	var before_b := {}
	for id in [1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22]:
		before_b[id] = hero.Stats.GetStat(id)
	r = panel.EquipFirstCommand(bslot)
	await frames(2)
	ok(probe.Item(root, bslot).begins_with(boss_item_id + "/"), "надет предмет босса: %s (%s)" % [probe.Item(root, bslot), r])
	var changed_b := []
	for id in probe.ItemStats(root, bslot):
		if not is_equal_approx(hero.Stats.GetStat(id), before_b.get(id, 0.0)):
			changed_b.append(id)
	ok(probe.ItemStats(root, bslot).size() > 0 and changed_b.size() > 0, "бонусы предмета босса видны в характеристиках героя: статы %s, изменились %s" % [str(probe.ItemStats(root, bslot)), str(changed_b)])
	ok(probe.StatsDiff(hero, root) == "", "характеристики героя = экран лагеря: %s" % probe.StatsDiff(hero, root))

	if shots_dir != "":
		print("== Снимок панели отладки")
		var ev := InputEventKey.new()
		ev.physical_keycode = KEY_F3
		ev.pressed = true
		Input.parse_input_event(ev)
		await frames(1)
		ev = InputEventKey.new()
		ev.physical_keycode = KEY_F3
		ev.pressed = false
		Input.parse_input_event(ev)
		await frames(3)
		panel.CreateItemCommand(base_index("iron_helmet"), EPIC, 4, 2)
		await frames(2)
		await shot("debug_panel")

	print("== Пустые слоты оружия")
	probe.Unequip(root, W1)
	probe.Unequip(root, W2)
	await frames(2)
	ok(hero.GetWeapon(0) == null and hero.GetWeapon(1) == null and hero.Weapon == null, "оба слота героя пусты")
	ok(not hero.TryAttack(), "атака ничего не делает")
	ok(not shield.Available, "щит без оружия ближнего боя недоступен")
	ok(probe.StatsDiff(hero, root) == "", "характеристики совпадают: %s" % probe.StatsDiff(hero, root))

	print("== Перезапуск сцены на том же профиле")
	scene = await load_main()
	hero = scene.get_node("Hero")
	ok(hero.GetWeapon(0) == null and hero.GetWeapon(1) == null, "профиль без оружия: герой с пустыми руками после перезапуска")
	ok(probe.StatsDiff(hero, root) == "", "характеристики совпадают после перезапуска: %s" % probe.StatsDiff(hero, root))
	ok(hero.Shield.IsEquipped, "щит из профиля надет после перезапуска")

	print("== Сохранение")
	ok(probe.SavePath(root) == "user://save.json" and probe.LastSaveError(root) == "", "SavePath по умолчанию, Save не вызывался")
	ok(FileAccess.file_exists(user_save) == user_save_existed, "user://save.json: был %s, есть %s" % [user_save_existed, FileAccess.file_exists(user_save)])

	print("")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
