extends SceneTree
# Шаг 13, этап 3: барьер мага на ПКМ (DESIGN.md, 6.6) в тестовой сцене features/dev_tools/moves_test.tscn.
#   1. Поднятие: −15 маны, предел = BarrierCapacity = 30 + 2 × Интеллект (при разном интеллекте), сфера видна,
#      HUD показывает остаток и время. Атака под барьером идёт.
#   2. Поглощение спереди, сзади и ударом по площади (неблокируемый для щита) — здоровье не тронуто.
#   3. Перебор: остаток проходит в здоровье, барьер гаснет (разбит), сфера скрыта.
#   4. Истечение через 2 с (120 кадров), перезарядка 6 с от поднятия (360 кадров): раньше — ничего, и мана цела.
#   5. Без маны не поднимается и ману не тратит.
#   5а. Пока герой неуязвим, барьер удар не принимает: предел не тратится, событий барьера нет.
#   6. Дополнительная жизнь: смертельный перебор сквозь барьер сжигает жизнь, как без барьера. Пауза: таймеры стоят.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/player/barrier.gd"
const INTELLIGENCE := 3
const BARRIER_CAPACITY := 24
const MANA_REGEN := 13
const EXTRA_LIVES := 22

var checks := 0
var failures := 0
var scene: Node
var hero: Node3D
var barrier: Node3D
var hurtbox: Node
var hud: Node
var raised := []
var absorbed := []   # [поглощено, осталось]
var ended := []      # разбит ли
var raised_frames := []  # кадры физики подъёмов (по сигналу Raised)
var ended_frames := []   # кадры физики конца (по сигналу Ended)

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

func action(name: String, pressed: bool) -> void:
	var e := InputEventAction.new()
	e.action = name
	e.pressed = pressed
	Input.parse_input_event(e)

func tap_block() -> void:
	action("block", true)
	await physics_frame
	action("block", false)
	await physics_frame

func wait_ready(max_frames: int) -> void:
	for i in max_frames:
		if barrier.CooldownLeft <= 0.0 and not barrier.IsActive:
			return
		await physics_frame

func reset_events() -> void:
	raised.clear(); absorbed.clear(); ended.clear(); raised_frames.clear(); ended_frames.clear()

func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file("res://features/dev_tools/moves_test.tscn")
	await pframes(5)
	scene = current_scene
	hero = scene.get_node("Hero")
	barrier = hero.Barrier
	hurtbox = hero.get_node("HurtboxComponent")
	hud = scene.get_node("HudRoot")
	var sphere: Node3D = barrier.get_node("Sphere")
	var bar: Node = hud.get_node("%BarrierBar")
	var probe = load("res://features/dev_tools/probes/MoveProbe.cs").new()
	scene.add_child(probe)
	var ab_probe = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(ab_probe)
	barrier.Raised.connect(func(c): raised.append(c); raised_frames.append(Engine.get_physics_frames()))
	barrier.Absorbed.connect(func(a, l, s): absorbed.append([a, l]))
	barrier.Ended.connect(func(b): ended.append(b); ended_frames.append(Engine.get_physics_frames()))
	scene.SelectMove(3)
	# Регенерация маны мешает считать трату: на время проверки она снята.
	ab_probe.AddFlat(hero.Stats, MANA_REGEN, -1000.0)
	await pframes(3)
	var def: Resource = load("res://data/moves/barrier.tres")
	var dur_frames := int(round(def.Duration * 60.0))
	var cd_frames := int(round(def.Cooldown * 60.0))

	print("== 1. Поднятие и предел")
	ok(hero.SecondaryMove == def and barrier.Available and not hero.Shield.Available and not hero.DodgeRoll.Available,
		"приём героя — барьер: барьер есть, щита и переката нет")
	ok(probe.GuardType(hurtbox) == "Barrier", "удары перехватывает барьер: %s" % probe.GuardType(hurtbox))
	ok(bar.visible and not hud.get_node("%ShieldBar").visible and not hud.get_node("%DodgeRollBar").visible,
		"HUD: видна полоска барьера, полосок щита и переката нет")
	ok(bar.ValueText == "Барьер готов (15 маны)", "HUD готового барьера: «%s»" % bar.ValueText)
	for intel in [0.0, 7.0, 20.0]:
		hero.Stats.SetPrimaryBase(INTELLIGENCE, intel)
		await physics_frame
		var expect: float = 30.0 + 2.0 * intel
		ok(is_equal_approx(barrier.CurrentCapacity, expect) and is_equal_approx(hero.Stats.GetStat(BARRIER_CAPACITY), expect),
			"интеллект %s: предел %s (ждали %s)" % [intel, barrier.CurrentCapacity, expect])
	hero.Stats.SetPrimaryBase(INTELLIGENCE, 20.0)
	await physics_frame
	hero.Mana.Refill()
	reset_events()
	var m0: float = hero.Mana.Current
	await tap_block()
	var raise_frame: int = raised_frames[-1] if not raised_frames.is_empty() else -1
	ok(barrier.IsActive and raised == [70.0] and is_equal_approx(barrier.Capacity, 70.0) and is_equal_approx(barrier.Left, 70.0),
		"ПКМ поднял барьер с пределом 70 (интеллект 20): %s" % [raised])
	ok(is_equal_approx(m0 - hero.Mana.Current, 15.0), "мана −15: %s → %s" % [m0, hero.Mana.Current])
	ok(sphere.visible, "сфера барьера видна")
	ok(bar.ValueText.begins_with("Барьер 70 / 70"), "HUD поднятого барьера: «%s»" % bar.ValueText)
	# Повторное нажатие под барьером ничего не тратит.
	var m1: float = hero.Mana.Current
	await tap_block()
	ok(raised.size() == 1 and hero.Mana.Current == m1, "повторный ПКМ под барьером: ничего, мана цела")
	ok(hero.TryAttack() == true, "под барьером атака идёт")
	await pframes(40)

	print("== 2. Поглощение с любой стороны")
	var h0: float = hero.Health.Current
	hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1, -3))
	await physics_frame
	hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1, 3))
	await physics_frame
	ok(hero.Health.Current == h0 and absorbed.size() == 2 and is_equal_approx(barrier.Left, 50.0),
		"удары спереди и сзади поглощены: здоровье %s → %s, остаток %s, %s" % [h0, hero.Health.Current, barrier.Left, absorbed])
	# Удар по площади: щит такой удар не держит (Unblockable), барьер — держит.
	var struck := []
	var on_child := func(n): if n.has_signal("Struck"): struck.append(n)
	scene.child_entered_tree.connect(on_child)
	var cast_ok: bool = scene.StrikeAtHero()
	for i in 120:
		if not struck.is_empty() and struck[0].HasStruck:
			break
		await physics_frame
	scene.child_entered_tree.disconnect(on_child)
	await physics_frame
	var area_dmg: float = 0.0
	if absorbed.size() == 3:
		area_dmg = absorbed[2][0]
	ok(cast_ok and not struck.is_empty() and absorbed.size() == 3 and area_dmg > 0.0 and hero.Health.Current == h0 and barrier.IsActive,
		"удар по площади под героем поглощён барьером: %s, здоровье %s, остаток %s" % [absorbed, hero.Health.Current, barrier.Left])

	print("== 3. Перебор")
	var left: float = barrier.Left
	reset_events()
	h0 = hero.Health.Current
	hurtbox.TakeHit(left + 7.0, hero.global_position + Vector3(2, 1, 0))
	await physics_frame
	ok(not barrier.IsActive and ended == [true] and absorbed.size() == 1 and is_equal_approx(absorbed[0][0], left) and absorbed[0][1] == 0.0,
		"перебор: поглощено %s (остаток), барьер разбит: ended %s absorbed %s" % [left, ended, absorbed])
	ok(is_equal_approx(h0 - hero.Health.Current, 7.0), "в здоровье прошёл перебор 7: %s → %s" % [h0, hero.Health.Current])
	ok(not sphere.visible, "сфера скрыта")
	h0 = hero.Health.Current
	hurtbox.TakeHit(5.0, hero.global_position + Vector3(2, 1, 0))
	await physics_frame
	ok(is_equal_approx(h0 - hero.Health.Current, 5.0) and absorbed.size() == 1, "после разбития удары идут в здоровье")
	ok(bar.ValueText.begins_with("Барьер:"), "HUD перезарядки: «%s»" % bar.ValueText)
	hero.Health.Restore()

	print("== 4. Перезарядка и истечение")
	reset_events()
	var second := -1
	var refused := 0
	m0 = hero.Mana.Current
	for i in cd_frames + 30:
		action("block", true)
		await physics_frame
		action("block", false)
		if not raised.is_empty():
			second = raised_frames[-1]
			break
		refused += 1
	# Кадр подъёма тоже тикает (барьер — дочерний узел героя, его кадр физики идёт после героя): через 360 кадров
	# перезарядка ровно кончилась, и нажатие в этом кадре поднимает барьер.
	var gap: int = second - raise_frame
	ok(second > 0 and gap == cd_frames, "второй подъём через %d кадров после первого (перезарядка %d кадров от поднятия)" % [gap, cd_frames])
	ok(refused > 200 and is_equal_approx(m0 - hero.Mana.Current, 15.0), "нажатия на перезарядке ману не тратили: −%s за %d нажатий" % [m0 - hero.Mana.Current, refused])
	var up_frame: int = second
	var end_frame := -1
	for i in dur_frames + 30:
		await physics_frame
		if not ended.is_empty():
			end_frame = ended_frames[-1]
			break
	# Барьер держится кадры с up_frame по end_frame включительно: 120 кадров = 2 с.
	ok(ended == [false] and end_frame - up_frame + 1 == dur_frames, "барьер истёк сам, продержавшись %d кадров (ждали %d), ended %s" % [end_frame - up_frame + 1, dur_frames, ended])
	ok(not sphere.visible and not barrier.IsActive, "после истечения сферы нет")

	print("== 5. Без маны")
	await wait_ready(cd_frames + 30)
	hero.Mana.TrySpend(hero.Mana.Current - 10.0)
	reset_events()
	m0 = hero.Mana.Current
	await tap_block()
	ok(not barrier.IsActive and raised.is_empty() and hero.Mana.Current == m0 and is_equal_approx(m0, 10.0),
		"маны 10 < 15: барьер не поднят, мана цела (%s → %s)" % [m0, hero.Mana.Current])
	hero.Mana.Refill()
	await tap_block()
	ok(barrier.IsActive, "с полной маной поднят")
	# Неуязвимость героя (воскрешение, защитная вспышка): барьер удар не принимает, предел не тратится.
	hero.Health.InvulnerableFor(0.3)
	reset_events()
	var inv_left: float = barrier.Left
	var inv_hp: float = hero.Health.Current
	hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1, -2))
	await physics_frame
	ok(barrier.IsActive and barrier.Left == inv_left and absorbed.is_empty() and ended.is_empty() and hero.Health.Current == inv_hp,
		"герой неуязвим: барьер не тратит предел (%s → %s), событий барьера нет, здоровье %s → %s" % [inv_left, barrier.Left, inv_hp, hero.Health.Current])
	await pframes(20)
	hurtbox.TakeHit(5.0, hero.global_position + Vector3(0, 1, -2))
	await physics_frame
	ok(not hero.Health.IsInvulnerable and is_equal_approx(inv_left - barrier.Left, 5.0) and absorbed.size() == 1,
		"неуязвимость кончилась — барьер снова поглощает: остаток %s → %s" % [inv_left, barrier.Left])

	print("== 6. Пауза и дополнительная жизнь")
	var t0: float = barrier.TimeLeft
	var c0: float = barrier.CooldownLeft
	paused = true
	await pframes(30)
	var t1: float = barrier.TimeLeft
	var c1: float = barrier.CooldownLeft
	paused = false
	ok(t0 > 0.0 and t1 == t0 and c1 == c0, "на паузе время барьера и перезарядка стоят: %.3f/%.3f → %.3f/%.3f" % [t0, c0, t1, c1])
	ab_probe.AddFlat(hero.Stats, EXTRA_LIVES, 1.0)
	await physics_frame
	var revived := []
	hero.Revived.connect(func(n): revived.append(n))
	reset_events()
	left = barrier.Left
	hurtbox.TakeHit(left + hero.Health.MaxHealth * 5.0, hero.global_position + Vector3(0, 1, -2))
	await pframes(2)
	ok(ended == [true] and revived.size() == 1 and not hero.IsDead and hero.Health.Current == hero.Health.MaxHealth and hero.ExtraLivesLeft == 0,
		"смертельный перебор сквозь барьер: барьер разбит, сгорела доп. жизнь (%s), герой жив с полным здоровьем" % [revived])
	# Смерть гасит барьер.
	await wait_ready(cd_frames + 30)
	hero.Mana.Refill()
	await tap_block()
	var was_active: bool = barrier.IsActive
	hurtbox.TakeHit(barrier.Left + hero.Health.MaxHealth * 5.0, hero.global_position + Vector3(0, 1, -2))
	await pframes(2)
	ok(was_active and hero.IsDead and not barrier.IsActive and not sphere.visible, "смерть: барьер погас")
	hero.Health.Restore()
	await pframes(2)

	print("== 7. Смена приёма")
	scene.SelectMove(1)
	await pframes(2)
	ok(probe.GuardType(hurtbox) == "Shield" and not barrier.Available and not bar.visible and hud.get_node("%ShieldBar").visible,
		"приём «блок щитом»: перехватчик — щит, полоска барьера скрыта")
	h0 = hero.Health.Current
	scene.SelectMove(3)
	await pframes(1)
	ok(probe.GuardType(hurtbox) == "Barrier" and not barrier.IsActive, "снова барьер: перехватчик — барьер, не поднят")
	hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1, -2))
	await physics_frame
	ok(is_equal_approx(h0 - hero.Health.Current, 10.0), "не поднятый барьер ничего не держит: %s → %s" % [h0, hero.Health.Current])
	ab_probe.RemoveMine(hero.Stats)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
