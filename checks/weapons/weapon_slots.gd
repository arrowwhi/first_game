extends SceneTree
# Новые сценарии слотов оружия (шаг 5): 1–4, 8, 9 на melee_test.tscn; 5–7 в главной сцене.
# godot-mono --headless --path . --fixed-fps 60 -s weapon_slots.gd
const Mouse := preload("res://checks/common/mouse.gd")

var fails := 0
var passes := 0
var scene: Node
var hero: Node
var proj: Node3D

func check(name: String, ok: bool, detail := "") -> void:
	print(("PASS " if ok else "FAIL ") + name + ("" if detail == "" else "  [" + str(detail) + "]"))
	if ok: passes += 1
	else: fails += 1

func frames(n: int) -> void:
	for i in n:
		await physics_frame
	await process_frame

func def(id: String) -> Resource:
	return load("res://data/weapons/%s.tres" % id)

func key_x(pressed: bool, echo := false) -> void:
	var ev := InputEventKey.new()
	ev.physical_keycode = KEY_X
	ev.keycode = KEY_X
	ev.pressed = pressed
	ev.echo = echo
	Input.parse_input_event(ev)

func rmb(pressed: bool) -> void:
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_RIGHT
	ev.button_mask = MOUSE_BUTTON_MASK_RIGHT if pressed else 0
	ev.pressed = pressed
	ev.position = Mouse.to_window(root, Vector2(900, 500))
	ev.global_position = ev.position
	Input.parse_input_event(ev)

func use_slot(slot: int) -> void:
	if hero.ActiveSlot != slot:
		hero.SwapWeapon()

func hp_of(n: String) -> float:
	return scene.get_node(n + "/HealthComponent").Current

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	root.size = Vector2i(1152, 648)
	scene = load("res://features/player/melee_test.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	await frames(3)
	hero = scene.get_node("Hero")
	hero.set("_aimDeadZone", 100000.0)
	hero.rotation = Vector3.ZERO
	proj = Node3D.new()
	proj.name = "Proj"
	scene.add_child(proj)
	hero.ProjectileParent = proj
	var changed := [0]
	hero.connect("WeaponsChanged", func(): changed[0] += 1)

	# ---------- 1. Смена туда-обратно, в том числе посреди атаки ----------
	var sword = hero.GetWeapon(0)
	var bow = hero.GetWeapon(1)
	check("1: старт — слот 1 меч, слот 2 лук, в руках меч, оба узла Weapon1/Weapon2", sword.Def.Id == "sword" and bow.Def.Id == "bow" and hero.Weapon == sword and hero.ActiveSlot == 0 and sword.name == "Weapon1" and bow.name == "Weapon2" and sword.Enabled and not bow.Enabled)
	check("1: ProjectileParent героя раздан обоим оружиям", sword.ProjectileParent == proj and bow.ProjectileParent == proj)
	var s_end := [0]
	sword.connect("AttackEnded", func(): s_end[0] += 1)
	var hp_front0 := hp_of("TargetFront")
	var ok: bool = hero.TryAttack()
	await frames(3)
	var busy: bool = sword.IsBusy
	hero.SwapWeapon()
	var st := [sword.IsBusy, sword.Enabled, hero.Weapon == bow, hero.ActiveSlot, changed[0], s_end[0], bow.Enabled]
	await frames(30)
	check("1a: смена посреди замаха — замах прерван (AttackEnded), меч выключен, в руках лук, ActiveSlot 1, WeaponsChanged", ok and busy and st == [false, false, true, 1, 1, 1, true], str(st))
	check("1a: прерванный замах не ударил", hp_of("TargetFront") == hp_front0, "%s → %s" % [hp_front0, hp_of("TargetFront")])
	var b_end := [0]
	bow.connect("AttackEnded", func(): b_end[0] += 1)
	ok = hero.TryAttack()
	await frames(5)
	busy = bow.IsBusy
	hero.SwapWeapon()
	var st2 := [bow.IsBusy, bow.Enabled, hero.Weapon == sword, hero.ActiveSlot, changed[0], b_end[0]]
	await frames(40)
	check("1b: смена посреди натяжения — стрела не вылетела, лук выключен, в руках меч", ok and busy and st2 == [false, false, true, 0, 2, 1] and proj.get_child_count() == 0, str(st2) + " снарядов %d" % proj.get_child_count())
	hero.SetWeaponInSlot(1, def("staff"))
	var staff = hero.GetWeapon(1)
	check("1c: SetWeaponInSlot(1, staff) — новый узел Weapon2, WeaponsChanged, меч в руках", staff.Def.Id == "staff" and staff.name == "Weapon2" and changed[0] == 3 and hero.Weapon == sword and not staff.Enabled)
	await frames(2)
	check("1c: старый лук удалён", not is_instance_valid(bow))
	hero.SwapWeapon()
	await frames(2)
	ok = hero.TryAttack()
	await frames(5)
	busy = staff.IsBusy
	hero.SwapWeapon()
	await frames(40)
	check("1c: смена посреди каста — каст прерван, снаряда нет", ok and busy and not staff.IsBusy and proj.get_child_count() == 0 and hero.Weapon == sword, "снарядов %d" % proj.get_child_count())
	# Клавиша X: одно нажатие — одна смена, эхо не считается.
	var c0: int = changed[0]
	key_x(true)
	await frames(1)
	var after_press: int = hero.ActiveSlot
	key_x(true, true)
	await frames(1)
	key_x(false)
	await frames(1)
	check("1d: X — одна смена, эхо зажатой клавиши не меняет", after_press == 1 and hero.ActiveSlot == 1 and changed[0] == c0 + 1, "слот %d → %d, сигналов +%d" % [after_press, hero.ActiveSlot, changed[0] - c0])
	hero.SetWeaponInSlot(1, null)
	check("1e: пустой слот в руках — берётся второй; SwapWeapon при пустом втором ничего не делает", hero.ActiveSlot == 0 and hero.Weapon == sword and hero.GetWeapon(1) == null)
	var c1: int = changed[0]
	hero.SwapWeapon()
	check("1e: смена на пустой слот — ничего", hero.ActiveSlot == 0 and changed[0] == c1)
	hero.SetWeaponInSlot(1, def("bow"))
	bow = hero.GetWeapon(1)
	await frames(60)

	# ---------- 2. Выпущенное до смены долетает и даёт DamageDealt ----------
	var dealt := []
	hero.connect("DamageDealt", func(t, d, c): dealt.append([t.get_parent().name, d, hero.ActiveSlot]))
	use_slot(1)
	await frames(2)
	ok = hero.TryAttack()
	for i in 30:
		await frames(1)
		if proj.get_child_count() > 0: break
	hero.SwapWeapon()
	await frames(40)
	check("2a: стрела, выпущенная до смены, попала и дала DamageDealt (в руках уже меч)", ok and dealt.size() == 1 and dealt[0][2] == 0, str(dealt))
	hero.SetWeaponInSlot(1, def("meteor_staff"))
	use_slot(1)
	await frames(2)
	dealt.clear()
	ok = hero.TryAttack()
	var strike: Node = null
	for i in 30:
		await frames(1)
		for c in proj.get_children():
			if c.has_signal("Struck"): strike = c
		if strike != null: break
	var strike_found := strike != null
	var strike_pos: Vector3 = strike.global_position if strike != null else Vector3(99, 99, 99)
	hero.SwapWeapon()
	await frames(60)
	check("2b: удар по площади, поставленный до смены, сработал и дал DamageDealt", ok and strike_found and dealt.size() >= 1 and dealt.all(func(x): return x[2] == 0), str(dealt))
	check("2b: без прицела (мёртвая зона) удар под ногами героя", strike_pos.distance_to(hero.global_position) < 0.05, str(strike_pos))

	# ---------- 3. Модель в руке и клип по оружию ----------
	var hold: Node = hero.get_node("Model/Rig/Skeleton3D/handslot_r/WeaponHold")
	var tree: AnimationTree = hero.get_node("AnimationTree")
	check("3: встроенные мечи Knight.glb на handslot_r скрыты", not hero.get_node("Model/Rig/Skeleton3D/handslot_r/1H_Sword").visible and not hero.get_node("Model/Rig/Skeleton3D/handslot_r/2H_Sword").visible)
	for id in ["sword", "bow", "staff", "meteor_staff"]:
		var d = def(id)
		hero.SetWeaponInSlot(0, d)
		use_slot(0)
		await frames(2)
		var visible_models := hold.get_children().filter(func(m): return m.visible and not m.is_queued_for_deletion())
		var clip: StringName = tree.tree_root.get_node("AttackClip").animation
		var w = hero.Weapon
		var len: float = tree.get_animation(clip).length
		var want_scale: float = len * w.AttackSpeed / w.ActionDuration
		var scale: float = tree.get("parameters/AttackSpeed/scale")
		check("3: %s — видна одна модель (%s), клип %s, масштаб %.3f = %.3f / (%.3f / %.2f)" % [id, d.Model.resource_path.get_file(), clip, scale, len, w.ActionDuration, w.AttackSpeed],
			visible_models.size() == 1 and visible_models[0].scene_file_path == d.Model.resource_path and clip == d.AttackAnimation and absf(scale - want_scale) < 0.001,
			"видимых %d" % visible_models.size())
	hero.Stats.SetPrimaryBase(2, 100.0)
	await frames(1)
	var w3 = hero.Weapon
	var sc3: float = tree.get("parameters/AttackSpeed/scale")
	var len3: float = tree.get_animation(tree.tree_root.get_node("AttackClip").animation).length
	check("3: скорость атаки ×2 — клип ×2 (%.3f)" % sc3, absf(w3.AttackSpeed - 2.0) < 0.001 and absf(sc3 - len3 * 2.0 / w3.ActionDuration) < 0.001)
	hero.Stats.SetPrimaryBase(2, 0.0)
	await frames(1)
	# Два героя: клип одного не меняет клип другого (resource_local_to_scene).
	var hero2 = load("res://features/player/hero.tscn").instantiate()
	scene.add_child(hero2)
	hero2.global_position = Vector3(30, 0, 30)
	await frames(2)
	hero2.SwapWeapon()
	await frames(1)
	check("3: у второго героя своё дерево анимаций: его лук не меняет клип первого", tree.tree_root != hero2.get_node("AnimationTree").tree_root and tree.tree_root.get_node("AttackClip").animation == &"Spellcast_Shoot" and hero2.get_node("AnimationTree").tree_root.get_node("AttackClip").animation == &"1H_Ranged_Shoot")
	hero2.queue_free()

	# ---------- 4. Щит только с мечом, пересчёт при смене ----------
	hero.SetWeaponInSlot(0, def("sword"))
	hero.SetWeaponInSlot(1, def("bow"))
	use_slot(0)
	await frames(2)
	var shield = hero.Shield
	var avail := []
	shield.connect("AvailableChanged", func(a): avail.append(a))
	rmb(true)
	await frames(3)
	var raised_sword: bool = shield.IsRaised
	hero.SwapWeapon()
	await frames(2)
	var s_bow := [shield.Available, shield.IsRaised]
	hero.SwapWeapon()
	await frames(3)
	var s_back := [shield.Available, shield.IsRaised]
	rmb(false)
	await frames(2)
	check("4: с мечом щит поднят по ПКМ; смена на лук — щит недоступен и опущен; обратно на меч с зажатой ПКМ — снова поднят",
		raised_sword and s_bow == [false, false] and s_back == [true, true] and avail == [false, true], "лук %s, меч %s, AvailableChanged %s" % [s_bow, s_back, avail])
	check("4: щит опущен после отпускания ПКМ", not shield.IsRaised)

	# ---------- 8. Быстрое переключение не обходит задержку ----------
	for id in ["sword", "bow", "staff"]:
		hero.SetWeaponInSlot(0, def(id))
		hero.SetWeaponInSlot(1, def("sword") if id != "sword" else def("bow"))
		use_slot(0)
		await frames(120)
		var w8 = hero.Weapon
		var cycle: int = roundi(60.0 / w8.Def.AttackSpeed)
		var succ := []
		for i in 160:
			hero.SwapWeapon()
			hero.SwapWeapon()
			if hero.TryAttack():
				succ.append(i)
			await physics_frame
		var gaps := []
		for i in range(1, succ.size()): gaps.append(succ[i] - succ[i - 1])
		check("8: %s — смена туда-обратно каждый кадр: атака раз в %d кадров, как без смены" % [id, cycle], succ.size() >= 3 and gaps.all(func(g): return absi(g - cycle) <= 1), str(gaps))
		await frames(60)

	# ---------- 9. Лук: после вылета стрелы не занят ----------
	hero.SetWeaponInSlot(0, def("bow"))
	hero.SetWeaponInSlot(1, def("sword"))
	use_slot(0)
	await frames(80)
	hero.set("_aimDeadZone", 0.3)
	var speed: float = hero.Stats.GetStat(15)
	Input.action_press("move_right")
	await frames(10)
	var bw = hero.Weapon
	var f_start := 0
	ok = hero.TryAttack()
	await frames(5)
	var v_draw: float = hero.velocity.x
	var busy_draw: bool = bw.IsBusy
	await frames(10)
	var busy_after: bool = bw.IsBusy
	var v_after: float = hero.velocity.x
	var rot0: float = hero.rotation.y
	hero.AimAtWorldPoint(hero.global_position + Vector3(5, 0, 0))
	var rot1: float = hero.rotation.y
	var again: bool = hero.TryAttack()
	var n := 0
	while not hero.TryAttack() and n < 100:
		await physics_frame
		n += 1
	Input.action_release("move_right")
	check("9: натяжение — занят, бег ×0,4 (%.2f из %.2f)" % [v_draw, speed], ok and busy_draw and absf(v_draw - speed * 0.4) < 0.05)
	check("9: после вылета стрелы IsBusy = false, бег полный (%.2f), взгляд поворачивается (%.2f → %.2f)" % [v_after, rot0, rot1], not busy_after and absf(v_after - speed) < 0.05 and absf(rot1 - rot0) > 0.1)
	check("9: следующий выстрел только после задержки (TryAttack false сразу после вылета, true через %d кадров; цикл 40)" % (15 + n), not again and absi(15 + n - 40) <= 1)

	# ---------- 11. Атака играет только верхом тела: ноги бегут ----------
	var atree: AnimationTree = hero.get_node("AnimationTree")
	var att_node = atree.tree_root.get_node("Attack")
	var blk_node = atree.tree_root.get_node("Block")
	var f1 := Array(att_node.get("filters")).map(func(x): return str(x)); f1.sort()
	var f2 := Array(blk_node.get("filters")).map(func(x): return str(x)); f2.sort()
	check("11: у OneShot Attack включён фильтр костей, набор как у Block (%d костей, ног нет)" % f1.size(),
		att_node.filter_enabled and f1 == f2 and f1.size() > 0 and not f1.any(func(x): return "leg" in x or "foot" in x or "hips" in x))
	hero.set("_aimDeadZone", 100000.0)
	var sk: Skeleton3D = hero.get_node("Model/Rig/Skeleton3D")
	var leg := sk.find_bone("upperleg.l")
	var arm := sk.find_bone("upperarm.r")
	for id in ["bow", "sword"]:
		for filt in [true, false]:
			att_node.filter_enabled = filt
			hero.SetWeaponInSlot(0, def(id))
			use_slot(0)
			hero.global_position = Vector3.ZERO
			hero.rotation = Vector3.ZERO
			Input.action_press("move_up")
			await frames(40)
			var down := InputEventAction.new(); down.action = "attack"; down.pressed = true
			Input.parse_input_event(down)
			await frames(10)
			var legs := []
			var arms := []
			for i in 40:
				await physics_frame
				legs.append(sk.get_bone_pose_rotation(leg))
				arms.append(sk.get_bone_pose_rotation(arm))
			var up := InputEventAction.new(); up.action = "attack"; up.pressed = false
			Input.parse_input_event(up)
			Input.action_release("move_up")
			# Насколько поза бедра совпадает с клипом атаки: доля кадров, где бедро ближе 3° к какой-то точке клипа.
			var anim: Animation = atree.get_animation(atree.tree_root.get_node("AttackClip").animation)
			var tr := anim.find_track(NodePath("Rig/Skeleton3D:upperleg.l"), Animation.TYPE_ROTATION_3D)
			var clip_q := []
			for k in 121: clip_q.append(anim.rotation_track_interpolate(tr, anim.length * k / 120.0))
			var near := 0
			for q in legs:
				var best := 999.0
				for c in clip_q: best = minf(best, rad_to_deg(q.angle_to(c)))
				if best < 3.0: near += 1
			var share := near / float(legs.size())
			if filt:
				check("11: %s, бег с зажатой ЛКМ — бедро в позе клипа атаки в %d%% кадров (ноги из бега)" % [id, roundi(share * 100)], share < 0.2)
			else:
				print("     (для сравнения без фильтра: %s — бедро в позе клипа атаки в %d%% кадров)" % [id, roundi(share * 100)])
			await frames(60)
	att_node.filter_enabled = true

	scene.queue_free()
	await frames(5)
	await main_part()

# ---------- 5–7: главная сцена ----------
func main_part() -> void:
	change_scene_to_file("res://app/main.tscn")
	await process_frame
	await process_frame
	await frames(2)
	var main = current_scene
	hero = main.get_node("Hero")
	# Шаг 13: новый профиль — воин с мечом и щитом, второе место пусто. Главная сцена проверяется на паре
	# «меч и лук»: лук ставится во второй слот героя напрямую, как дальше в разделе 6 посох.
	check("5: новый воин — меч в слоте 1, слот 2 пуст", hero.GetWeapon(0).Def.Id == "sword" and hero.GetWeapon(1) == null)
	hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
	var hud = main.get_node("HudRoot")
	var panel = main.get_node("DebugPanel")
	var cam: Camera3D = root.get_camera_3d()
	var projectiles: Node = main.get_node("Projectiles")
	check("5: снаряды героя в главной сцене кладутся в Main/Projectiles", hero.ProjectileParent == projectiles and hero.GetWeapon(0).ProjectileParent == projectiles and hero.GetWeapon(1).ProjectileParent == projectiles)

	# 6. HUD
	var bar = hud.get_node("%WeaponSlotsBar")
	check("6: строка слотов видна, «1. Меч» выделен, «2. Лук»", bar.visible and bar.GetSlotText(0) == "1. Меч" and bar.GetSlotText(1) == "2. Лук" and bar.HighlightedSlot == 0, "%s | %s | %d" % [bar.GetSlotText(0), bar.GetSlotText(1), bar.HighlightedSlot])
	var sword_icon: Texture2D = load("res://data/items/bases/sword.tres").Icon
	var bow_icon: Texture2D = load("res://data/items/bases/bow.tres").Icon
	check("6: значки слотов — значки баз меча и лука", sword_icon != null and bar.GetSlotIcon(0) == sword_icon and bar.GetSlotIcon(1) == bow_icon)
	hero.SwapWeapon()
	check("6: после смены выделен слот 2", bar.HighlightedSlot == 1)
	hero.SetWeaponInSlot(0, load("res://data/weapons/meteor_staff.tres"))
	check("6: замена в слоте 1 — «1. Метеоритный посох»", bar.GetSlotText(0) == "1. Метеоритный посох" and bar.HighlightedSlot == 1, bar.GetSlotText(0))
	check("6: значок слота 1 — значок базы метеоритного посоха", bar.GetSlotIcon(0) == load("res://data/items/bases/meteor_staff.tres").Icon)
	check("6: строка не ловит мышь", bar.mouse_filter == Control.MOUSE_FILTER_IGNORE and bar.get_node("Slots").mouse_filter == Control.MOUSE_FILTER_IGNORE)
	var r: Rect2 = bar.get_global_rect()
	check("6: строка внутри окна", root.get_visible_rect().encloses(r), str(r))

	# 7. Панель
	var rows = panel.get_node("%WeaponRows")
	var c1: OptionButton = rows.get_node("Slot1/Choice")
	var c2: OptionButton = rows.get_node("Slot2/Choice")
	check("7: в списках «пусто» и шесть оружий, выбор совпадает с героем", c1.item_count == 7 and c1.get_item_text(4) == "Метеоритный посох" and c1.selected == 4 and c2.selected == 2 and rows.get_node("Slot2/Active").visible and not rows.get_node("Slot1/Active").visible,
		"%d пунктов, выбрано %d / %d" % [c1.item_count, c1.selected, c2.selected])
	c2.select(3)
	c2.emit_signal("item_selected", 3)
	await frames(1)
	check("7: выбор «Посох» в слоте 2 — у героя в слоте 2 посох и он в руках", hero.GetWeapon(1).Def.Id == "staff" and hero.Weapon == hero.GetWeapon(1) and c2.selected == 3)
	c1.select(0)
	c1.emit_signal("item_selected", 0)
	await frames(1)
	check("7: «пусто» в слоте 1 — слот пуст, HUD «1. —»", hero.GetWeapon(0) == null and c1.selected == 0 and bar.GetSlotText(0) == "1. —")
	check("7: пустой слот без значка", bar.GetSlotIcon(0) == null)
	hero.SetWeaponInSlot(0, load("res://data/weapons/sword.tres"))
	hero.SwapWeapon()
	await frames(1)
	check("7: панель следит за героем — меч в слоте 1 выбран, метка «в руках» у слота 1", c1.selected == 1 and rows.get_node("Slot1/Active").visible and not rows.get_node("Slot2/Active").visible)

	# 5. Удар по площади ровно под курсором
	hero.SetWeaponInSlot(1, load("res://data/weapons/meteor_staff.tres"))
	if hero.ActiveSlot != 1: hero.SwapWeapon()
	await frames(80)
	var staff = hero.Weapon
	check("5: у посоха нет ProjectToFloor", not staff.has_method("ProjectToFloor"))
	for off in [Vector3(4, 0, -3), Vector3(-5, 0, 2), Vector3(2, 0, 6)]:
		await frames(110)
		var p: Vector3 = hero.global_position + off
		p.y = 0.0
		hero.AimAtScreenPoint(cam.unproject_position(p))
		var has_aim: bool = hero.HasAim
		var started: bool = hero.TryAttack()
		var st: Node = null
		for i in 30:
			await physics_frame
			for c in projectiles.get_children():
				if c.has_signal("Struck") and not c.is_queued_for_deletion(): st = c
			if st != null: break
		var pos: Vector3 = st.global_position if st != null else Vector3(999, 0, 0)
		check("5: курсор над полом в %s — удар в %s, ошибка %.4f м" % [p, pos, pos.distance_to(p)], has_aim and started and pos.distance_to(p) < 0.05)
	await frames(110)
	var feet: Vector3 = hero.global_position
	hero.AimAtScreenPoint(cam.unproject_position(feet + Vector3(0, 1.2, 0)))
	var no_aim: bool = not hero.HasAim
	var started2: bool = hero.TryAttack()
	var st2: Node = null
	for i in 30:
		await physics_frame
		for c in projectiles.get_children():
			if c.has_signal("Struck") and not c.is_queued_for_deletion(): st2 = c
		if st2 != null: break
	var pos2: Vector3 = st2.global_position if st2 != null else Vector3(999, 0, 0)
	check("5: курсор в мёртвой зоне — HasAim false, удар под ногами героя (%s, ошибка %.4f)" % [pos2, pos2.distance_to(Vector3(feet.x, 0, feet.z))], no_aim and started2 and pos2.distance_to(Vector3(feet.x, 0, feet.z)) < 0.05)

	print("ИТОГ: проверок %d, провалов %d" % [passes + fails, fails])
	quit(1 if fails > 0 else 0)
