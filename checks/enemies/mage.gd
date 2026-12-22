extends SceneTree
# Проверки скелета-мага (шаг 7). Запуск:
#   godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
# Сцена features/dev_tools/mage_test.tscn без автопоявления магов; маги ставятся скриптом.
const Mouse := preload("res://checks/common/mouse.gd")
var fails := 0
var checks := 0
var scene: Node
var hero: CharacterBody3D
var hero_hurtbox: Node
var taken := []      # [damage, source]
var blocked := []    # [absorbed, source]

func check(name: String, cond: bool, detail = "") -> void:
	checks += 1
	print(("PASS " if cond else "FAIL ") + name + ("" if str(detail) == "" else "  [" + str(detail) + "]"))
	if not cond:
		fails += 1

func frames(n: int) -> void:
	for i in n:
		await physics_frame

# Ждёт, пока cond() не станет true, не дольше max кадров. Возвращает число прошедших кадров или -1.
func wait_until(cond: Callable, max_frames: int) -> int:
	for i in max_frames:
		if cond.call():
			return i
		await physics_frame
	return -1 if not cond.call() else max_frames

func mouse_right(pressed: bool) -> void:
	var pos := Vector2(576, 560)
	var mv := InputEventMouseMotion.new()
	mv.position = Mouse.to_window(root, pos)
	mv.global_position = mv.position
	Input.parse_input_event(mv)
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_RIGHT
	ev.button_mask = MOUSE_BUTTON_MASK_RIGHT if pressed else 0
	ev.pressed = pressed
	ev.position = Mouse.to_window(root, pos)
	ev.global_position = ev.position
	Input.parse_input_event(ev)

func state(e: Node) -> String:
	return str(e.StateMachine.Current.name) if is_instance_valid(e) else "<freed>"

func area(e: Node) -> Node:
	return e.StateMachine.get_node("AreaAttack")

func strikes_in_scene() -> Array:
	var out := []
	for n in scene.get_children():
		if n.get_script() != null and str(n.get_script().resource_path).ends_with("AreaStrike.cs"):
			out.append(n)
	return out

func hdist(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()

func clear_enemies() -> void:
	for n in scene.get_children():
		if n is CharacterBody3D and n != hero:
			n.queue_free()
	await frames(2)
	# Удары по площади, оставшиеся от прошлого сценария, дожидаемся (они удаляются сами).
	await wait_until(func(): return strikes_in_scene().is_empty(), 200)

func reset_hero(pos: Vector3) -> void:
	hero.global_position = pos
	hero.velocity = Vector3.ZERO
	hero.rotation = Vector3.ZERO
	if hero.Health.IsDead or hero.Health.Current < hero.Health.MaxHealth:
		hero.Health.Restore()
	await frames(2)
	taken.clear()
	blocked.clear()

func spawn_mage(pos: Vector3) -> Node:
	return scene.SpawnMage(pos)

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	root.size = Vector2i(1152, 648)
	var packed: PackedScene = load("res://features/dev_tools/mage_test.tscn")
	scene = packed.instantiate()
	scene.set("_spawnOnReady", false)
	change_scene_to_node(scene)
	await frames(5)
	hero = scene.get_node("Hero")
	hero.set("_aimDeadZone", 100000.0)
	hero.rotation = Vector3.ZERO
	hero_hurtbox = hero.get_node("HurtboxComponent")
	hero_hurtbox.HitTaken.connect(func(d, s): taken.append([d, s]))
	hero_hurtbox.HitBlocked.connect(func(a, s): blocked.append([a, s]))
	await frames(2)

	await t_data()
	await t_circle_and_damage()
	await t_step_out()
	await t_keep_distance()
	await t_interrupt_windup()
	await t_strike_after_death()
	await t_death_in_states()
	await t_target_dies_or_removed()
	await t_other_enemies()
	await t_shield()
	await t_through_wall()
	await t_many_mages()

	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)

# ---------- 0: данные и характеристики ----------
func t_data() -> void:
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -30))
	await frames(2)
	var d: Resource = m.Def
	print("   маг: HP %s, бег %s, броня %s, AttackRange %s, Preferred %s, Min %s, урон %s, радиус %s, задержка %s" % [m.Health.MaxHealth, m.MoveSpeed, m.Stats.GetStat(14), d.AttackRange, d.PreferredRange, d.MinRange, d.AttackDamage, d.AreaRadius, d.AreaDelay])
	check("0: Id = skeleton_mage, ресурс MageDef", d.Id == "skeleton_mage" and d.get_script().resource_path.ends_with("MageDef.cs"))
	check("0: маг хрупкий (здоровье 20) и медленный (бег 3,5 < 5 у мелкого)", is_equal_approx(m.Health.MaxHealth, 20.0) and is_equal_approx(m.MoveSpeed, 3.5), "%s / %s" % [m.Health.MaxHealth, m.MoveSpeed])
	check("0: перезарядка не меньше задержки круга", d.AttackCooldown >= d.AreaDelay)
	var staff: Node = m.get_node_or_null("Model/Rig/Skeleton3D/StaffSlot/Skeleton_Staff")
	check("0: посох в правой руке (handslot.r)", staff != null and m.get_node("Model/Rig/Skeleton3D/StaffSlot").bone_name == "handslot.r")
	var ap: AnimationPlayer = m.get_node("Model/AnimationPlayer")
	check("0: Idle и Running_A зациклены", ap.get_animation("Idle").loop_mode == Animation.LOOP_LINEAR and ap.get_animation("Running_A").loop_mode == Animation.LOOP_LINEAR)
	check("0: клип каста Spellcast_Raise есть", str(m.AttackAnimation) == "Spellcast_Raise" and ap.has_animation("Spellcast_Raise"))
	m.queue_free()
	await frames(2)

# ---------- 1–2: круг виден до удара, стоящая цель получает урон ----------
func t_circle_and_damage() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -9))
	var a := area(m)
	var seen_attack := await wait_until(func(): return state(m) == "AreaAttack", 300)
	check("1: маг начал каст (AreaAttack)", seen_attack >= 0, state(m))
	var anim_ok: bool = m.get_node("Model/AnimationPlayer").current_animation == "Spellcast_Raise"
	check("1: в замахе идёт клип Spellcast_Raise", anim_ok, m.get_node("Model/AnimationPlayer").current_animation)
	var hero_pos := hero.global_position
	var f := await wait_until(func(): return a.LastStrike != null, 120)
	var s: Node3D = a.LastStrike
	check("1: через замах (0,8 с) поставлен круг", f >= 40 and f <= 55 and s != null, "кадров %d" % f)
	if s == null:
		return
	check("1: круг в точке героя на полу", hdist(s.global_position, hero_pos) < 0.05 and absf(s.global_position.y) < 0.001, "%s / %s" % [s.global_position, hero_pos])
	check("1: радиус 2, задержка 1 с, предупреждение видно, удара ещё нет", is_equal_approx(s.Radius, 2.0) and is_equal_approx(s.Delay, 1.0) and s.IsWarningVisible and not s.HasStruck)
	var warn: MeshInstance3D = s.get_node("Warning")
	var col: Color = warn.material_override.albedo_color if warn.material_override else Color.BLACK
	check("1: цвет круга мага фиолетовый, не оранжевый посоха героя", col.b > 0.9 and col.r < 0.7, col)
	var hit_mask: int = s.get_node("HitboxComponent").collision_mask
	check("1: маска удара — только зона героя (8)", hit_mask == 8, hit_mask)
	var h0: float = hero.Health.Current
	var visible_frames := 0
	var struck_at := -1
	for i in 75:
		await physics_frame
		if not is_instance_valid(s):
			break
		if s.IsWarningVisible and not s.HasStruck:
			visible_frames += 1
		elif s.HasStruck and struck_at < 0:
			struck_at = i
	check("2: круг виден ~1 с до удара", visible_frames >= 57 and visible_frames <= 61, "кадров с кругом %d, удар на %d" % [visible_frames, struck_at])
	check("2: стоящий герой получил урон один раз", taken.size() == 1 and hero.Health.Current < h0, "taken %s, здоровье %s -> %s" % [taken, h0, hero.Health.Current])
	if taken.size() > 0:
		check("2: источник урона — центр круга", hdist(taken[0][1], hero_pos) < 0.05, taken[0][1])
	await wait_until(func(): return strikes_in_scene().is_empty(), 60)
	check("2: сработавший круг удалился сам", strikes_in_scene().is_empty())
	m.queue_free()

# ---------- 3: вышедший из круга урона не получает ----------
func t_step_out() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -9))
	var a := area(m)
	await wait_until(func(): return a.LastStrike != null, 400)
	var s: Node3D = a.LastStrike
	var center := s.global_position
	# Настоящий бег: действие move_right зажато 0,5 с (6 м/с → ~3 м).
	Input.action_press("move_right")
	await frames(30)
	Input.action_release("move_right")
	var out_dist := hdist(hero.global_position, center)
	var struck := await wait_until(func(): return not is_instance_valid(s) or s.HasStruck, 60)
	await frames(10)
	check("3: герой выбежал из круга до удара (дальше радиуса 2 + 0,5 зоны героя)", out_dist > 2.5, "%.2f м" % out_dist)
	check("3: удар сработал, но вышедший герой урона не получил", struck >= 0 and taken.is_empty(), "taken %s" % [taken])
	m.queue_free()

# ---------- 4: держит дистанцию и отходит ----------
func t_keep_distance() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -20))
	var d: Resource = m.Def
	var states := {}
	var max_speed := 0.0
	var dist_at_3s := 0.0
	for i in 420:
		await physics_frame
		states[state(m)] = true
		var v: Vector3 = m.velocity
		max_speed = maxf(max_speed, Vector2(v.x, v.z).length())
		if i == 300:
			dist_at_3s = hdist(m.global_position, hero.global_position)
	var dist := hdist(m.global_position, hero.global_position)
	check("4: маг подошёл на дальность каста и стоит (≤ AttackRange, ≥ MinRange)", dist <= d.AttackRange + 0.15 and dist >= d.MinRange and absf(dist - dist_at_3s) < 0.3, "через 5 с %.2f м, через 7 с %.2f м" % [dist_at_3s, dist])
	check("4: бег не быстрее 3,5 м/с", max_speed <= 3.6, "%.2f" % max_speed)
	check("4: кастовал, в MeleeAttack не входил", states.has("AreaAttack") and not states.has("MeleeAttack"), states.keys())
	# Герой подходит на 6 м (между MinRange и PreferredRange): маг стоит в KeepDistance и не отходит.
	var dir: Vector3 = (hero.global_position - m.global_position).normalized()
	hero.global_position = m.global_position + dir * 6.0
	await wait_until(func(): return state(m) == "KeepDistance", 300)
	var p0: Vector3 = m.global_position
	var states2 := {}
	for i in 120:
		await physics_frame
		states2[state(m)] = true
	check("4: герой на 6 м — маг в KeepDistance/AreaAttack, стоит на месте", hdist(m.global_position, p0) < 0.3 and not states2.has("Chase"), "сдвиг %.2f, состояния %s" % [hdist(m.global_position, p0), states2.keys()])
	# Герой подходит вплотную (2 м): маг отходит.
	await wait_until(func(): return state(m) == "KeepDistance", 300)
	hero.global_position = m.global_position + (hero.global_position - m.global_position).normalized() * 2.0
	await frames(2)
	var d0 := hdist(m.global_position, hero.global_position)
	var retreated := false
	var casts0: int = area(m).StrikesPlaced
	var cast_close := false
	for i in 150:
		await physics_frame
		if area(m).StrikesPlaced > casts0 and hdist(m.global_position, hero.global_position) < d.MinRange:
			cast_close = true
		if hdist(m.global_position, hero.global_position) >= d.MinRange:
			retreated = true
			break
	check("4: от героя ближе MinRange маг отходит дальше 4 м", retreated, "было %.2f, стало %.2f" % [d0, hdist(m.global_position, hero.global_position)])
	check("4: при свободном отходе вблизи не кастует", not cast_close)
	m.queue_free()

# ---------- 5: попадание в замахе сбивает каст ----------
func t_interrupt_windup() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -9))
	var a := area(m)
	await wait_until(func(): return state(m) == "AreaAttack" and a.TimeInState > 0.3, 400)
	var placed0: int = a.StrikesPlaced
	m.get_node("HurtboxComponent").TakeHit(1.0, hero.global_position)
	await frames(1)
	check("5: попадание в замахе — HitStun", state(m) == "HitStun", state(m))
	await frames(40)
	check("5: круг не поставлен", a.StrikesPlaced == placed0 and strikes_in_scene().is_empty(), "поставлено %d, в сцене %d" % [a.StrikesPlaced - placed0, strikes_in_scene().size()])
	await frames(70)
	check("5: урона по герою нет", taken.is_empty(), taken)
	# После оглушения каст снова возможен (отсчёт не тратился).
	var again := await wait_until(func(): return a.StrikesPlaced > placed0, 200)
	check("5: после оглушения маг снова кастует", again >= 0)
	m.queue_free()

# ---------- 6: поставленный круг бьёт и после смерти мага ----------
func t_strike_after_death() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -9))
	var a := area(m)
	await wait_until(func(): return a.LastStrike != null, 400)
	var s: Node3D = a.LastStrike
	m.get_node("HealthComponent").TakeDamage(1000.0)
	await frames(1)
	check("6: маг мёртв, круг остался", m.IsDead and is_instance_valid(s) and not s.HasStruck)
	var sw: WeakRef = weakref(s)
	await wait_until(func(): return sw.get_ref() == null or sw.get_ref().HasStruck, 80)
	await frames(5)
	check("6: круг сработал после смерти мага, герой получил урон", taken.size() == 1, taken)
	var wr: WeakRef = weakref(m)
	await wait_until(func(): return wr.get_ref() == null, 200)
	check("6: мёртвый маг удалён", wr.get_ref() == null)

# ---------- 7: смерть мага в каждом состоянии ----------
func die_in(label: String, cond: Callable, max_frames: int) -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -9) if label != "Chase" else Vector3(0, 0, -20))
	var died := [0]
	m.Died.connect(func(): died[0] += 1)
	var f := await wait_until(cond.bind(m), max_frames)
	if f < 0:
		check("7: смерть в %s — состояние не наступило" % label, false, state(m))
		m.queue_free()
		return
	var st := state(m)
	var placed0: int = area(m).StrikesPlaced
	m.get_node("HealthComponent").TakeDamage(1000.0)
	await frames(2)
	var hurt_off: bool = not m.get_node("HurtboxComponent").monitorable
	var hit_off: bool = not m.get_node("HitboxComponent").monitoring
	check("7: смерть в %s: Died один раз, Dead, зоны выключены, вне группы" % label, died[0] == 1 and state(m) == "Dead" and hurt_off and hit_off and not m.is_in_group("enemies"), "было %s, died %d, now %s" % [st, died[0], state(m)])
	await frames(80)
	check("7: смерть в %s: новых кругов нет" % label, area(m).StrikesPlaced == placed0 if is_instance_valid(m) else true)
	var wr: WeakRef = weakref(m)
	await wait_until(func(): return wr.get_ref() == null, 200)
	check("7: смерть в %s: узел удалён" % label, wr.get_ref() == null)

func t_death_in_states() -> void:
	# Idle: первый кадр после появления.
	await die_in("Idle", func(m): return state(m) == "Idle", 5)
	await die_in("Chase", func(m): return state(m) == "Chase", 120)
	await die_in("KeepDistance", func(m): return state(m) == "KeepDistance", 300)
	await die_in("AreaAttack/замах", func(m): return state(m) == "AreaAttack" and area(m).Phase == 0 and area(m).TimeInState > 0.2, 400)
	await die_in("AreaAttack/активная", func(m): return state(m) == "AreaAttack" and area(m).Phase == 1, 400)
	await die_in("AreaAttack/восстановление", func(m): return state(m) == "AreaAttack" and area(m).Phase == 2, 400)
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -9))
	var died := [0]
	m.Died.connect(func(): died[0] += 1)
	await wait_until(func(): return state(m) == "KeepDistance", 300)
	m.get_node("HurtboxComponent").TakeHit(1.0, hero.global_position)
	await frames(1)
	var st := state(m)
	m.get_node("HealthComponent").TakeDamage(1000.0)
	await frames(2)
	check("7: смерть в HitStun: Died один раз, Dead", st == "HitStun" and died[0] == 1 and state(m) == "Dead", "было %s" % st)
	var wr: WeakRef = weakref(m)
	await wait_until(func(): return wr.get_ref() == null, 200)
	check("7: смерть в HitStun: узел удалён", wr.get_ref() == null)

# ---------- 8: смерть и удаление цели посреди каста ----------
func t_target_dies_or_removed() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var m := spawn_mage(Vector3(0, 0, -9))
	var a := area(m)
	await wait_until(func(): return state(m) == "AreaAttack" and a.TimeInState > 0.3, 400)
	var placed0: int = a.StrikesPlaced
	hero.Health.TakeDamage(10000.0)
	await frames(1)
	check("8: смерть героя в замахе — маг сразу в Idle", state(m) == "Idle", state(m))
	await frames(180)
	check("8: мёртвому герою кругов не ставится, маг стоит в Idle", a.StrikesPlaced == placed0 and state(m) == "Idle", "%d, %s" % [a.StrikesPlaced - placed0, state(m)])
	hero.Health.Restore()
	var back := await wait_until(func(): return a.StrikesPlaced > placed0, 400)
	check("8: ожившего героя маг снова бьёт", back >= 0)
	# Круг уже стоит, цель умерла до удара: удар срабатывает без ошибок, урона нет.
	await wait_until(func(): return not is_instance_valid(a.LastStrike) or a.LastStrike.HasStruck, 80)
	await wait_until(func(): return a.LastStrike != null and not a.LastStrike.HasStruck, 400)
	var s: Node3D = a.LastStrike
	taken.clear()
	hero.Health.TakeDamage(10000.0)
	var sw: WeakRef = weakref(s)
	await wait_until(func(): return sw.get_ref() == null or sw.get_ref().HasStruck, 80)
	await frames(5)
	check("8: круг над мёртвым героем срабатывает без урона", taken.is_empty(), taken)
	hero.Health.Restore()
	m.queue_free()
	await clear_enemies()

	# Удаление цели из дерева посреди замаха: отдельная цель-манекен на слое зоны героя.
	var dummy := Node3D.new()
	var hc: Node = load("res://shared/components/HealthComponent.cs").new()
	hc.name = "HealthComponent"
	dummy.add_child(hc)
	scene.add_child(dummy)
	dummy.global_position = Vector3(-8, 0, 6)
	var m2: Node = scene.get("_mageScene").instantiate()
	m2.position = Vector3(-8, 0, -3)
	m2.Setup(dummy)
	scene.add_child(m2)
	var a2 := area(m2)
	var ok := await wait_until(func(): return state(m2) == "AreaAttack" and a2.TimeInState > 0.3, 400)
	var placed2: int = a2.StrikesPlaced
	scene.remove_child(dummy)
	await frames(2)
	check("8: удалённая из дерева цель — маг в Idle", ok >= 0 and state(m2) == "Idle", state(m2))
	dummy.free()
	await frames(120)
	check("8: после удаления цели кругов нет, ошибок нет", a2.StrikesPlaced == placed2 and state(m2) == "Idle")
	m2.queue_free()

# ---------- 9: другие враги в круге урона не получают ----------
func t_other_enemies() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	# Мелкие скелеты без цели (Setup не вызван) стоят в покое прямо в круге у героя.
	var minion_scene: PackedScene = load("res://features/enemies/skeleton_minion/skeleton_minion.tscn")
	var minions := []
	for p in [Vector3(1.2, 0, 0), Vector3(-1.2, 0, 0), Vector3(0, 0, 1.3)]:
		var mn: Node3D = minion_scene.instantiate()
		mn.position = p
		scene.add_child(mn)
		minions.append(mn)
	# Второй маг тоже стоит в круге, первый кастует.
	var m := spawn_mage(Vector3(0, 0, -9))
	var a := area(m)
	await frames(3)
	var hp0 := []
	for mn in minions:
		hp0.append(mn.Health.Current)
	await wait_until(func(): return a.LastStrike != null, 400)
	var s: Node3D = a.LastStrike
	var center := s.global_position
	var inside := 0
	for mn in minions:
		if hdist(mn.global_position, center) < 2.0:
			inside += 1
	var sw: WeakRef = weakref(s)
	await wait_until(func(): return sw.get_ref() == null or sw.get_ref().HasStruck, 80)
	await frames(10)
	var same := true
	for i in minions.size():
		if minions[i].Health.Current != hp0[i]:
			same = false
	check("9: скелеты в круге (%d из 3) урона не получили, герой получил" % inside, inside == 3 and same and taken.size() == 1, "taken %d" % taken.size())
	check("9: сам маг урона от своих кругов не получает", is_equal_approx(m.Health.Current, m.Health.MaxHealth))
	for mn in minions:
		mn.queue_free()
	m.queue_free()

# ---------- 10: щит героя и удар по площади ----------
func shield_case(label: String, offset: Vector3, face_center: bool, expect_block: bool) -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var shield: Node = hero.Shield
	# Щит полный: восстановление идёт только с опущенным щитом.
	mouse_right(false)
	await wait_until(func(): return shield.Durability == shield.MaxDurability and not shield.IsBroken, 600)
	mouse_right(true)
	await frames(2)
	var m := spawn_mage(Vector3(0, 0, -9))
	var a := area(m)
	await wait_until(func(): return a.LastStrike != null, 400)
	var s: Node3D = a.LastStrike
	var center := s.global_position
	if label.begins_with("в 1,5 м от центра лицом"):
		check("10: зона удара мага Unblockable (наследуется от area_strike.tscn)", s.get_node("HitboxComponent").Unblockable == true, "Unblockable %s" % s.get_node("HitboxComponent").Unblockable)
	# Герой отходит от центра внутри круга и встаёт лицом к центру или спиной к нему.
	hero.global_position = center + offset
	var to_center := center - hero.global_position
	to_center.y = 0
	var yaw: float = 0.0
	if to_center.length() > 0.01:
		var dir := to_center.normalized() if face_center else -to_center.normalized()
		yaw = atan2(-dir.x, -dir.z)
	hero.rotation = Vector3(0, yaw, 0)
	taken.clear(); blocked.clear()
	var d0: float = shield.Durability
	var h0: float = hero.Health.Current
	var sw: WeakRef = weakref(s)
	await wait_until(func(): return sw.get_ref() == null or sw.get_ref().HasStruck, 80)
	await frames(6)
	var got_block: bool = blocked.size() == 1 and taken.is_empty() and hero.Health.Current == h0 and shield.Durability < d0
	var got_hit: bool = taken.size() == 1 and blocked.is_empty() and is_equal_approx(h0 - hero.Health.Current, 15.0) and shield.Durability == d0
	check("10: щит, %s — %s" % [label, "блок" if expect_block else "урон"], shield.IsRaised and (got_block if expect_block else got_hit), "raised %s, blocked %s, taken %s, здоровье %s→%s, прочность %s→%s" % [shield.IsRaised, blocked, taken, h0, hero.Health.Current, d0, shield.Durability])
	mouse_right(false)
	await frames(2)
	m.queue_free()

# Щит круг мага не блокирует (Unblockable у зоны удара): урон 15 в здоровье при любом положении центра.
func t_shield() -> void:
	await shield_case("в 1,5 м от центра лицом к центру", Vector3(1.5, 0, 0), true, false)
	await shield_case("в 1,5 м от центра спиной к центру", Vector3(1.5, 0, 0), false, false)
	await shield_case("в 1,5 м от центра боком (центр слева)", Vector3(0, 0, 1.5), false, false)
	await shield_case("в центре круга (не сдвинулся), спиной к магу", Vector3.ZERO, false, false)

# ---------- 11: удар через стену (черновое решение) ----------
func t_through_wall() -> void:
	await clear_enemies()
	await reset_hero(Vector3(6, 0, -2))
	# Стена в (6, 1,25, −5) шириной 6 м по X: маг за ней.
	var m := spawn_mage(Vector3(6, 0, -9))
	var a := area(m)
	var f := await wait_until(func(): return a.LastStrike != null, 300)
	if f >= 0:
		var s: Node3D = a.LastStrike
		var sw: WeakRef = weakref(s)
		await wait_until(func(): return sw.get_ref() == null or sw.get_ref().HasStruck, 80)
		await frames(5)
	check("11: маг за стеной ставит круг и попадает (без линии видимости)", f >= 0 and taken.size() == 1, "кадр %d, taken %d" % [f, taken.size()])
	m.queue_free()

# ---------- 12: несколько магов одновременно ----------
func t_many_mages() -> void:
	await clear_enemies()
	await reset_hero(Vector3.ZERO)
	var mages := []
	for p in [Vector3(-7, 0, -9), Vector3(0, 0, -11), Vector3(7, 0, -9), Vector3(-9, 0, 6)]:
		mages.append(spawn_mage(p))
	var placed_seen := 0
	var struck := [0]
	var watched := {}
	for i in 600:
		await physics_frame
		for mg in mages:
			var s = area(mg).LastStrike
			if s != null and not watched.has(s.get_instance_id()):
				watched[s.get_instance_id()] = s
				placed_seen += 1
				s.Struck.connect(func(): struck[0] += 1)
		if hero.Health.Current < 40:
			hero.Health.Restore()
	await frames(80)
	var per := []
	for mg in mages:
		per.append(area(mg).StrikesPlaced)
	var min_gap := 100.0
	for i in mages.size():
		for j in range(i + 1, mages.size()):
			min_gap = minf(min_gap, hdist(mages[i].global_position, mages[j].global_position))
	var ok_each := true
	for n in per:
		if n < 2:
			ok_each = false
	check("12: четыре мага за 10 с: каждый поставил не меньше 2 кругов", ok_each, per)
	check("12: все поставленные круги сработали, каждый попал по стоящему герою", struck[0] == placed_seen and taken.size() == placed_seen, "кругов %d, сработало %d, попаданий %d" % [placed_seen, struck[0], taken.size()])
	check("12: маги не стоят друг в друге (больше 0,9 м)", min_gap > 0.9, "%.2f" % min_gap)
	for mg in mages:
		mg.get_node("HealthComponent").TakeDamage(1000.0)
	await frames(200)
	check("12: все маги удалены, круги исчезли", strikes_in_scene().is_empty())
