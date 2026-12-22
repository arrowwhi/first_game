extends SceneTree

# Шаг 8, этап 2, после слияния «героя на профиле»: модификаторы способностей (источник — эффект) переживают
# пересчёт зеркала профиля (HeroStatsMirror): смена оружия X, «надеть» из отладочной панели, новый уровень с очком.
# Воскрешение восстанавливает щит. Снимок HUD: счётчик жизней вместе с сообщением о новом уровне и значком усиления.
# Пробы: features/dev_tools/probes/AbilityProbe.cs и app/probes/ProfileRunProbe.cs.
# godot-mono --headless --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const MAIN := "res://app/main.tscn"
const BUFF := 4
const SPEED := 2
const STRENGTH := 1
const ENDURANCE := 4
const MAX_HEALTH := 10
const MANA_REGEN := 13
const ARMOR := 14
const MOVE_SPEED := 15
const ATTACK_SPEED := 16
const CRIT := 17
const EXTRA_LIVES := 22
const COMMON := 1
const W1 := 1
const CHEST := 5

var failures := 0
var checks := 0
var shots_dir := ""
var probe
var helper: Node
var db: Resource
var main_packed: PackedScene

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="):
			shots_dir = a.substr(8)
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
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("  SHOT ", path)

func base_index(id: String) -> int:
	for i in db.Bases.size():
		if db.Bases[i].Id == id:
			return i
	return -1

var hero: Node3D
var ab: Node
# Ожидаемые плоские прибавки способностей к итогу героя (по три взятия, жизнь — два).
var flats := {ARMOR: 30.0, ATTACK_SPEED: 0.3, MAX_HEALTH: 60.0, MANA_REGEN: 3.0, CRIT: 0.15, EXTRA_LIVES: 2.0}

func check_all(stage: String) -> void:
	var bad := []
	for id in flats:
		var d: float = hero.Stats.GetStat(id) - probe.ProfileStat(root, id)
		if absf(d - flats[id]) > 1e-3:
			bad.append("%d: %s" % [id, d])
	# Скорость бега: доля +8% за взятие, три взятия — итог героя = профиль × 1,24.
	var ratio: float = hero.Stats.GetStat(MOVE_SPEED) / probe.ProfileStat(root, MOVE_SPEED)
	if absf(ratio - 1.24) > 1e-3:
		bad.append("MoveSpeed ×%s" % ratio)
	ok(bad.is_empty(), "%s: прибавки способностей на месте %s" % [stage, str(bad)])
	ok(hero.ExtraLivesLeft == 2, "%s: запас жизней 2 (%d)" % [stage, hero.ExtraLivesLeft])

func run() -> void:
	root.size = Vector2i(1152, 648)
	probe = load("res://app/probes/ProfileRunProbe.cs").new()
	db = load("res://data/items/item_database.tres")
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var had_save := FileAccess.file_exists(user_save)
	probe.NewGame(root, 1)  # воин (HeroClass.Warrior)
	main_packed = load(MAIN)
	var scene: Node = main_packed.instantiate()
	scene.set("_lootSeed", 9001)
	# set() молча ничего не делает, если поля нет: переименование поля должно уронить проверку.
	ok(scene.get("_lootSeed") == 9001, "зерно добычи поставлено")
	root.add_child(scene)
	current_scene = scene
	await frames(3)
	var rc: Node = scene.get_node("Run")
	var panel: Node = scene.get_node("DebugPanel")
	var hud: Node = scene.get_node("HudRoot")
	var loot: Node = scene.get_node("LootController")
	var lives: Node = hud.get_node("%ExtraLivesCounter")
	hero = scene.get_node("Hero")
	ab = rc.Abilities
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	rc.StartNextWave()
	await frames(1)
	scene.get_node("Enemies").process_mode = Node.PROCESS_MODE_DISABLED
	ok(probe.StatsDiff(hero, root) == "", "старт: герой = профиль (%s)" % probe.StatsDiff(hero, root))

	print("== Способности взяты")
	for id in ["armor", "attack_speed", "max_health", "mana_regen", "crit_chance", "move_speed"]:
		for k in 3:
			ab.Take(id)
	ab.Take("extra_life")
	ab.Take("extra_life")
	await frames(2)
	check_all("после взятия")
	ok(lives.visible and lives.Text == "♥ ×2", "счётчик HUD «%s»" % lives.Text)

	print("== Смена оружия X (правило щита, пересчёт зеркала)")
	# Шаг 13: воин начинает с мечом и щитом, второе место пусто, а лук воину не надеть. Во второе место
	# отладочной командой надевается второй меч (другого уровня): X меняет предмет в руках, зеркало
	# пересчитывается, щит при оружии ближнего боя остаётся. Щит без меча в руках проверяет Core (Equipment).
	var r2: String = panel.CreateItemCommand(base_index("sword"), COMMON, 3, 1)
	await frames(2)
	ok(r2.begins_with("надет"), "второй меч L3 во втором месте: %s" % r2)
	var shield_before: bool = probe.ShieldActive(root)
	hero.SwapWeapon()
	await frames(2)
	ok(shield_before and probe.ShieldActive(root) and probe.ActiveWeapon(root) == 2, "второй меч в руках: активно место 2, бонусы щита действуют")
	check_all("второй меч в руках")
	hero.SwapWeapon()
	await frames(2)
	check_all("меч в руках")

	print("== «Надеть» из отладочной панели во время захода")
	var r: String = panel.CreateItemCommand(base_index("sword"), COMMON, 5, 0)
	await frames(2)
	ok(r.begins_with("надет"), "меч L5 надет: %s" % r)
	check_all("новый меч")
	r = panel.CreateItemCommand(base_index("chainmail"), COMMON, 6, 0)
	await frames(2)
	ok(r.begins_with("надет") and probe.Item(root, CHEST).begins_with("chainmail/"), "кольчуга надета: %s" % r)
	check_all("кольчуга")

	print("== Новый уровень и очко характеристик")
	var lvl0: int = probe.Level(root)
	probe.AddExperience(root, 1000)
	await frames(1)
	ok(probe.Level(root) > lvl0, "уровень %d → %d" % [lvl0, probe.Level(root)])
	ok(probe.Allocate(root, ENDURANCE, 1) and probe.Allocate(root, STRENGTH, 1), "очки: Выносливость +1, Сила +1")
	await frames(1)
	check_all("новый уровень")
	# Снимок HUD: значок усиления скорости, сообщение о новом уровне, счётчик жизней.
	var far := Vector3(hero.global_position.x + 40.0, 0.0, hero.global_position.z + 40.0)
	var guard := 0
	while loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == BUFF and p.Buff == SPEED).size() == 0 and guard < 300:
		loot.DropFor("elite_warrior", far)
		await frames(1)
		guard += 1
	var sp: Array = loot.GetPickups().filter(func(p): return is_instance_valid(p) and p.Kind == BUFF and p.Buff == SPEED)
	if not sp.is_empty():
		sp[0].global_position = Vector3(hero.global_position.x, 0.0, hero.global_position.z)
	await frames(4)
	probe.AddExperience(root, 2000)
	await frames(2)
	var toast: Node = hud.get_node("%LootToast")
	ok(toast.IsShown and toast.Message.begins_with("Новый уровень"), "сообщение «%s»" % toast.Message)
	ab.TryUseSlot(0)
	await frames(1)
	await shot("s2_hud_profile")
	loot.ClearBuffs()
	await frames(1)
	check_all("усиление снято")

	print("== Воскрешение восстанавливает щит")
	var shield: Node = hero.Shield
	ok(shield.IsEquipped and shield.Available, "щит надет и доступен (меч в руках)")
	var hurt: Node = hero.get_node("HurtboxComponent")
	shield.Raise()
	# Пробиваем щит ударом спереди.
	var front: Vector3 = hero.global_position - hero.global_basis.z * 2.0
	for i in 10:
		if shield.IsBroken:
			break
		shield.Filter(shield.Durability + 1.0, front)
	ok(shield.IsBroken or shield.Durability < shield.MaxDurability, "щит пробит/потрачен: %s / %s, пробит %s" % [shield.Durability, shield.MaxDurability, shield.IsBroken])
	hero.Health.TakeDamage(hero.Health.Current + 1.0)
	await frames(1)
	ok(not hero.IsDead and hero.ExtraLivesLeft == 1, "воскрес, запас 1")
	ok(not shield.IsBroken and is_equal_approx(shield.Durability, shield.MaxDurability), "щит полный после воскрешения: %s / %s" % [shield.Durability, shield.MaxDurability])
	ok(lives.Text == "♥ ×1", "счётчик «%s»" % lives.Text)

	print("== Снятие эффектов: все модификаторы способностей на месте (по источнику)")
	var removed := 0
	for id in ["armor", "attack_speed", "max_health", "mana_regen", "crit_chance", "move_speed", "extra_life"]:
		removed += helper.RemoveByAbility(hero.Stats, ab, id)
	await frames(1)
	ok(removed == 20, "снято модификаторов способностей: %d (ожидалось 20)" % removed)
	ok(probe.StatsDiff(hero, root) == "", "без способностей герой = профиль: %s" % probe.StatsDiff(hero, root))
	ok(FileAccess.file_exists(user_save) == had_save, "save.json не тронут")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
