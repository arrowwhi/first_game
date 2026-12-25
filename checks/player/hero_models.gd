extends SceneTree
# Своя модель героя каждому классу (DESIGN.md, 6.6 «Внешний вид»): воин — рыцарь, лучник — разбойник, маг — маг.
#   1. Сцены-обёртки features/player/models/*_model.tscn: корень HeroModel, рост по мешам (в отчёт — INFO), встроенные
#      пропы скрыты, видны только тело, голова, плащ и шляпа; у всех шесть зацикленных клипов дерева анимаций.
#   2. Герой без класса (hero.tscn без профиля) — рыцарь. На нём же по очереди каждая модель (Hero.SetupModel):
#      один скелет и один AnimationPlayer, прежняя модель освобождена, поворот 180° сохранён; все шесть видов оружия
#      (в том числе чужое) висят на кости handslot.r видимой модели, клип атаки свой и идёт; щит воина в левой руке,
#      стойка со щитом, перекат, барьер, мигание при неуязвимости и смерть — на каждой модели.
#   3. Живой заход через Session и SceneRouter: воин, перезапуск захода, смена класса в лагере на лучника и на мага,
#      перезапуск мага. В каждом — модель класса, один скелет, оружие класса в руке, клип атаки, приём на ПКМ.
#   С ключом window — снимки крупным планом (стойка с оружием, замах или выстрел, приём на ПКМ) в
#   CHECKS_TMP/hero_models/shots.
# Настоящий user://save.json не трогается: путь Session подменён.
# Запуск: HOME="$(mktemp -d)" godot-mono [--headless] --path . --fixed-fps 60 -s "$PWD/checks/player/hero_models.gd" [-- window]
const ClassList := preload("res://checks/common/class_list.gd")
const WARRIOR := "warrior"
const ARCHER := "archer"
const MAGE := "mage"

const KNIGHT := "res://features/player/models/knight_model.tscn"
const ROGUE := "res://features/player/models/rogue_model.tscn"
const MAGE_MODEL := "res://features/player/models/mage_model.tscn"
const MODELS := [KNIGHT, ROGUE, MAGE_MODEL]
const CLASS_MODEL := {WARRIOR: KNIGHT, ARCHER: ROGUE, MAGE: MAGE_MODEL}
const CLASS_WEAPON := {WARRIOR: "sword", ARCHER: "bow", MAGE: "staff"}

# Встроенные пропы .glb, которые должны быть скрыты.
const HIDDEN := {
	KNIGHT: ["1H_Sword_Offhand", "Badge_Shield", "Rectangle_Shield", "Spike_Shield", "1H_Sword", "2H_Sword"],
	ROGUE: ["Knife_Offhand", "1H_Crossbow", "2H_Crossbow", "Knife", "Throwable"],
	MAGE_MODEL: ["Spellbook", "Spellbook_open", "1H_Wand", "2H_Staff"],
}
# Меши, которые видны всегда (тело, голова, плащ, шляпа). Щит и оружие проверяются отдельно.
const BODY := {
	KNIGHT: ["Knight_ArmLeft", "Knight_ArmRight", "Knight_Body", "Knight_Head", "Knight_LegLeft", "Knight_LegRight", "Knight_Helmet", "Knight_Cape"],
	ROGUE: ["Rogue_ArmLeft", "Rogue_ArmRight", "Rogue_Body", "Rogue_Head", "Rogue_LegLeft", "Rogue_LegRight", "Rogue_Cape"],
	MAGE_MODEL: ["Mage_ArmLeft", "Mage_ArmRight", "Mage_Body", "Mage_Head", "Mage_LegLeft", "Mage_LegRight", "Mage_Hat", "Mage_Cape"],
}
const LOOPED := ["Idle", "Running_A", "Running_Strafe_Left", "Running_Strafe_Right", "Walking_Backwards", "Blocking"]
const WEAPONS := ["sword", "axe", "bow", "crossbow", "staff", "meteor_staff"]
# Рыцарь ростом около 2,3 м (CLAUDE.md, шаг 1): остальные модели — в пределах этого допуска от него.
const HEIGHT_TOLERANCE := 0.25
# Модель оружия под WeaponHold сдвинута от кости на 0,033 м: дальше 0,1 м — висит не на этой кости.
const HAND_TOLERANCE := 0.1

var checks := 0
var failures := 0
var window := false
var shots_dir := ""
var session: Node
var router: Node
var probe: RefCounted
var weapon_defs := {}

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

func frames(n: int) -> void:
	for i in n:
		await process_frame

static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func _initialize() -> void:
	window = OS.get_cmdline_user_args().has("window")
	shots_dir = checks_tmp("hero_models").path_join("shots")
	run.call_deferred()

func action(name: String, pressed: bool) -> void:
	var e := InputEventAction.new()
	e.action = name
	e.pressed = pressed
	Input.parse_input_event(e)

func short(path: String) -> String:
	return path.get_file().get_basename()

# ---------- Снимки (только с window) ----------

var drawn := false
func _on_drawn() -> void:
	drawn = true

func shot(name: String) -> void:
	if not window:
		return
	drawn = false
	if not RenderingServer.frame_post_draw.is_connected(_on_drawn):
		RenderingServer.frame_post_draw.connect(_on_drawn)
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn:
		print("  снимок %s устарел: окно не рисуется" % name)
	DirAccess.make_dir_recursive_absolute(shots_dir)
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("  SHOT ", path)

# Камера крупного плана: спереди-сбоку от героя (перед героя — −Z), на уровне груди. HUD на снимке не нужен.
func close_camera(parent: Node, hero: Node3D) -> void:
	if not window:
		return
	parent.get_node("HudRoot").visible = false
	var cam := Camera3D.new()
	cam.fov = 45.0
	parent.add_child(cam)
	var target: Vector3 = hero.global_position + Vector3(0, 1.1, 0)
	cam.global_position = hero.global_position + Vector3(2.2, 2.0, -4.2)
	cam.look_at(target)
	cam.make_current()

# ---------- Общие проверки модели ----------

# HeroModel без [GlobalClass]: из GDScript его тип не виден, проверяем скрипт корня.
func is_hero_model(n: Node) -> bool:
	var script: Script = n.get_script()
	return script != null and script.resource_path == "res://features/player/models/HeroModel.cs"

func model_of(hero: Node) -> Node3D:
	return hero.get_node("Model")

func count_type(n: Node, type: String) -> int:
	return n.find_children("*", type, true, false).size()

func bone_origin(sk: Skeleton3D, bone: String) -> Vector3:
	return sk.global_transform * sk.get_bone_global_pose(sk.find_bone(bone)).origin

# Видимые меши модели без оружия в руке и без щита.
func visible_body(model: Node3D) -> Array:
	var hold: Node = model.WeaponHold
	var shield: Node = model.ShieldModel
	var names := []
	for m in model.find_children("*", "MeshInstance3D", true, false):
		if not m.is_visible_in_tree():
			continue
		if hold.is_ancestor_of(m) or (shield != null and (m == shield or shield.is_ancestor_of(m))):
			continue
		names.append(String(m.name))
	names.sort()
	return names

func sorted(a: Array) -> Array:
	var b := a.duplicate()
	b.sort()
	return b

func check_model(hero: Node3D, want: String, label: String) -> void:
	var model := model_of(hero)
	ok(model.scene_file_path == want and is_hero_model(model),
		"%s: модель %s (%s)" % [label, short(want), model.scene_file_path])
	ok(count_type(hero, "Skeleton3D") == 1 and count_type(hero, "AnimationPlayer") == 1,
		"%s: у героя один скелет и один AnimationPlayer (%d, %d)" % [label, count_type(hero, "Skeleton3D"), count_type(hero, "AnimationPlayer")])
	var tree: AnimationTree = hero.get_node("AnimationTree")
	var ap: AnimationPlayer = model.get_node("AnimationPlayer")
	var same_clips := true
	for a in ["Idle", "Death_A", "Dodge_Forward", "Blocking"]:
		if tree.get_animation(a) != ap.get_animation(a):
			same_clips = false
	ok(tree.get_node(tree.root_node) == model and tree.get_node(tree.anim_player) == ap and same_clips,
		"%s: дерево анимаций смотрит на эту модель и берёт её клипы" % label)
	ok(model.transform.basis.x.is_equal_approx(Vector3(-1, 0, 0)) and model.transform.basis.z.is_equal_approx(Vector3(0, 0, -1)) and model.position.is_zero_approx(),
		"%s: модель повёрнута на 180° вокруг Y" % label)
	var props_hidden := true
	for p in HIDDEN[want]:
		var n: Node = model.find_child(p, true, false)
		if n == null or n.visible:
			props_hidden = false
	ok(props_hidden, "%s: встроенные пропы скрыты: %s" % [label, HIDDEN[want]])
	var body := visible_body(model)
	ok(body == sorted(BODY[want]), "%s: видны тело, голова, плащ%s: %s" % [label, ", шляпа" if want == MAGE_MODEL else "", body])

# Видна модель оружия в руке, она одна, висит под WeaponHold видимой модели со своим ModelTransform, а WeaponHold —
# у кости handslot.r (у посоха начало модели сдвинуто ModelTransform, поэтому до кости меряется держатель).
func check_weapon_in_hand(hero: Node3D, weapon_id: String, label: String) -> void:
	var model := model_of(hero)
	var hold: Node3D = model.WeaponHold
	var shown := []
	for c in hold.get_children():
		if c is Node3D and c.visible and not c.is_queued_for_deletion():
			shown.append(c)
	var sk: Skeleton3D = model.get_node("Rig/Skeleton3D")
	var dist := hold.global_position.distance_to(bone_origin(sk, "handslot.r"))
	var placed := false
	if shown.size() == 1 and hero.Weapon != null:
		var want: Transform3D = hold.global_transform * hero.Weapon.Def.ModelTransform
		placed = (shown[0] as Node3D).global_transform.is_equal_approx(want)
	ok(hero.Weapon != null and hero.Weapon.Def.Id == weapon_id and shown.size() == 1 and placed and dist < HAND_TOLERANCE,
		"%s: %s в правой руке, у кости handslot.r (видимых моделей %d, держатель в %.3f м от кости)" % [label, weapon_id, shown.size(), dist])

# Атака: клип оружия в узле AttackClip, OneShot идёт, позиция клипа растёт.
func check_attack(hero: Node3D, label: String) -> void:
	var tree: AnimationTree = hero.get_node("AnimationTree")
	var def: Resource = hero.Weapon.Def
	var started: bool = hero.TryAttack()
	await pframes(4)
	var p1: float = tree.get("parameters/AttackClip/current_position")
	await pframes(6)
	var p2: float = tree.get("parameters/AttackClip/current_position")
	var length: float = tree.get("parameters/AttackClip/current_length")
	var clip: AnimationNodeAnimation = (tree.tree_root as AnimationNodeBlendTree).get_node("AttackClip")
	ok(started and clip.animation == def.AttackAnimation and tree.get("parameters/Attack/active") and p2 > p1 and p1 > 0.0 and length > 0.5,
		"%s: атака %s — клип %s длиной %.3f с идёт (%.3f → %.3f)" % [label, def.Id, clip.animation, length, p1, p2])

# Кость груди анимируется: поза меняется от кадра к кадру (стойка Idle дышит).
func check_animated(hero: Node3D, label: String) -> void:
	var sk: Skeleton3D = model_of(hero).get_node("Rig/Skeleton3D")
	var bones := ["chest", "upperarm.r", "head"]
	var before := []
	for b in bones:
		before.append(sk.get_bone_pose(sk.find_bone(b)))
	await pframes(20)
	var changed := false
	for i in bones.size():
		if not (sk.get_bone_pose(sk.find_bone(bones[i])) as Transform3D).is_equal_approx(before[i]):
			changed = true
	ok(changed, "%s: скелет видимой модели анимируется" % label)

func run() -> void:
	root.size = Vector2i(1152, 648)
	await process_frame
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	probe = load("res://app/probes/ClassProbe.cs").new()
	for id in WEAPONS:
		weapon_defs[id] = load("res://data/weapons/%s.tres" % id)
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)

	await wrapper_scenes()
	await classless_hero()
	await live_runs()

	ok(FileAccess.file_exists(user_save) == user_save_existed, "настоящий user://save.json не создан и не удалён")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	await frames(5)
	quit(1 if failures > 0 else 0)

# ---------- 1. Сцены-обёртки ----------

func wrapper_scenes() -> void:
	print("== 1. Сцены-обёртки моделей")
	var classes: Array = load("res://data/progression/profile_rules.tres").Classes
	for def in classes:
		ok(def.Model != null and def.Model.resource_path == CLASS_MODEL[def.Id], "класс %s: модель %s" % [def.Id, def.Model.resource_path if def.Model != null else "нет"])
	var heights := {}
	var heads := {}
	for path in MODELS:
		var model: Node3D = load(path).instantiate()
		root.add_child(model)
		await frames(1)
		ok(is_hero_model(model) and model.get("WeaponHold") is Node3D and model.get("ShieldModel") is Node3D,
			"%s: корень HeroModel, WeaponHold и меш щита заданы" % short(path))
		var sk: Skeleton3D = model.get_node("Rig/Skeleton3D")
		ok(sk.get_bone_count() == 41 and sk.find_bone("handslot.r") >= 0 and sk.find_bone("handslot.l") >= 0, "%s: скелет KayKit из 41 кости" % short(path))
		var hold: Node3D = model.WeaponHold
		ok(hold.get_parent() is BoneAttachment3D and (hold.get_parent() as BoneAttachment3D).bone_name == "handslot.r", "%s: WeaponHold на кости handslot.r" % short(path))
		var sh: Node3D = model.ShieldModel
		ok(sh.get_parent() is BoneAttachment3D and (sh.get_parent() as BoneAttachment3D).bone_name == "handslot.l", "%s: щит на кости handslot.l" % short(path))
		var ap: AnimationPlayer = model.get_node("AnimationPlayer")
		var loops := true
		for a in LOOPED:
			if not ap.has_animation(a) or ap.get_animation(a).loop_mode != Animation.LOOP_LINEAR:
				loops = false
		ok(ap.get_animation_list().size() >= 76 and loops, "%s: %d клипов, зациклены %s" % [short(path), ap.get_animation_list().size(), LOOPED])
		# Рост: AABB видимых мешей в позе привязки (KayKit — стоя, руки в стороны). Без головного убора (шлем рыцаря,
		# шляпа мага) — рост самого персонажа, с ним — верх модели.
		var body := AABB()
		var full := AABB()
		var first := true
		var tops := []
		for m in model.find_children("*", "MeshInstance3D", true, false):
			if not m.is_visible_in_tree() or hold.is_ancestor_of(m) or m == sh or sh.is_ancestor_of(m):
				continue
			var b: AABB = m.global_transform * m.get_aabb()
			tops.append("%s %.2f" % [m.name, b.end.y])
			full = b if first else full.merge(b)
			if not (String(m.name).ends_with("_Helmet") or String(m.name).ends_with("_Hat")):
				body = b if first else body.merge(b)
			first = false
		var head_y: float = bone_origin(sk, "head").y
		heights[path] = body.size.y
		print("  INFO %s: рост без головного убора %.3f м, с ним %.3f м (низ %.3f), ширина %.3f, кость head на %.3f м; верх мешей: %s"
			% [short(path), body.size.y, full.size.y, full.position.y, full.size.x, head_y, ", ".join(tops)])
		heads[path] = head_y
		model.queue_free()
		await frames(1)
	for path in [ROGUE, MAGE_MODEL]:
		ok(absf(heights[path] - heights[KNIGHT]) < HEIGHT_TOLERANCE and is_equal_approx(heads[path], heads[KNIGHT]),
			"%s ростом %.2f м без головного убора против рыцаря %.2f м (допуск %.2f), кость head там же" % [short(path), heights[path], heights[KNIGHT], HEIGHT_TOLERANCE])

# ---------- 2. Герой без класса ----------

func classless_hero() -> void:
	print("== 2. Герой без класса и смена модели на нём")
	var world := Node3D.new()
	root.add_child(world)
	var floor_body := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(40, 1, 40)
	shape.shape = box
	shape.position = Vector3(0, -0.5, 0)
	floor_body.add_child(shape)
	world.add_child(floor_body)
	var hero_scene: PackedScene = load("res://features/player/hero.tscn")
	var dodge: Resource = load("res://data/moves/dodge_roll.tres")
	var barrier: Resource = load("res://data/moves/barrier.tres")
	var block: Resource = load("res://data/moves/shield_block.tres")
	for path in MODELS:
		var label := "без класса → %s" % short(path)
		var hero: Node3D = hero_scene.instantiate()
		world.add_child(hero)
		await pframes(2)
		hero.set("_aimDeadZone", 100000.0)
		hero.rotation = Vector3.ZERO
		hero.ProjectileParent = world
		if path == KNIGHT:
			check_model(hero, KNIGHT, "без класса")
			var same: Node = model_of(hero)
			hero.SetupModel(null)
			hero.SetupModel(load(KNIGHT))
			ok(model_of(hero) == same, "без класса: SetupModel(null) и та же сцена модель не меняют")
			# Негодные сцены (ошибки ожидаемы, допуск в hero_models.allow): корень не HeroModel и HeroModel без
			# WeaponHold. Герой остаётся с прежней моделью целиком.
			var plain := Node3D.new()
			var not_model := PackedScene.new()
			not_model.pack(plain)
			plain.free()
			var broken: Node3D = load(ROGUE).instantiate()
			broken.set("_weaponHold", null)
			var no_hold := PackedScene.new()
			no_hold.pack(broken)
			broken.free()
			var hold_before: Node = same.WeaponHold
			var sword_before: Node = hold_before.get_child(0)
			hero.SetupModel(not_model)
			hero.SetupModel(no_hold)
			await frames(1)
			ok(model_of(hero) == same and same.is_inside_tree() and sword_before.get_parent() == hold_before and count_type(hero, "Skeleton3D") == 1,
				"без класса: сцена без HeroModel и HeroModel без WeaponHold модель не меняют (меч на месте, скелет один)")
		else:
			var old: Node = model_of(hero)
			var sword_model: Node3D = old.WeaponHold.get_child(0)
			hero.SetupModel(load(path))
			var t: AnimationTree = hero.get_node("AnimationTree")
			ok(t.get_animation("Idle") == model_of(hero).get_node("AnimationPlayer").get_animation("Idle"),
				"%s: дерево анимаций взяло клипы новой модели сразу, в том же кадре" % label)
			ok(model_of(hero) != old and not old.is_inside_tree() and sword_model.get_parent() == model_of(hero).WeaponHold,
				"%s: модель заменена, меч переехал в руку новой" % label)
			await frames(1)
			ok(not is_instance_valid(old), "%s: прежняя модель освобождена" % label)
			check_model(hero, path, label)
		await check_animated(hero, label)
		check_weapon_in_hand(hero, "sword", label)

		# Щит воина в левой руке: приём из сцены — блок щитом, щит надет (hero_shield.tres), в руках меч.
		var sh: Node3D = model_of(hero).ShieldModel
		var sk: Skeleton3D = model_of(hero).get_node("Rig/Skeleton3D")
		var d: float = sh.global_position.distance_to(bone_origin(sk, "handslot.l"))
		ok(hero.Shield.Available and sh.is_visible_in_tree() and d < 0.3, "%s: щит виден в левой руке (до кости %.3f м)" % [label, d])
		action("block", true)
		await pframes(25)
		var tree: AnimationTree = hero.get_node("AnimationTree")
		var blend: float = tree.get("parameters/Block/blend_amount")
		ok(hero.Shield.IsRaised and blend > 0.9, "%s: ПКМ — щит поднят, стойка Blocking (смешивание %.2f)" % [label, blend])
		action("block", false)
		await pframes(3)

		# Всё оружие, своё и чужое.
		for id in WEAPONS:
			hero.SetWeaponInSlot(0, weapon_defs[id])
			await pframes(2)
			check_weapon_in_hand(hero, id, label)
			await check_attack(hero, label)
			await pframes(70)
		ok(not sh.is_visible_in_tree() and not hero.Shield.Available, "%s: с посохом щит не виден" % label)

		# Перекат и барьер на этой модели.
		hero.SetupMove(dodge)
		action("block", true)
		await pframes(1)
		action("block", false)
		await pframes(4)
		ok(hero.DodgeRoll.IsRolling and tree.get("parameters/Dodge/active") and float(tree.get("parameters/DodgeClip/current_position")) > 0.0,
			"%s: перекат — клип Dodge_Forward идёт (%.3f)" % [label, float(tree.get("parameters/DodgeClip/current_position"))])
		await pframes(40)
		hero.SetupMove(barrier)
		hero.Mana.Refill()
		action("block", true)
		await pframes(1)
		action("block", false)
		await pframes(3)
		ok(hero.Barrier.IsActive and hero.get_node("Barrier/Sphere").visible, "%s: барьер поднят, сфера видна" % label)
		hero.SetupMove(block)

		# Мигание модели во время неуязвимости: модель Model — новая.
		hero.Health.InvulnerableFor(0.6)
		var seen_hidden := false
		var seen_shown := false
		for i in 30:
			await pframes(1)
			if model_of(hero).visible:
				seen_shown = true
			else:
				seen_hidden = true
		await pframes(15)
		ok(seen_hidden and seen_shown and model_of(hero).visible, "%s: модель мигает при неуязвимости и снова видна" % label)

		# Смерть.
		var hips_before: Vector3 = bone_origin(sk, "hips")
		hero.Health.TakeDamage(1000000.0)
		await pframes(60)
		var hips_after: Vector3 = bone_origin(sk, "hips")
		ok(hero.IsDead and tree.get("parameters/Life/current_state") == "dead" and float(tree.get("parameters/Death/current_position")) > 0.5 and hips_after.y < hips_before.y - 0.2,
			"%s: смерть — клип Death_A на этой модели (бёдра %.2f → %.2f м)" % [label, hips_before.y, hips_after.y])
		hero.queue_free()
		await pframes(2)
	world.queue_free()
	await frames(2)

# ---------- 3. Живой заход ----------

func select_class(camp: Node, heroClass: String) -> void:
	var index: int = ClassList.index_of(camp.ClassSelect, heroClass)
	camp.ClassSelect.select(index)
	camp.ClassSelect.item_selected.emit(index)
	await frames(1)
	camp.ClassConfirmButton.pressed.emit()
	await frames(3)

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

func live_runs() -> void:
	print("== 3. Живой заход: модель по классу профиля")
	var path := checks_tmp("hero_models").path_join("save.json")
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	session.SavePath = path
	session.NewGame(WARRIOR)
	await go(router.GoToRun)
	await check_run(WARRIOR, "воин", "warrior")
	await restart_run()
	await check_run(WARRIOR, "воин после перезапуска", "warrior_restart")

	var camp: Node = await go(router.GoToCamp)
	await select_class(camp, ARCHER)
	ok(probe.Class(session) == ARCHER, "лагерь: класс сменён на лучника")
	await go(router.GoToRun)
	await check_run(ARCHER, "лучник после смены класса", "archer")

	camp = await go(router.GoToCamp)
	await select_class(camp, MAGE)
	ok(probe.Class(session) == MAGE, "лагерь: класс сменён на мага")
	await go(router.GoToRun)
	await check_run(MAGE, "маг после смены класса", "mage")
	await restart_run()
	await check_run(MAGE, "маг после перезапуска", "mage_restart")
	await go(router.GoToMainMenu)

func restart_run() -> void:
	var old: Node = current_scene
	old.get_node("HudRoot").emit_signal("RestartRequested")
	await frames(5)
	ok(current_scene != old and not is_instance_valid(old), "перезапуск захода: сцена перезагружена, старая освобождена")

func check_run(cls: String, label: String, tag: String) -> void:
	var main: Node = current_scene
	var rc: Node = main.get_node("Run")
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await pframes(1)
	main.get_node("Enemies").process_mode = Node.PROCESS_MODE_DISABLED
	var hero: Node3D = main.get_node("Hero")
	hero.set("_aimDeadZone", 100000.0)
	hero.rotation = Vector3.ZERO
	await pframes(3)
	check_model(hero, CLASS_MODEL[cls], label)
	await check_animated(hero, label)
	check_weapon_in_hand(hero, CLASS_WEAPON[cls], label)
	if window:
		close_camera(main, hero)
		await pframes(30)
		await shot("%s_1_stance" % tag)
	# Замах или выстрел: снимок посреди клипа.
	await check_attack(hero, label)
	await shot("%s_2_attack" % tag)
	await pframes(80)

	var tree: AnimationTree = hero.get_node("AnimationTree")
	var sh: Node3D = model_of(hero).ShieldModel
	match cls:
		WARRIOR:
			action("block", true)
			await pframes(25)
			ok(hero.Shield.IsRaised and sh.is_visible_in_tree() and float(tree.get("parameters/Block/blend_amount")) > 0.9,
				"%s: ПКМ — щит в левой руке поднят" % label)
			await shot("%s_3_move" % tag)
			action("block", false)
			await pframes(3)
		ARCHER:
			ok(not sh.is_visible_in_tree(), "%s: щита в руке нет" % label)
			action("block", true)
			await pframes(1)
			action("block", false)
			await pframes(6)
			ok(hero.DodgeRoll.IsRolling and tree.get("parameters/Dodge/active"), "%s: ПКМ — перекат, клип Dodge_Forward" % label)
			await shot("%s_3_move" % tag)
			await pframes(40)
		MAGE:
			ok(not sh.is_visible_in_tree(), "%s: щита в руке нет" % label)
			hero.Mana.Refill()
			action("block", true)
			await pframes(1)
			action("block", false)
			await pframes(10)
			ok(hero.Barrier.IsActive, "%s: ПКМ — барьер поднят" % label)
			await shot("%s_3_move" % tag)
