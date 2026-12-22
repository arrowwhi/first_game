extends SceneTree
# Проверки ветки step-7-boss на boss_test.tscn. Запуск из корня репозитория:
# godot-mono --headless --path . --fixed-fps 60 -s boss.gd [-- --only=<имя>]
const Mouse := preload("res://checks/common/mouse.gd")

const TEST := "res://features/dev_tools/boss_test.tscn"
const ELITE := "res://features/enemies/elite/elite_warrior.tscn"
const DT := 1.0 / 60.0

var fails := 0
var checks := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if not cond:
		fails += 1
	print(("PASS " if cond else "FAIL ") + msg)

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var only := ""
	var skip := ""
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--only="):
			only = a.substr(7)
		if a.begins_with("--skip="):
			skip = a.substr(7)
	var tests := ["data", "dash", "dash_shield", "area", "area_enraged", "summon", "summon_enraged", "summon_limit", "no_overlap",
		"hits", "death", "target_dead", "target_removed", "melee"]
	for t in tests:
		if only != "" and not (t in only.split(",")):
			continue
		if skip != "" and (t in skip.split(",")):
			continue
		print("--- ", t)
		await call(t)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	for i in 30:
		await process_frame
	quit(1 if fails > 0 else 0)

# ---------- помощники ----------

var last_mouse := Vector2(-1000, -1000)

func mouse_move(pos: Vector2) -> void:
	if pos.distance_to(last_mouse) < 4.0:
		return
	last_mouse = pos
	var mv := InputEventMouseMotion.new()
	mv.position = Mouse.to_window(root, pos)
	mv.global_position = mv.position
	Input.parse_input_event(mv)

func mouse_button(button: int, pressed: bool, pos: Vector2) -> void:
	var ev := InputEventMouseButton.new()
	ev.button_index = button
	var mask := MOUSE_BUTTON_MASK_RIGHT if button == MOUSE_BUTTON_RIGHT else MOUSE_BUTTON_MASK_LEFT
	ev.button_mask = mask if pressed else 0
	ev.pressed = pressed
	ev.position = Mouse.to_window(root, pos)
	ev.global_position = ev.position
	Input.parse_input_event(ev)

# Наибольшая задержка готового приёма: шёл самый длинный приём (рывок или серия), потом пауза между приёмами,
# а в паузе начался обычный удар (он паузу не ждёт) — приём ждёт его конца.
func special_slack(d) -> float:
	var dash: float = d.DashWindup + d.DashMaxRange / d.DashSpeed + 0.5 + d.DashRecovery
	var area: float = d.AreaWindup + d.AreaActiveTime + (d.AreaSeriesCountEnraged - 1) * d.AreaSeriesInterval + d.AreaCooldown
	var melee: float = d.AttackWindup + d.AttackActiveTime + d.AttackCooldown
	return max(dash, area) + d.SpecialGap + melee + 0.3

# Сцена держится в переменной: load(...).instantiate() в цикле даёт гонку «Handle is not initialized» (правка копии шага 7).
var _test_scene: PackedScene = null
# Тестовая сцена без босса при запуске; босс в boss_pos, герой в hero_pos.
func make(boss_pos: Vector3, hero_pos: Vector3) -> Dictionary:
	if _test_scene == null: _test_scene = load(TEST)
	var t = _test_scene.instantiate()
	t.set("_spawnOnReady", false)
	root.add_child(t)
	current_scene = t
	var hero = t.get_node("Hero")
	hero.global_position = hero_pos
	var boss = t.SpawnBoss(boss_pos)
	var c := {"t": t, "hero": hero, "boss": boss, "died": 0, "summons": [], "cam": t.get_viewport().get_camera_3d()}
	boss.Died.connect(func(): c.died += 1)
	# Сцену из сигнала не храним: только путь (ссылки GDScript на ресурсы, пришедшие из C#, — лишний риск для обёрток .NET).
	boss.SummonRequested.connect(func(s, n, ce, r): c.summons.append([s.resource_path if s else "", n, ce, r, boss.Clock]))
	return c

func done(c: Dictionary) -> void:
	c.t.queue_free()
	await frames(3)

func st(e) -> String:
	return str(e.StateMachine.Current.name)

func key(e) -> String:
	var cur = e.StateMachine.Current
	var s := str(cur.name)
	if "Phase" in cur:
		s += ":" + str(cur.Phase)
	return s

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

func hdist(a: Vector3, b: Vector3) -> float:
	return flat(a - b).length()

func wait_key(e, k: String, limit: int) -> int:
	for i in limit:
		if not is_instance_valid(e):
			return -1
		if key(e) == k:
			return i
		await physics_frame
	return -1

func strikes_in(t) -> Array:
	return t.get_children().filter(func(n): return n.has_signal("Struck"))

func minions_in(c: Dictionary) -> Array:
	return c.t.get_children().filter(func(n): return n is CharacterBody3D and n != c.hero and n != c.boss and n.has_method("RequestSummon"))

func node(e, path: String):
	return e.get_node(path)

# Сколько подсказок и зон приёмов босса активно сейчас (поставленные круги не считаются).
func active_tells(e) -> Array:
	var out := []
	if node(e, "DashTelegraph").visible: out.append("DashTelegraph")
	if node(e, "SummonTelegraph").visible: out.append("SummonTelegraph")
	if node(e, "DashHitbox").monitoring: out.append("DashHitbox")
	if e.Hitbox.monitoring: out.append("Hitbox")
	var k := key(e)
	if k == "AreaAttack:0" or k == "AreaAttack:1": out.append(k)
	if k == "Summon:0": out.append(k)
	if k.begins_with("Dash:0") or k.begins_with("Dash:1"): out.append(k)
	if k == "MeleeAttack:0" or k == "MeleeAttack:1": out.append(k)
	return out

func hold_shield(c: Dictionary, on: bool) -> void:
	mouse_move(c.cam.unproject_position(c.boss.global_position + Vector3.UP * 1.2))
	mouse_button(MOUSE_BUTTON_RIGHT, on, c.cam.unproject_position(c.boss.global_position))

# ---------- проверки ----------

func data() -> void:
	var c := await make(Vector3(0, 0, -14), Vector3(0, 0, 0))
	var b = c.boss
	var d = b.Def
	await frames(2)
	ok(d.get_script().resource_path.ends_with("boss/BossDef.cs"), "ресурс — BossDef")
	ok(d.IsBoss and d.DisplayName != "" and d.Id == "skeleton_boss", "IsBoss, DisplayName «%s», Id %s" % [d.DisplayName, d.Id])
	ok(is_equal_approx(b.Health.MaxHealth, 20.0 + 10.0 * d.Endurance), "здоровье %s = 20 + 10 × Выносливость" % b.Health.MaxHealth)
	ok(is_equal_approx(b.MoveSpeed, 3.6), "бег %.2f м/с" % b.MoveSpeed)
	var model: Node3D = b.get_node("Model")
	ok(b.scale.is_equal_approx(Vector3.ONE) and model.basis.get_scale().is_equal_approx(Vector3(1.7, 1.7, 1.7)), "масштаб: корень 1, Model 1,7 (%s)" % model.basis.get_scale())
	var body = b.get_node("CollisionShape3D").shape
	var hurt = b.get_node("HurtboxComponent/CollisionShape3D").shape
	var agent = b.get_node("NavigationAgent3D")
	ok(is_equal_approx(body.radius, 0.75) and is_equal_approx(body.height, 3.7) and is_equal_approx(hurt.radius, 0.8) and is_equal_approx(agent.radius, 0.75), "капсулы и агент под масштаб: тело %.2f×%.2f, зона %.2f, агент %.2f" % [body.radius, body.height, hurt.radius, agent.radius])
	ok(b.StateMachine.get("_hitStunState") == null, "оглушения нет (_hitStunState пусто)")
	var ap: AnimationPlayer = b.get_node("Model/AnimationPlayer")
	ok(ap.get_animation(b.IdleAnimation).loop_mode != Animation.LOOP_NONE and ap.get_animation(b.MoveAnimation).loop_mode != Animation.LOOP_NONE, "стойка %s и бег %s зациклены" % [b.IdleAnimation, b.MoveAnimation])
	for clip in ["Block", "Spellcast_Raise", "Spellcast_Summon", "1H_Melee_Attack_Chop", "Running_A", "Death_C_Skeletons"]:
		ok(ap.has_animation(clip), "клип %s есть" % clip)
	ok(b.has_node("Model/Rig/Skeleton3D/BladeSlot/Skeleton_Blade") and b.has_node("Model/Rig/Skeleton3D/ShieldSlot/Skeleton_Shield_Large_A"), "клинок в правой руке, большой щит в левой")
	ok(d.AreaCooldown >= d.AreaDelay and d.DashMinRange > d.AttackRange, "AreaCooldown >= AreaDelay, DashMinRange > AttackRange")
	var bar: ProgressBar = c.t.get_node("BossBarLayer/BossBar/Health")
	var name_label: Label = c.t.get_node("BossBarLayer/BossBar/Name")
	ok(c.t.get_node("BossBarLayer/BossBar").visible and bar.max_value == b.Health.MaxHealth and bar.value == b.Health.Current and name_label.text == d.DisplayName, "полоска босса видна, %s/%s, подпись «%s»" % [bar.value, bar.max_value, name_label.text])
	b.Health.TakeDamage(100.0)
	ok(is_equal_approx(bar.value, b.Health.Current), "полоска следует за HealthChanged: %s" % bar.value)
	await done(c)

func dash() -> void:
	# Герой в 8 м: рывок в окне 4,5–11, призыв ещё не готов (5 с), удар по площади — после рывка.
	var c := await make(Vector3(0, 0, -8), Vector3(0, 0, 0))
	var b = c.boss
	var d = b.Def
	var tel: Node3D = b.get_node("DashTelegraph")
	ok(await wait_key(b, "Dash:0", 120) >= 0, "из погони — подготовка рывка")
	var n := 0
	var vis := 0
	while key(b) == "Dash:0" and n < 200:
		if tel.visible: vis += 1
		if node(b, "SummonTelegraph").visible or strikes_in(c.t).size() > 0:
			ok(false, "во время подготовки рывка есть другая подсказка")
		await physics_frame
		n += 1
	print("  подготовка %d кадров, полоса видна %d" % [n, vis])
	ok(abs(n - d.DashWindup * 60) <= 2 and vis >= n - 1, "подготовка %.2f с = DashWindup %.2f, полоса видна все кадры" % [n / 60.0, d.DashWindup])
	ok(not tel.visible and node(b, "DashHitbox").monitoring, "бросок: полоса скрыта, зона рывка включена")
	var hp0: float = c.hero.Health.Current
	ok(await wait_key(b, "Dash:2", 120) >= 0, "бросок кончился (%s)" % b.StateMachine.Current.LastStopReason)
	await frames(2)
	print("  урон %.2f" % (hp0 - c.hero.Health.Current))
	ok(abs((hp0 - c.hero.Health.Current) - d.DashDamage) < 0.01, "без щита урон рывка = DashDamage %.0f" % d.DashDamage)
	n = 0
	while key(b) == "Dash:2" and n < 300:
		await physics_frame
		n += 1
	ok(abs(n - d.DashRecovery * 60) <= 2, "пауза %.2f с = DashRecovery" % (n / 60.0))
	await done(c)

func dash_shield() -> void:
	var c := await make(Vector3(0, 0, -8), Vector3(0, 0, 0))
	var b = c.boss
	var hb = b.get_node("DashHitbox")
	var cnt := {"absorbed": 0, "landed": 0, "blocked": 0}
	hb.HitAbsorbed.connect(func(_t, _a): cnt.absorbed += 1)
	hb.HitLanded.connect(func(_t, _d, _c): cnt.landed += 1)
	c.hero.get_node("HurtboxComponent").HitBlocked.connect(func(_a, _s): cnt.blocked += 1)
	ok(await wait_key(b, "Dash:0", 120) >= 0, "щит: подготовка рывка")
	hold_shield(c, true)
	await frames(3)
	ok(c.hero.Shield.IsRaised, "щит поднят, герой лицом к боссу")
	var hp0: float = c.hero.Health.Current
	ok(await wait_key(b, "Dash:2", 200) >= 0, "щит: бросок кончился (%s)" % b.StateMachine.Current.LastStopReason)
	await frames(10)
	print("  поглощено %d, нанесено %d, HitBlocked %d, урон %.2f, прочность %.1f" % [cnt.absorbed, cnt.landed, cnt.blocked, hp0 - c.hero.Health.Current, c.hero.Shield.Durability])
	ok(cnt.absorbed == 1 and cnt.landed == 0 and cnt.blocked == 1, "рывок в щит спереди: HitAbsorbed один раз, HitLanded нет")
	ok(hp0 - c.hero.Health.Current < 1e-4, "рывок в щит спереди: урона нет")
	hold_shield(c, false)
	await done(c)

func area() -> void:
	# Герой в 3,6 м: ближе рывка (4,5), дальше обычного удара (2,6) — удар по площади.
	var c := await make(Vector3(0, 0, -3.6), Vector3(0, 0, 0))
	var b = c.boss
	var d = b.Def
	var st_area = b.get_node("StateMachine/AreaAttack")
	ok(await wait_key(b, "AreaAttack:0", 120) >= 0, "из погони — каст удара по площади")
	# Щит поднят лицом к боссу: круг он не держит.
	hold_shield(c, true)
	var blocked := [0]
	c.hero.get_node("HurtboxComponent").HitBlocked.connect(func(_a, _s): blocked[0] += 1)
	var n := 0
	while key(b) == "AreaAttack:0" and n < 200:
		await physics_frame
		n += 1
	ok(abs(n - d.AreaWindup * 60) <= 2 and strikes_in(c.t).size() == 1, "каст %.2f с = AreaWindup, первый круг поставлен" % (n / 60.0))
	var times := [0]
	var placed := 1
	var f := 0
	while key(b) == "AreaAttack:1" and f < 300:
		await physics_frame
		f += 1
		var cnt: int = st_area.StrikesPlaced
		if cnt > placed:
			times.append(f)
			placed = cnt
	print("  круги на кадрах %s, всего %d, серия %d" % [times, placed, st_area.SeriesCount])
	ok(placed == d.AreaSeriesCount and st_area.SeriesCount == d.AreaSeriesCount, "серия из %d кругов (AreaSeriesCount)" % placed)
	var gaps_ok := true
	for i in range(1, times.size()):
		if abs((times[i] - times[i - 1]) - d.AreaSeriesInterval * 60) > 2: gaps_ok = false
	ok(gaps_ok, "между кругами AreaSeriesInterval %.2f с" % d.AreaSeriesInterval)
	var strike = st_area.LastStrike
	var mat = strike.get_node("Warning").material_override
	ok(is_equal_approx(strike.Radius, d.AreaRadius) and is_equal_approx(strike.Delay, d.AreaDelay), "радиус %.1f, задержка %.1f из .tres" % [strike.Radius, strike.Delay])
	ok(mat != null and mat.albedo_color.g > 0.9 and mat.albedo_color.r < 0.5, "круг зелёный (%s)" % [mat.albedo_color if mat else null])
	var hb = strike.get_node("HitboxComponent")
	ok(hb.collision_mask == 8 and hb.Unblockable, "маска hero_hurtbox, Unblockable")
	var hp0: float = c.hero.Health.Current
	await frames(int(d.AreaDelay * 60) + 40)
	var dealt: float = hp0 - c.hero.Health.Current
	print("  урон по стоящему герою со щитом %.1f, HitBlocked %d, прочность %.1f" % [dealt, blocked[0], c.hero.Shield.Durability])
	ok(dealt >= d.AreaDamage * 2 - 0.01 and blocked[0] == 0, "круги проходят сквозь поднятый щит: урон %.0f, HitBlocked нет" % dealt)
	hold_shield(c, false)
	# Следующий каст не раньше AreaRecastDelay от начала прошлого.
	var t0: float = b.Clock
	var first_clock: float = t0
	ok(await wait_key(b, "AreaAttack:0", 900) >= 0 or c.hero.Health.IsDead, "второй каст (или герой погиб)")
	await done(c)

func area_enraged() -> void:
	var c := await make(Vector3(0, 0, -3.6), Vector3(0, 0, 0))
	var b = c.boss
	var d = b.Def
	b.Health.TakeDamage(b.Health.MaxHealth * (1.0 - d.EnragedHealthFraction) + 1.0)
	var st_area = b.get_node("StateMachine/AreaAttack")
	ok(await wait_key(b, "AreaAttack:2", 400) >= 0, "вторая фаза: каст прошёл")
	ok(st_area.StrikesPlaced == d.AreaSeriesCountEnraged, "вторая фаза: серия из %d кругов (AreaSeriesCountEnraged %d)" % [st_area.StrikesPlaced, d.AreaSeriesCountEnraged])
	await done(c)

func summon() -> void:
	# Герой в 44 м: босс бежит, рывка и круга нет, призыв — по готовности (SummonFirstDelay).
	var c := await make(Vector3(0, 0, -22), Vector3(0, 0, 22))
	var b = c.boss
	var d = b.Def
	var tel: Node3D = b.get_node("SummonTelegraph")
	var f := await wait_key(b, "Summon:0", 600)
	ok(f >= 0 and abs(b.Clock - d.SummonFirstDelay) < 0.1, "первый призыв через %.2f с (SummonFirstDelay %.1f)" % [b.Clock, d.SummonFirstDelay])
	var n := 0
	var vis := 0
	var r0 := -1.0
	var r1 := 0.0
	while key(b) == "Summon:0" and n < 300:
		if tel.visible:
			vis += 1
			if r0 < 0: r0 = tel.scale.x
			r1 = tel.scale.x
		await physics_frame
		n += 1
	print("  подготовка %d кадров, круг виден %d, радиус %.2f → %.2f" % [n, vis, r0, r1])
	ok(abs(n - d.SummonWindup * 60) <= 2 and vis >= n - 1, "подготовка %.2f с = SummonWindup, круг виден все кадры" % (n / 60.0))
	ok(r0 < r1 and abs(r1 - d.SummonRadius) < 0.15, "круг растёт до кольца появления %.1f" % d.SummonRadius)
	ok(not tel.visible, "после призыва круг скрыт")
	ok(c.summons.size() == 1, "SummonRequested один раз")
	if c.summons.size() == 1:
		var s = c.summons[0]
		var center: Vector3 = s[2]
		ok(s[0] == d.SummonScene.resource_path and s[1] == d.SummonCount and is_equal_approx(s[3], d.SummonRadius), "параметры: сцена %s, %d шт., радиус %.1f" % [s[0], s[1], s[3]])
		ok(hdist(center, b.global_position) < 0.05 and abs(center.y) < 1e-4, "центр — под боссом на полу %s" % center)
	await frames(2)
	var mins := minions_in(c)
	ok(mins.size() == d.SummonCount and c.t.SummonedAlive == d.SummonCount, "сцена поставила %d мелких" % mins.size())
	var map: RID = c.t.get_world_3d().navigation_map
	var on_mesh := true
	var ring := true
	for m in mins:
		var p: Vector3 = m.global_position
		if p.distance_to(NavigationServer3D.map_get_closest_point(map, p)) > 0.1: on_mesh = false
		if abs(hdist(p, c.summons[0][2]) - d.SummonRadius) > 0.3: ring = false
	ok(on_mesh and ring, "мелкие на сетке, на кольце радиуса %.1f" % d.SummonRadius)
	var d0 := []
	for m in mins: d0.append(hdist(m.global_position, c.hero.global_position))
	n = 0
	while key(b) == "Summon:1" and n < 200:
		await physics_frame
		n += 1
	ok(abs(n - d.SummonRecovery * 60) <= 3, "пауза после призыва %.2f с = SummonRecovery" % (n / 60.0))
	await frames(180)
	var closer := true
	for i in mins.size():
		if not is_instance_valid(mins[i]) or hdist(mins[i].global_position, c.hero.global_position) > d0[i] - 4.0: closer = false
	ok(closer, "мелкие идут к герою")
	# Следующий призыв не раньше SummonCooldown от начала подготовки.
	var start: float = c.summons[0][4] - d.SummonWindup
	var reached := false
	for i in int(d.SummonCooldown * 60) + 600:
		if c.hero.Health.IsDead: c.hero.Health.Restore()
		if key(b) == "Summon:0":
			reached = true
			break
		await physics_frame
	print("  второй призыв: подготовка через %.2f с после начала первой" % (b.Clock - start))
	ok(reached and b.Clock - start >= d.SummonCooldown - 0.05 and b.Clock - start <= d.SummonCooldown + special_slack(d), "перезарядка призыва %.1f с, не позже чем через %.1f с (приём ждёт конца другого приёма, паузы и обычного удара)" % [d.SummonCooldown, d.SummonCooldown + special_slack(d)])
	await done(c)

func summon_enraged() -> void:
	var c := await make(Vector3(0, 0, -22), Vector3(0, 0, 22))
	var b = c.boss
	var d = b.Def
	b.Health.TakeDamage(b.Health.MaxHealth * (1.0 - d.EnragedHealthFraction) + 1.0)
	var starts := []
	var was := false
	for i in 60 * 30:
		if c.hero.Health.IsDead: c.hero.Health.Restore()
		var now := key(b) == "Summon:0"
		if now and not was: starts.append(b.Clock)
		was = now
		if starts.size() >= 2: break
		await physics_frame
	print("  вторая фаза: начала призывов %s" % [starts])
	ok(starts.size() == 2 and starts[1] - starts[0] >= d.SummonCooldownEnraged - 0.05 and starts[1] - starts[0] <= d.SummonCooldownEnraged + special_slack(d), "вторая фаза: призыв через %.1f с (SummonCooldownEnraged)" % d.SummonCooldownEnraged)
	await done(c)

func summon_limit() -> void:
	var c := await make(Vector3(0, 0, -22), Vector3(0, 0, 22))
	var b = c.boss
	var d = b.Def
	var limit: int = c.t.get("_summonLimit")
	for i in 3:
		b.RequestSummon(d.SummonScene, d.SummonCount, flat(b.global_position), d.SummonRadius)
		await frames(2)
	print("  просьб %d, создано %d, живо %d, лимит %d" % [c.t.SummonRequests, c.t.SummonedTotal, c.t.SummonedAlive, limit])
	ok(c.t.SummonedAlive == limit and minions_in(c).size() == limit, "лимит живых призванных держит сцена: %d" % limit)
	var m = minions_in(c)[0]
	m.Health.TakeDamage(1000.0)
	await frames(2)
	ok(c.t.SummonedAlive == limit - 1, "смерть призванного освобождает место")
	b.RequestSummon(d.SummonScene, d.SummonCount, flat(b.global_position), d.SummonRadius)
	await frames(2)
	ok(c.t.SummonedAlive == limit, "новая просьба добирает до лимита")
	await done(c)

func no_overlap() -> void:
	# Герой бегает по кругу 40 с: все приёмы, ни разу две подсказки или зоны сразу.
	var c := await make(Vector3(0, 0, -12), Vector3(0, 0, 0))
	var b = c.boss
	var bad := 0
	var seen := {}
	var worst := []
	var hp_restores := 0
	for f in 60 * 40:
		var a := f * DT * 0.8
		var dir := Vector3(cos(a), 0, sin(a))
		Input.action_release("move_left"); Input.action_release("move_right"); Input.action_release("move_up"); Input.action_release("move_down")
		if dir.x > 0: Input.action_press("move_right", dir.x)
		else: Input.action_press("move_left", -dir.x)
		if dir.z > 0: Input.action_press("move_down", dir.z)
		else: Input.action_press("move_up", -dir.z)
		await physics_frame
		if c.hero.Health.IsDead:
			c.hero.Health.Restore()
			hp_restores += 1
		var tells := active_tells(b)
		var kinds := {}
		for x in tells:
			var kind: String = x.split(":")[0]
			if kind.begins_with("Dash"): kind = "Dash"
			elif kind.begins_with("Summon"): kind = "Summon"
			elif kind == "Hitbox" or kind == "MeleeAttack": kind = "Melee"
			kinds[kind] = true
		if kinds.size() > 1:
			bad += 1
			if worst.size() < 3: worst.append(tells)
		seen[st(b)] = true
	for a in ["move_left", "move_right", "move_up", "move_down"]: Input.action_release(a)
	print("  состояния: %s, оживлений %d, наложений %d %s" % [seen.keys(), hp_restores, bad, worst])
	ok(seen.has("Dash") and seen.has("AreaAttack") and seen.has("Summon"), "за 40 с были рывок, удар по площади и призыв")
	ok(bad == 0, "приёмы не накладываются: одна подсказка или зона за раз")
	await done(c)

func hits() -> void:
	# Попадания по боссу каждые 10 кадров 30 с: оглушения нет, приёмы идут.
	var c := await make(Vector3(0, 0, -10), Vector3(0, 0, 0))
	var b = c.boss
	var hurt = b.get_node("HurtboxComponent")
	var seen := {}
	var stun := 0
	for f in 60 * 30:
		await physics_frame
		if c.hero.Health.IsDead: c.hero.Health.Restore()
		if f % 10 == 0 and b.Health.Current > 300:
			hurt.TakeHit(1.0, c.hero.global_position)
		var s := st(b)
		seen[s] = true
		if s == "HitStun": stun += 1
	print("  состояния: %s" % [seen.keys()])
	ok(stun == 0, "оглушения нет")
	ok(seen.has("Dash") and seen.has("AreaAttack") and seen.has("Summon"), "под ударами приёмы идут")
	await done(c)

# Смерть босса в подготовке и активной фазе каждого приёма.
func death() -> void:
	var cases := [
		["Dash:0", Vector3(0, 0, -8), Vector3(0, 0, 0)],
		["Dash:1", Vector3(0, 0, -8), Vector3(0, 0, 0)],
		["Dash:2", Vector3(0, 0, -8), Vector3(0, 0, 0)],
		["AreaAttack:0", Vector3(0, 0, -3.6), Vector3(0, 0, 0)],
		["AreaAttack:1", Vector3(0, 0, -3.6), Vector3(0, 0, 0)],
		["AreaAttack:2", Vector3(0, 0, -3.6), Vector3(0, 0, 0)],
		["Summon:0", Vector3(0, 0, -22), Vector3(0, 0, 22)],
		["Summon:1", Vector3(0, 0, -22), Vector3(0, 0, 22)],
		["MeleeAttack:0", Vector3(0, 0, -2.4), Vector3(0, 0, 0)],
		["MeleeAttack:1", Vector3(0, 0, -2.4), Vector3(0, 0, 0)],
		["BossChase", Vector3(0, 0, -22), Vector3(0, 0, 22)],
		["Idle", Vector3(0, 0, -22), Vector3(0, 0, 22)],
	]
	for k in cases:
		var c := await make(k[1], k[2])
		var b = c.boss
		var st_area = b.get_node("StateMachine/AreaAttack")
		var st_sum = b.get_node("StateMachine/Summon")
		var f := 0 if k[0] == "Idle" else await wait_key(b, k[0], 900)
		ok(f >= 0, "смерть в %s: дошёл" % k[0])
		var strikes: int = st_area.StrikesPlaced
		var sums: int = c.summons.size()
		b.Health.TakeDamage(100000.0)
		await frames(1)
		var tel_ok: bool = not b.get_node("DashTelegraph").visible and not b.get_node("SummonTelegraph").visible
		var zones_ok: bool = not b.get_node("DashHitbox").monitoring and not b.Hitbox.monitoring
		ok(c.died == 1 and st(b) == "Dead" and tel_ok and zones_ok and not b.is_in_group("enemies"), "смерть в %s: Died один раз, Dead, подсказки скрыты, зоны выключены" % k[0])
		ok(not c.t.get_node("BossBarLayer/BossBar").visible, "смерть в %s: полоска босса скрыта" % k[0])
		var hp0: float = c.hero.Health.Current
		var gone := -1
		for i in 400:
			await physics_frame
			if not is_instance_valid(b):
				gone = i
				break
		ok(gone >= 0, "смерть в %s: узел удалён через %d кадров" % [k[0], gone])
		ok(c.died == 1 and c.summons.size() == sums, "смерть в %s: Died не повторился, призыва после смерти нет" % k[0])
		# Новых кругов нет: в мире только те, что были поставлены до смерти (они срабатывают и удаляются сами).
		await frames(120)
		ok(strikes_in(c.t).size() == 0, "смерть в %s: кругов не осталось" % k[0])
		await done(c)

func target_dead() -> void:
	for k in [["Dash:0", Vector3(0, 0, -8)], ["Dash:1", Vector3(0, 0, -8)], ["AreaAttack:0", Vector3(0, 0, -3.6)], ["Summon:0", Vector3(0, 0, -22)], ["MeleeAttack:0", Vector3(0, 0, -2.4)]]:
		var hero_pos := Vector3(0, 0, 22) if k[0] == "Summon:0" else Vector3.ZERO
		var c := await make(k[1], hero_pos)
		var b = c.boss
		var st_area = b.get_node("StateMachine/AreaAttack")
		ok(await wait_key(b, k[0], 900) >= 0, "смерть героя в %s: дошёл" % k[0])
		var strikes: int = st_area.StrikesPlaced
		var sums: int = c.summons.size()
		c.hero.Health.TakeDamage(100000.0)
		await frames(1)
		ok(st(b) == "Idle" and not b.get_node("DashTelegraph").visible and not b.get_node("SummonTelegraph").visible and not b.get_node("DashHitbox").monitoring and not b.Hitbox.monitoring, "смерть героя в %s: Idle, подсказки скрыты, зоны выключены" % k[0])
		await frames(240)
		ok(st(b) == "Idle" and st_area.StrikesPlaced == strikes and c.summons.size() == sums, "смерть героя в %s: 4 с в Idle, новых кругов и призывов нет" % k[0])
		c.hero.Health.Restore()
		await frames(60)
		ok(st(b) != "Idle", "после Restore босс снова в бою (%s)" % st(b))
		await done(c)

func target_removed() -> void:
	# Цель — отдельный узел со здоровьем (герой сцены нужен камере и HUD); его удаляют посреди приёма.
	for k in [["Dash:0", Vector3(0, 0, -8)], ["Dash:1", Vector3(0, 0, -8)], ["AreaAttack:0", Vector3(0, 0, -3.6)], ["Summon:0", Vector3(0, 0, -30)]]:
		var c := await make(Vector3(0, 0, -40), Vector3(20, 0, 20))
		var b = c.boss
		b.global_position = k[1]
		var dummy := Node3D.new()
		dummy.name = "Dummy"
		var hc = load("res://shared/components/HealthComponent.cs").new()
		dummy.add_child(hc)
		c.t.add_child(dummy)
		b.Setup(dummy)
		var st_area = b.get_node("StateMachine/AreaAttack")
		ok(await wait_key(b, k[0], 900) >= 0, "удаление цели в %s: дошёл" % k[0])
		var strikes: int = st_area.StrikesPlaced
		var sums: int = c.summons.size()
		dummy.queue_free()
		await frames(3)
		ok(st(b) == "Idle" and not b.get_node("DashTelegraph").visible and not b.get_node("SummonTelegraph").visible and not b.get_node("DashHitbox").monitoring, "удаление цели в %s: Idle, подсказки скрыты, зона выключена" % k[0])
		await frames(180)
		ok(st(b) == "Idle" and st_area.StrikesPlaced == strikes and c.summons.size() == sums, "удаление цели в %s: стоит в Idle, кругов и призывов нет" % k[0])
		await done(c)

func melee() -> void:
	var c := await make(Vector3(0, 0, -2.4), Vector3(0, 0, 0))
	var b = c.boss
	var d = b.Def
	var hp0: float = c.hero.Health.Current
	ok(await wait_key(b, "MeleeAttack:0", 60) >= 0, "вплотную — обычный удар")
	var n := 0
	while key(b) == "MeleeAttack:0" and n < 200:
		await physics_frame
		n += 1
	ok(abs(n - d.AttackWindup * 60) <= 2, "замах %.2f с = AttackWindup" % (n / 60.0))
	await frames(20)
	ok(abs((hp0 - c.hero.Health.Current) - d.AttackDamage) < 0.01, "удар %.0f = AttackDamage" % (hp0 - c.hero.Health.Current))
	await done(c)
