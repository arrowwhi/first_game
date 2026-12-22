extends SceneTree
# Проверки шага 6 (щит). Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s <файл> [-- --shots=<папка>]
const Mouse := preload("res://checks/common/mouse.gd")
var fails := 0
var checks := 0
var shots_dir := ""

var blocked := []   # [absorbed, source]
var taken := []     # [damage, source]
var swings := 0
var ended := 0
var died := 0
var broken_events := []
var raised_events := []

func check(name: String, cond: bool, detail = "") -> void:
	checks += 1
	print(("PASS " if cond else "FAIL ") + name + ("" if str(detail) == "" else "  [" + str(detail) + "]"))
	if not cond:
		fails += 1

func frames(n: int) -> void:
	for i in n:
		await physics_frame
	await process_frame

func mouse(button: int, pressed: bool, pos: Vector2) -> void:
	var mv := InputEventMouseMotion.new()
	mv.position = Mouse.to_window(root, pos)
	mv.global_position = mv.position
	Input.parse_input_event(mv)
	var ev := InputEventMouseButton.new()
	ev.button_index = button
	var mask := MOUSE_BUTTON_MASK_RIGHT if button == MOUSE_BUTTON_RIGHT else MOUSE_BUTTON_MASK_LEFT
	ev.button_mask = mask if pressed else 0
	ev.pressed = pressed
	ev.position = Mouse.to_window(root, pos)
	ev.global_position = ev.position
	Input.parse_input_event(ev)

func key(code: int) -> void:
	for pressed in [true, false]:
		var ev := InputEventKey.new()
		ev.physical_keycode = code
		ev.keycode = code
		ev.pressed = pressed
		Input.parse_input_event(ev)
		await frames(1)

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await RenderingServer.frame_post_draw
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("SHOT " + path)

func wait_events(arr_list: Array, max_frames: int) -> void:
	var n0 := 0
	for a in arr_list:
		n0 += a.size()
	for i in max_frames:
		var n := 0
		for a in arr_list:
			n += a.size()
		if n > n0:
			return
		await physics_frame

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
	run.call_deferred()

# Посох с маской зоны героя: настоящий MagicWeapon, снаряд и удар выпускает он сам (Launch внутри).
func make_staff(scene: Node, def_path: String, pos: Vector3) -> Node3D:
	var w: Node3D = load("res://features/weapons/magic/magic_weapon.tscn").instantiate()
	# Настроенное до добавления в дерево оружие второй раз в _Ready не настраивается.
	w.Setup(load(def_path))
	w.TargetHurtboxMask = 8
	scene.add_child(w)
	w.global_position = pos
	return w

# Восстановление идёт только у опущенного щита: ПКМ отпускается, после полной прочности снова зажимается.
func refill(hero: Node, shield: Node, max_frames: int) -> void:
	mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
	await frames(2)
	await wait_full(shield, max_frames)
	hero.Health.Restore()
	mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
	await frames(2)

func wait_full(shield: Node, max_frames: int) -> void:
	for i in max_frames:
		if shield.Durability == shield.MaxDurability and not shield.IsBroken:
			return
		await physics_frame

const EMPTY := Vector2(576, 560)

func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file("res://features/dev_tools/shield_test.tscn")
	await frames(5)
	var scene: Node = current_scene
	var hero: Node3D = scene.get_node("Hero")
	var shield: Node = hero.Shield
	var hurtbox: Node = hero.get_node("HurtboxComponent")
	var sword: Node = hero.Weapon
	var front: Node = scene.get_node("FrontTurret")
	var back: Node = scene.get_node("BackTurret")
	var hud: Node = scene.get_node("HudRoot")
	var bar: ProgressBar = hud.get_node("%ShieldBar")
	var mesh: Node3D = hero.get_node("Model/Rig/Skeleton3D/handslot_l/Round_Shield")
	var anim: AnimationTree = hero.get_node("AnimationTree")
	hero.set("_aimDeadZone", 100000.0)
	# Первые кадры прицел успел повернуть героя к курсору (0, 0): возвращаем взгляд на −Z.
	hero.rotation = Vector3.ZERO
	await frames(1)
	hurtbox.HitBlocked.connect(func(a, s): blocked.append([a, s]))
	hurtbox.HitTaken.connect(func(d, s): taken.append([d, s]))
	sword.AttackStarted.connect(func(): swings += 1)
	sword.AttackEnded.connect(func(): ended += 1)
	hero.Died.connect(func(): died += 1)
	shield.BrokenChanged.connect(func(b): broken_events.append(b))
	shield.RaisedChanged.connect(func(r): raised_events.append(r))

	var max0: float = shield.MaxDurability
	print("   щит: прочность %s / %s, ShieldDurability %s, Сила %s" % [shield.Durability, max0, hero.Stats.GetStat(21), hero.Stats.GetStat(1)])
	check("0: щит полный, доступен, опущен, полоска видна и полная", shield.Available and not shield.IsRaised and shield.Durability == max0 and max0 > 0 and bar.visible and bar.value == max0 and bar.max_value == max0 and mesh.visible, "%s/%s bar %s/%s vis %s" % [shield.Durability, max0, bar.value, bar.max_value, bar.visible])

	# ---------- 1: снаряд спереди ----------
	mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
	await frames(2)
	check("1: ПКМ по пустому месту поднимает щит", shield.IsRaised)
	var d0: float = shield.Durability
	var h0: float = hero.Health.Current
	blocked.clear(); taken.clear()
	var p1: Node3D = front.Fire()
	await wait_events([blocked, taken], 180)
	await frames(2)
	check("1: снаряд спереди: HitBlocked пришёл, HitTaken нет", blocked.size() == 1 and taken.size() == 0, "blocked %s taken %s" % [blocked, taken])
	var absorbed: float = blocked[0][0] if blocked.size() > 0 else -1.0
	check("1: прочность −урон (10), здоровье не тронуто", is_equal_approx(shield.Durability, d0 - 10.0) and is_equal_approx(absorbed, 10.0) and hero.Health.Current == h0, "прочность %s -> %s, поглощено %s, здоровье %s -> %s" % [d0, shield.Durability, absorbed, h0, hero.Health.Current])
	if blocked.size() > 0:
		var src: Vector3 = blocked[0][1]
		print("   источник снаряда спереди: %s (герой %s)" % [src, hero.global_position])
		check("1: источник снаряда спереди лежит перед героем (z < 0)", src.z < 0.0, src)
	await frames(30)
	var p1_alive := is_instance_valid(p1)
	print("   заблокированный снаряд через 30 кадров: %s" % ("летит дальше, z = %.2f" % p1.global_position.z if p1_alive else "удалён"))

	# ---------- 2: снаряд сзади ----------
	d0 = shield.Durability
	h0 = hero.Health.Current
	blocked.clear(); taken.clear()
	back.Fire()
	await wait_events([blocked, taken], 180)
	await frames(2)
	check("2: снаряд сзади при поднятом щите: в здоровье (−10), прочность не тронута, HitBlocked нет", taken.size() == 1 and blocked.size() == 0 and is_equal_approx(hero.Health.Current, h0 - 10.0) and shield.Durability == d0, "blocked %s taken %s здоровье %s -> %s прочность %s -> %s" % [blocked, taken, h0, hero.Health.Current, d0, shield.Durability])
	if taken.size() > 0:
		check("2: источник снаряда сзади лежит за героем (z > 0)", taken[0][1].z > 0.0, taken[0][1])

	# ---------- 3: граница сектора ----------
	print("   герой: позиция %s поворот %s, взгляд щита %s" % [hero.global_position, hero.rotation_degrees, -shield.global_basis.z])
	for case in [[59.0, true], [-59.0, true], [61.0, false], [-61.0, false]]:
		var a: float = deg_to_rad(case[0])
		var src := hero.global_position + Vector3(-sin(a), 1.2, -cos(a)) * 3.0
		src.y = hero.global_position.y + 1.2
		d0 = shield.Durability
		h0 = hero.Health.Current
		blocked.clear(); taken.clear()
		var r: bool = hurtbox.TakeHit(2.0, src)
		var ok: bool
		if case[1]:
			ok = not r and blocked.size() == 1 and taken.size() == 0 and is_equal_approx(shield.Durability, d0 - 2.0) and hero.Health.Current == h0
		else:
			ok = r and blocked.size() == 0 and taken.size() == 1 and shield.Durability == d0 and is_equal_approx(hero.Health.Current, h0 - 2.0)
		check("3: источник на %s° от взгляда — %s" % [case[0], "блок" if case[1] else "проходит"], ok, "TakeHit=%s blocked %d taken %d прочность %s->%s здоровье %s->%s" % [r, blocked.size(), taken.size(), d0, shield.Durability, h0, hero.Health.Current])
	# Поворот героя: взгляд −X, источник на −X блокируется, на −Z (теперь сбоку на 90°) проходит.
	hero.rotation = Vector3(0, deg_to_rad(90.0), 0)
	await frames(1)
	blocked.clear(); taken.clear()
	hurtbox.TakeHit(1.0, hero.global_position + Vector3(-3, 1.2, 0))
	hurtbox.TakeHit(1.0, hero.global_position + Vector3(0, 1.2, -3))
	check("3: повёрнутый герой (взгляд −X): удар с −X — блок, с −Z — проходит", blocked.size() == 1 and taken.size() == 1, "blocked %d taken %d" % [blocked.size(), taken.size()])
	hero.rotation = Vector3.ZERO
	await frames(1)

	# ---------- 4: скелет спереди ----------
	var skel: Node3D = scene.get_node("SkeletonMinion")
	d0 = shield.Durability
	h0 = hero.Health.Current
	blocked.clear(); taken.clear()
	scene.PlaceSkeletonInFront()
	await wait_events([blocked, taken], 300)
	skel.set_deferred("process_mode", Node.PROCESS_MODE_DISABLED)
	await frames(2)
	check("4: удар скелета спереди заблокирован: прочность −10, здоровье не тронуто", blocked.size() == 1 and taken.size() == 0 and is_equal_approx(shield.Durability, d0 - 10.0) and hero.Health.Current == h0, "blocked %s taken %s прочность %s->%s здоровье %s->%s" % [blocked, taken, d0, shield.Durability, h0, hero.Health.Current])
	if blocked.size() > 0:
		check("4: источник удара скелета — корень скелета", blocked[0][1].is_equal_approx(skel.global_position), "%s / %s" % [blocked[0][1], skel.global_position])
	skel.global_position = Vector3(10, 0, 10)
	await frames(2)

	# ---------- 5: скорость, атака, анимация ----------
	Input.action_press("move_left")
	await frames(10)
	var v_raised: float = Vector2(hero.velocity.x, hero.velocity.z).length()
	var speed: float = hero.Stats.GetStat(15)
	check("5: с поднятым щитом скорость бега ×0,5", is_equal_approx(v_raised, speed * 0.5), "%s при беге %s" % [v_raised, speed])
	check("5: с поднятым щитом стойка смешана (Block/blend_amount близко к 1)", anim.get("parameters/Block/blend_amount") > 0.9, anim.get("parameters/Block/blend_amount"))
	check("5: TryAttack() с поднятым щитом — false", not hero.TryAttack())
	swings = 0
	mouse(MOUSE_BUTTON_LEFT, true, EMPTY)
	await frames(30)
	check("5: удержание ЛКМ с поднятым щитом не даёт замаха", swings == 0, swings)
	mouse(MOUSE_BUTTON_LEFT, false, EMPTY)
	await frames(2)
	mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
	await frames(3)
	check("5: отпускание ПКМ опускает щит", not shield.IsRaised)
	await frames(10)
	var v_low: float = Vector2(hero.velocity.x, hero.velocity.z).length()
	check("5: с опущенным щитом скорость полная", is_equal_approx(v_low, speed), v_low)
	Input.action_release("move_left")
	await frames(30)
	check("5: стойка снята (blend_amount близко к 0)", anim.get("parameters/Block/blend_amount") < 0.1, anim.get("parameters/Block/blend_amount"))
	ended = 0
	var started: bool = hero.TryAttack()
	await frames(3)
	var busy_before: bool = sword.IsBusy
	mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
	await frames(2)
	check("5: поднятие щита посреди замаха прерывает замах", started and busy_before and not sword.IsBusy and ended == 1 and shield.IsRaised, "started %s busy до %s после %s ended %d raised %s" % [started, busy_before, sword.IsBusy, ended, shield.IsRaised])

	# ---------- 6: восстановление ----------
	hurtbox.TakeHit(5.0, hero.global_position + Vector3(0, 1.2, -3))
	await frames(5)
	d0 = shield.Durability
	mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
	await physics_frame
	var lowered_at := Time.get_ticks_msec()
	var samples := {}
	for i in 200:
		await physics_frame
		samples[i + 1] = shield.Durability
	print("   восстановление: прочность %s, через 1,9 с %s, 2,1 с %s, 2,5 с %s, 3,0 с %s" % [d0, samples[114], samples[126], samples[150], samples[180]])
	check("6: после блока и опускания восстановление не раньше 2 с", samples[118] == d0 and samples[60] == d0, "1,0 с %s, 1,97 с %s" % [samples[60], samples[118]])
	check("6: после 2 с восстановление идёт", samples[126] > d0, samples[126])
	var rate: float = (samples[180] - samples[150]) / 0.5
	check("6: скорость восстановления 10/с", abs(rate - 10.0) < 0.05, rate)

	# ---------- 7: пробитие ----------
	mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
	await frames(2)
	d0 = shield.Durability
	h0 = hero.Health.Current
	broken_events.clear()
	blocked.clear(); taken.clear()
	var r7: bool = hurtbox.TakeHit(d0 + 7.0, hero.global_position + Vector3(0, 1.2, -3))
	await frames(1)
	check("7: удар больше остатка: прочность 0, сверх остатка (7) прошло в здоровье", shield.Durability == 0.0 and r7 and is_equal_approx(hero.Health.Current, h0 - 7.0) and blocked.size() == 1 and is_equal_approx(blocked[0][0], d0) and taken.size() == 1 and is_equal_approx(taken[0][0], 7.0), "прочность %s здоровье %s->%s blocked %s taken %s" % [shield.Durability, h0, hero.Health.Current, blocked, taken])
	check("7: щит пробит и опущен, BrokenChanged(true)", shield.IsBroken and not shield.IsRaised and broken_events == [true], broken_events)
	await frames(1)
	check("10: полоска: значение 0, надпись «пробит» видна, подпись прочности скрыта", bar.value == 0.0 and bar.ShowsBroken and not bar.get_node("ValueLabel").visible, "value %s broken %s" % [bar.value, bar.ShowsBroken])
	await shot("shield_broken")
	await frames(160)
	check("7: через 2,7 с ПКМ зажата, щит всё ещё пробит и не поднят", shield.IsBroken and not shield.IsRaised, "broken %s raised %s left %s" % [shield.IsBroken, shield.IsRaised, shield.BrokenTimeLeft])
	await frames(30)
	check("7: после 3 с пробитие кончилось, щит полный и (ПКМ зажата) поднят снова", not shield.IsBroken and shield.IsRaised and shield.Durability == shield.MaxDurability and broken_events == [true, false], "broken %s raised %s прочность %s events %s" % [shield.IsBroken, shield.IsRaised, shield.Durability, broken_events])
	check("10: полоска после пробития: полная, надпись «пробит» скрыта", bar.value == shield.Durability and bar.max_value == shield.MaxDurability and not bar.ShowsBroken, "value %s/%s" % [bar.value, bar.max_value])

	# ---------- 10: полоска = прочность ----------
	hurtbox.TakeHit(12.0, hero.global_position + Vector3(0, 1.2, -3))
	await frames(1)
	check("10: значение ProgressBar = прочность, максимум = максимум", bar.value == shield.Durability and bar.max_value == shield.MaxDurability and is_equal_approx(bar.ratio, shield.Durability / shield.MaxDurability), "%s/%s ratio %s" % [bar.value, bar.max_value, bar.ratio])
	await frames(20)
	await shot("shield_raised")

	# ---------- 8: оружие не ближнего боя ----------
	# Тестовое дальнобойное (WeaponDef с Type = Ranged) и настоящие лук и посох из data/weapons/.
	var def := WeaponDef.new()
	def.Id = "test_ranged"
	def.Type = 2
	def.Damage = 5.0
	def.Range = 10.0
	var tw: Node3D = load("res://features/weapons/ProjectileTestWeapon.cs").new()
	tw.name = "TestRanged"
	tw.set("_projectileScene", load("res://features/weapons/projectiles/projectile.tscn"))
	tw.set("_def", def)
	var others := [["тестовое дальнобойное", tw]]
	for spec in [["лук bow.tres", "res://features/weapons/ranged/ranged_weapon.tscn", "res://data/weapons/bow.tres"], ["посох staff.tres", "res://features/weapons/magic/magic_weapon.tscn", "res://data/weapons/staff.tres"], ["посох meteor_staff.tres", "res://features/weapons/magic/magic_weapon.tscn", "res://data/weapons/meteor_staff.tres"]]:
		var rw: Node3D = load(spec[1]).instantiate()
		rw.Setup(load(spec[2]))
		others.append([spec[0], rw])
	for o in others:
		var label: String = o[0]
		var w: Node3D = o[1]
		hero.add_child(w)
		await frames(1)
		mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
		await frames(2)
		check("8 %s: перед сменой щит поднят" % label, shield.IsRaised)
		hero.call("BindWeapon", w)
		await frames(2)
		check("8 %s: смена: щит опущен и недоступен, полоска и меш скрыты" % label, not shield.IsRaised and not shield.Available and not bar.visible and not mesh.visible, "type %s raised %s avail %s bar %s mesh %s" % [w.Def.Type, shield.IsRaised, shield.Available, bar.visible, mesh.visible])
		mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
		await frames(2)
		mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
		await frames(5)
		check("8 %s: ПКМ ничего не делает" % label, not shield.IsRaised)
		d0 = shield.Durability
		h0 = hero.Health.Current
		blocked.clear(); taken.clear()
		front.Fire()
		await wait_events([blocked, taken], 180)
		check("8 %s: снаряд спереди идёт в здоровье" % label, taken.size() == 1 and blocked.size() == 0 and shield.Durability == d0, "blocked %d taken %d" % [blocked.size(), taken.size()])
		hero.call("BindWeapon", sword)
		await frames(2)
		check("8 %s: возврат меча: щит доступен, полоска и меш видны, ПКМ зажата — поднят" % label, shield.Available and bar.visible and mesh.visible and shield.IsRaised, "avail %s bar %s mesh %s raised %s" % [shield.Available, bar.visible, mesh.visible, shield.IsRaised])
		mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
		await frames(2)
		w.queue_free()
		hero.Health.Restore()
		await frames(2)

	# ---------- 9: щелчок по панели ----------
	var panel: Node = scene.get_node("DebugPanel")
	await key(KEY_F3)
	check("9: отладочная панель открыта", panel.IsOpen)
	var btn: Button = panel.find_child("Strength", true, false).get_node("Plus")
	var bpos: Vector2 = btn.get_global_rect().get_center()
	check("9: кнопка панели внутри окна", root.get_visible_rect().encloses(btn.get_global_rect()), btn.get_global_rect())
	mouse(MOUSE_BUTTON_RIGHT, true, bpos)
	await frames(5)
	check("9: ПКМ по кнопке панели щит не поднимает", not shield.IsRaised and Input.is_action_pressed("block"), "raised %s block pressed %s" % [shield.IsRaised, Input.is_action_pressed("block")])
	mouse(MOUSE_BUTTON_RIGHT, false, bpos)
	await frames(2)
	var ppos: Vector2 = panel.get_node("%Panel").get_global_rect().position + Vector2(6, 6)
	mouse(MOUSE_BUTTON_RIGHT, true, ppos)
	await frames(5)
	check("9: ПКМ по фону панели щит не поднимает", not shield.IsRaised)
	mouse(MOUSE_BUTTON_RIGHT, false, ppos)
	await frames(2)
	var hint: Control = scene.get_node("Hint")
	var hpos: Vector2 = hint.get_global_rect().get_center()
	mouse(MOUSE_BUTTON_RIGHT, true, hpos)
	await frames(3)
	check("9: ПКМ по надписи-подсказке (mouse_filter Ignore) и по пустому месту поднимает", shield.IsRaised)
	mouse(MOUSE_BUTTON_RIGHT, false, hpos)
	await frames(3)
	check("9: отпускание ПКМ опускает", not shield.IsRaised)
	await key(KEY_F3)

	# ---------- 12: Сила меняет максимум ----------
	var max10: float = shield.MaxDurability
	var cur10: float = shield.Durability
	hero.Stats.SetPrimaryBase(1, 20.0)
	await frames(1)
	check("12: Сила 10 → 20: максимум прочности +20 (2 за Силу), текущая не прыгнула", is_equal_approx(shield.MaxDurability, max10 + 20.0) and shield.MaxDurability == hero.Stats.GetStat(21) and shield.Durability <= cur10 + 1.0 and bar.max_value == shield.MaxDurability, "max %s -> %s, ShieldDurability %s, текущая %s -> %s" % [max10, shield.MaxDurability, hero.Stats.GetStat(21), cur10, shield.Durability])
	hero.Stats.SetPrimaryBase(1, 10.0)
	await frames(1)
	check("12: Сила 20 → 10: максимум назад, текущая обрезана", is_equal_approx(shield.MaxDurability, max10) and shield.Durability <= shield.MaxDurability, "%s/%s" % [shield.Durability, shield.MaxDurability])

	# ---------- 11: смерть с поднятым щитом ----------
	mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
	await frames(2)
	hurtbox.TakeHit(shield.Durability + 1.0, hero.global_position + Vector3(0, 1.2, -3))
	await frames(1)
	check("11: перед смертью щит пробит (пробивающий удар)", shield.IsBroken)
	died = 0
	hero.Health.TakeDamage(1.0e9)
	await frames(3)
	check("11: смерть с зажатой ПКМ: Died один раз, щит опущен", died == 1 and hero.IsDead and not shield.IsRaised, "died %d raised %s" % [died, shield.IsRaised])
	await frames(200)
	check("11: мёртвый герой с зажатой ПКМ щит не поднимает (и после конца пробития)", not shield.IsRaised and not shield.IsBroken, "raised %s broken %s" % [shield.IsRaised, shield.IsBroken])
	hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1.2, -3))
	mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
	await frames(2)
	# Снова пробиваем щит на мёртвом: Restore обязан сбросить и это.
	shield.call("Raise")
	hero.Health.Restore()
	await frames(2)
	check("11: Restore — жив, щит полный, не пробит, опущен", not hero.IsDead and shield.Durability == shield.MaxDurability and not shield.IsBroken and not shield.IsRaised and died == 1, "dead %s %s/%s broken %s raised %s died %d" % [hero.IsDead, shield.Durability, shield.MaxDurability, shield.IsBroken, shield.IsRaised, died])

	# ---------- 13: снаряд и ближний бой при полном и частичном блоке ----------
	hero.rotation = Vector3.ZERO
	await frames(1)
	mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
	await frames(2)
	check("13: щит поднят, полный", shield.IsRaised and shield.Durability == shield.MaxDurability, "%s/%s" % [shield.Durability, shield.MaxDurability])
	# Полный блок снаряда.
	var p13: Node3D = front.Fire()
	var hb13: Node = p13.get_node("HitboxComponent")
	var ev13 := {"absorbed": [], "landed": [], "hit": [], "expired": 0, "max_z": -1000.0, "last": Vector3.ZERO}
	p13.Absorbed.connect(func(t, a): ev13.absorbed.append(a))
	p13.Hit.connect(func(t, d, c): ev13.hit.append(d))
	p13.Expired.connect(func(): ev13.expired += 1)
	hb13.HitLanded.connect(func(t, d, c): ev13.landed.append(d))
	d0 = shield.Durability
	h0 = hero.Health.Current
	for i in 150:
		await physics_frame
		if is_instance_valid(p13):
			ev13.last = p13.global_position
			ev13.max_z = max(ev13.max_z, p13.global_position.z)
	check("13: полный блок снаряда: Absorbed(10), ни Hit, ни Expired, ни HitLanded зоны; прочность −10, здоровье не тронуто", ev13.absorbed == [10.0] and ev13.hit.is_empty() and ev13.expired == 0 and ev13.landed.is_empty() and is_equal_approx(shield.Durability, d0 - 10.0) and hero.Health.Current == h0, "%s прочность %s->%s здоровье %s->%s" % [ev13, d0, shield.Durability, h0, hero.Health.Current])
	check("13: заблокированный снаряд погас у щита: удалён и не пролетел дальше героя", not is_instance_valid(p13) and ev13.max_z < hero.global_position.z, "последняя позиция %s, наибольшая z %.2f, герой z %.2f" % [ev13.last, ev13.max_z, hero.global_position.z])
	# Частичный блок снаряда: остаток прочности 4, снаряд 10.
	hurtbox.TakeHit(shield.Durability - 4.0, hero.global_position + Vector3(0, 1.2, -3))
	await frames(1)
	var p14: Node3D = front.Fire()
	var hb14: Node = p14.get_node("HitboxComponent")
	var ev14 := {"absorbed": [], "landed": [], "hit": [], "expired": 0}
	p14.Absorbed.connect(func(t, a): ev14.absorbed.append(a))
	p14.Hit.connect(func(t, d, c): ev14.hit.append(d))
	p14.Expired.connect(func(): ev14.expired += 1)
	hb14.HitLanded.connect(func(t, d, c): ev14.landed.append(d))
	d0 = shield.Durability
	h0 = hero.Health.Current
	for i in 150:
		await physics_frame
	var lost: float = h0 - hero.Health.Current
	check("13: частичный блок снаряда (остаток 4): HitLanded зоны и Hit с остатком 6 = потеря здоровья, Absorbed нет, снаряд удалён", d0 == 4.0 and ev14.landed.size() == 1 and is_equal_approx(ev14.landed[0], 6.0) and is_equal_approx(lost, 6.0) and ev14.hit.size() == 1 and is_equal_approx(ev14.hit[0], 6.0) and ev14.absorbed.is_empty() and ev14.expired == 0 and not is_instance_valid(p14) and shield.IsBroken, "%s прочность до %s, потеря здоровья %s, broken %s" % [ev14, d0, lost, shield.IsBroken])
	# Сзади — как раньше.
	var p15: Node3D = back.Fire()
	var ev15 := {"landed": [], "absorbed": []}
	p15.get_node("HitboxComponent").HitLanded.connect(func(t, d, c): ev15.landed.append(d))
	p15.Absorbed.connect(func(t, a): ev15.absorbed.append(a))
	h0 = hero.Health.Current
	for i in 150:
		await physics_frame
	check("13: снаряд сзади как раньше: HitLanded 10, здоровье −10, снаряд удалён", ev15.landed == [10.0] and ev15.absorbed.is_empty() and is_equal_approx(hero.Health.Current, h0 - 10.0) and not is_instance_valid(p15), "%s здоровье %s->%s" % [ev15, h0, hero.Health.Current])
	# Ждём конца пробития: ПКМ зажата, щит поднимется сам.
	await frames(200)
	check("13: щит восстановлен и поднят", shield.IsRaised and shield.Durability == shield.MaxDurability)
	# Скелет: полный блок.
	var skel2: Node3D = scene.get_node("SkeletonMinion")
	var shb: Node = skel2.get_node("HitboxComponent")
	var sk := {"landed": [], "absorbed": []}
	shb.HitLanded.connect(func(t, d, c): sk.landed.append(d))
	shb.HitAbsorbed.connect(func(t, a): sk.absorbed.append(a))
	h0 = hero.Health.Current
	d0 = shield.Durability
	scene.PlaceSkeletonInFront()
	await wait_events([sk.landed, sk.absorbed], 300)
	skel2.set_deferred("process_mode", Node.PROCESS_MODE_DISABLED)
	await frames(2)
	check("13: скелет, полный блок: HitAbsorbed(10), HitLanded нет, здоровье не тронуто", sk.absorbed == [10.0] and sk.landed.is_empty() and hero.Health.Current == h0 and is_equal_approx(shield.Durability, d0 - 10.0), "%s здоровье %s->%s" % [sk, h0, hero.Health.Current])
	# Скелет: частичный блок, остаток 4.
	hurtbox.TakeHit(shield.Durability - 4.0, hero.global_position + Vector3(0, 1.2, -3))
	sk.landed.clear(); sk.absorbed.clear()
	h0 = hero.Health.Current
	scene.PlaceSkeletonInFront()
	await wait_events([sk.landed, sk.absorbed], 300)
	skel2.set_deferred("process_mode", Node.PROCESS_MODE_DISABLED)
	await frames(2)
	lost = h0 - hero.Health.Current
	check("13: скелет, частичный блок (остаток 4): HitLanded с остатком 6 = потеря здоровья, HitAbsorbed нет", sk.landed.size() == 1 and is_equal_approx(sk.landed[0], 6.0) and is_equal_approx(lost, 6.0) and sk.absorbed.is_empty(), "%s потеря %s" % [sk, lost])
	mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
	await frames(2)

	# ---------- 14: максимум прочности падает до 0 при поднятом щите ----------
	skel2.global_position = Vector3(10, 0, 10)
	hero.rotation = Vector3.ZERO
	await frames(200)
	mouse(MOUSE_BUTTON_RIGHT, true, EMPTY)
	await frames(30)
	check("14: щит поднят перед падением максимума", shield.IsRaised and shield.Durability > 0.0, "%s/%s" % [shield.Durability, shield.MaxDurability])
	raised_events.clear()
	broken_events.clear()
	hero.Stats.SetPrimaryBase(1, -15.0)
	await frames(2)
	check("14: Сила −15 → максимум 0: щит опущен, не пробит, RaisedChanged(false), BrokenChanged нет", shield.MaxDurability == 0.0 and not shield.IsRaised and not shield.IsBroken and raised_events == [false] and broken_events.is_empty(), "max %s raised %s broken %s события %s / %s" % [shield.MaxDurability, shield.IsRaised, shield.IsBroken, raised_events, broken_events])
	Input.action_press("move_left")
	await frames(30)
	var v14: float = Vector2(hero.velocity.x, hero.velocity.z).length()
	Input.action_release("move_left")
	check("14: ПКМ зажата, но щит без прочности не поднимается; бег полный, стойка снята", not shield.IsRaised and is_equal_approx(v14, hero.Stats.GetStat(15)) and anim.get("parameters/Block/blend_amount") < 0.1, "raised %s v %s blend %s" % [shield.IsRaised, v14, anim.get("parameters/Block/blend_amount")])
	await frames(30)
	var att14: bool = hero.TryAttack()
	check("14: атака снова доступна", att14)
	await frames(60)
	hero.Stats.SetPrimaryBase(1, 10.0)
	await frames(200)
	check("14: Сила обратно 10: после задержки прочность растёт, щит с зажатой ПКМ поднимается сам", shield.MaxDurability == 50.0 and shield.Durability > 0.0 and shield.IsRaised, "%s/%s raised %s" % [shield.Durability, shield.MaxDurability, shield.IsRaised])
	mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
	await frames(2)

	# ---------- 15: наводящийся снаряд посоха (HomingProjectile) ----------
	hero.rotation = Vector3.ZERO
	await frames(1)
	await refill(hero, shield, 1200)
	var hp: Vector3 = hero.global_position
	print("   герой %s, щит %s/%s, поднят %s" % [hp, shield.Durability, shield.MaxDurability, shield.IsRaised])
	for side in ["спереди", "сзади"]:
		var dz: float = -7.0 if side == "спереди" else 7.0
		var staff: Node3D = make_staff(scene, "res://data/weapons/staff.tres", hp + Vector3(0, 0, dz))
		var ev := {"absorbed": [], "landed": [], "hit": [], "expired": 0, "max_pass": -1000.0, "target": null}
		var spawned := []
		var on_child := func(n): spawned.append(n)
		scene.child_entered_tree.connect(on_child)
		blocked.clear(); taken.clear()
		d0 = shield.Durability
		h0 = hero.Health.Current
		var ok: bool = staff.TryAttackAt(hp + Vector3(0, 1.2, 0), hp)
		var proj: Node3D = null
		for i in 40:
			await physics_frame
			for n in spawned:
				if n.get_class() != "" and n.has_signal("Absorbed"):
					proj = n
			if proj != null:
				break
		scene.child_entered_tree.disconnect(on_child)
		if proj == null:
			check("15: %s: посох выпустил наводящийся снаряд" % side, false, "TryAttack %s, новых узлов %s" % [ok, spawned])
			staff.queue_free()
			continue
		proj.Absorbed.connect(func(t, a): ev.absorbed.append(a))
		proj.Hit.connect(func(t, d, c): ev.hit.append(d))
		proj.Expired.connect(func(): ev.expired += 1)
		proj.get_node("HitboxComponent").HitLanded.connect(func(t, d, c): ev.landed.append(d))
		for i in 150:
			await physics_frame
			if is_instance_valid(proj):
				if proj.Target != null:
					ev.target = proj.Target
				# Насколько снаряд прошёл за героя по ходу полёта (для «спереди» — в +Z).
				var past: float = (proj.global_position.z - hp.z) * (1.0 if side == "спереди" else -1.0)
				ev.max_pass = max(ev.max_pass, past)
		var lost15: float = h0 - hero.Health.Current
		var detail := "TryAttack %s, %s, цель %s, прочность %s->%s, здоровье %s->%s, blocked %s taken %s" % [ok, {"absorbed": ev.absorbed, "landed": ev.landed, "hit": ev.hit, "expired": ev.expired, "max_pass": ev.max_pass}, ev.target, d0, shield.Durability, h0, hero.Health.Current, blocked, taken]
		print("   15 %s: %s" % [side, detail])
		if side == "спереди":
			check("15: наводящийся снаряд спереди: навёлся на зону героя, Absorbed и HitBlocked, ни Hit, ни HitLanded, здоровье не тронуто, прочность −урон", ev.target == hurtbox and ev.absorbed.size() == 1 and blocked.size() == 1 and is_equal_approx(blocked[0][0], ev.absorbed[0]) and ev.hit.is_empty() and ev.landed.is_empty() and taken.is_empty() and hero.Health.Current == h0 and is_equal_approx(shield.Durability, d0 - ev.absorbed[0]), detail)
			check("15: снаряд погас у щита: удалён, Expired нет, за героя не пролетел", not is_instance_valid(proj) and ev.expired == 0 and ev.max_pass < 0.0, "max_pass %.2f" % ev.max_pass)
		else:
			check("15: наводящийся снаряд сзади при поднятом щите: HitLanded и HitTaken, здоровье −урон, прочность не тронута, Absorbed нет, снаряд удалён", ev.landed.size() == 1 and taken.size() == 1 and is_equal_approx(lost15, ev.landed[0]) and lost15 > 0.0 and blocked.is_empty() and ev.absorbed.is_empty() and shield.Durability == d0 and not is_instance_valid(proj), detail)
		staff.queue_free()
		await frames(2)
		await refill(hero, shield, 1200)

	# ---------- 16: удар по площади посоха (AreaStrike) ----------
	hero.rotation = Vector3.ZERO
	await frames(1)
	hp = hero.global_position
	var cases := [["спереди", Vector3(0, 0, -2)], ["сзади", Vector3(0, 0, 2)], ["центр в герое", Vector3.ZERO]]
	for c in cases:
		await refill(hero, shield, 1200)
		check("16: перед ударом щит поднят и полный, здоровье полное", shield.IsRaised and shield.Durability == shield.MaxDurability and hero.Health.Current == hero.Health.MaxHealth, "%s/%s raised %s здоровье %s" % [shield.Durability, shield.MaxDurability, shield.IsRaised, hero.Health.Current])
		var name16: String = c[0]
		var center: Vector3 = hp + c[1]
		center.y = 0.0
		# Посох сбоку от героя, чтобы точка удара была в пределах дальности и не совпадала с посохом.
		var staff: Node3D = make_staff(scene, "res://data/weapons/meteor_staff.tres", hp + Vector3(5, 0, 0))
		var strikes := []
		var on_child := func(n): if n.has_signal("Struck"): strikes.append(n)
		scene.child_entered_tree.connect(on_child)
		var strike_hits := []
		blocked.clear(); taken.clear()
		d0 = shield.Durability
		h0 = hero.Health.Current
		var clamped: Vector3 = staff.ClampStrikePoint(center)
		var ok: bool = staff.TryAttackAt(center + Vector3(0, 1.2, 0), center)
		for i in 30:
			await physics_frame
			if not strikes.is_empty():
				break
		scene.child_entered_tree.disconnect(on_child)
		if strikes.is_empty():
			check("16: %s: посох поставил удар" % name16, false, "TryAttack %s" % ok)
			staff.queue_free()
			continue
		var st: Node3D = strikes[0]
		st.Hit.connect(func(t, d, cr): strike_hits.append(d))
		var strike_pos: Vector3 = st.global_position
		for i in 90:
			await physics_frame
		var lost16: float = h0 - hero.Health.Current
		var detail16 := "центр %s (ClampStrikePoint %s), герой %s, удар %s, прочность %s->%s, здоровье %s->%s, blocked %s taken %s, Hit удара %s" % [center, clamped, hp, strike_pos, d0, shield.Durability, h0, hero.Health.Current, blocked, taken, strike_hits]
		print("   16 %s: %s" % [name16, detail16])
		# Удар по площади неблокируемый (HitboxComponent.Unblockable): щит его не перехватывает ни в одном положении.
		var off: Vector3 = strike_pos - shield.global_position
		check("16: удар по площади, %s, при поднятом щите: здоровье −30, прочность не тронута, HitBlocked нет" % name16, taken.size() == 1 and blocked.is_empty() and is_equal_approx(lost16, 30.0) and shield.Durability == d0 and strike_hits.size() == 1 and is_equal_approx(strike_hits[0], lost16), "смещение от щита по XZ %s; %s" % [str(Vector2(off.x, off.z).length()), detail16])
		if taken.size() > 0 and name16 != "центр в герое":
			check("16: %s: источник — центр удара" % name16, is_equal_approx(taken[0][1].x, strike_pos.x) and is_equal_approx(taken[0][1].z, strike_pos.z), "источник %s, удар %s" % [taken[0][1], strike_pos])
		staff.queue_free()
		await frames(2)
	# Ровно нулевое направление (источник в точке щита) — удар из-под ног: щит не блокирует, урон в здоровье.
	await refill(hero, shield, 1200)
	blocked.clear(); taken.clear()
	d0 = shield.Durability
	h0 = hero.Health.Current
	hurtbox.TakeHit(10.0, shield.global_position)
	await frames(1)
	check("16: источник ровно в точке щита (нулевое направление) — из-под ног: здоровье −10, прочность не тронута, HitBlocked нет", taken.size() == 1 and blocked.is_empty() and is_equal_approx(h0 - hero.Health.Current, 10.0) and shield.Durability == d0, "blocked %s taken %s здоровье %s->%s прочность %s->%s" % [blocked, taken, h0, hero.Health.Current, d0, shield.Durability])
	mouse(MOUSE_BUTTON_RIGHT, false, EMPTY)
	await frames(2)

	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
