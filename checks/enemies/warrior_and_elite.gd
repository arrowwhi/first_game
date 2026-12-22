extends SceneTree
# Проверки ветки step-7-warrior-elite: воин, рывок элиты, щит, толпа. Запуск:
# godot-mono --headless --path . --fixed-fps 60 -s warrior_and_elite.gd [-- --only=<имя>]
# Перехватчик щита: features/dev_tools/probes/FrontGuardProbe.cs.

const WARRIOR := "res://features/enemies/warrior/skeleton_warrior.tscn"
const ELITE := "res://features/enemies/elite/elite_warrior.tscn"
const MINION := "res://features/enemies/skeleton_minion/skeleton_minion.tscn"
const DT := 1.0 / 60.0
const REACH_MARGIN := 1.0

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
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--only="):
			only = a.substr(7)
	var tests := ["warrior", "warrior_nostun", "dash_basic", "dash_sidestep_throw", "dash_sidestep_late", "dash_sidestep_early",
		"dash_wall", "dash_no_interrupt", "dash_choice", "dash_death", "dash_target_lost", "dash_shield", "crowd"]
	for t in tests:
		if only != "" and t != only:
			continue
		print("--- ", t)
		await call(t)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)

# ---------- помощники ----------

func enemies_of(sb) -> Array:
	return sb.get_children().filter(func(c): return c is CharacterBody3D and c.has_method("Setup"))

func make(scene_path: String, enemy_pos: Vector3, target_pos: Vector3, count := 1):
	var sb = load("res://features/enemies/enemy_sandbox.tscn").instantiate()
	sb.set("_respawnOnDeath", false)
	sb.set("_startCount", count)
	sb.set("_enemyScene", load(scene_path))
	root.add_child(sb)
	var list := enemies_of(sb)
	if count == 1:
		list[0].global_position = enemy_pos
	sb.get_node("Target").global_position = target_pos
	return sb

func done(sb) -> void:
	sb.queue_free()
	await frames(3)

func st(e) -> String:
	return str(e.StateMachine.Current.name)

func key(e) -> String:
	var s := st(e)
	if s == "MeleeAttack" or s == "Dash":
		s += ":" + str(e.StateMachine.Current.Phase)
	return s

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

func hdist(a: Vector3, b: Vector3) -> float:
	return flat(a - b).length()

# Ждёт, пока ключ состояния врага станет k; возвращает число кадров или -1.
func wait_key(e, k: String, limit: int) -> int:
	for i in limit:
		if key(e) == k:
			return i
		await physics_frame
	return -1

# ---------- воин ----------

func warrior() -> void:
	var sb = make(WARRIOR, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
	var e = enemies_of(sb)[0]
	var target: Node3D = sb.get_node("Target")
	var hp = target.get_node("HealthComponent")
	ok(is_equal_approx(e.Health.MaxHealth, 140.0), "воин: здоровье 140 (мелкий 40), есть %s" % e.Health.MaxHealth)
	ok(is_equal_approx(e.MoveSpeed, 3.0), "воин: скорость бега 3 м/с (мелкий 5, герой 6), есть %s" % e.MoveSpeed)
	var def = e.Def
	var seq := []
	var last := ""
	var windup_start := -1
	var windups := []
	var actives := []
	var dmg := []
	var prev_hp: float = hp.Current
	var chase_from = null
	var chase_speed := 0.0
	for f in 60 * 12:
		await physics_frame
		var k := key(e)
		if k != last:
			seq.append(k)
			if k == "MeleeAttack:0":
				windup_start = f
			elif k == "MeleeAttack:1":
				actives.append(f)
				windups.append(f - windup_start)
			last = k
		if k == "Chase" and f > 30 and f < 90:
			if chase_from == null:
				chase_from = [f, e.global_position]
			else:
				chase_speed = hdist(e.global_position, chase_from[1]) / ((f - chase_from[0]) * DT)
		if hp.Current < prev_hp - 1e-4:
			dmg.append(prev_hp - hp.Current)
			prev_hp = hp.Current
	var s := ",".join(seq.slice(0, 7))
	print("  последовательность: ", s)
	ok(seq.slice(0, 6) == ["Idle", "Chase", "MeleeAttack:0", "MeleeAttack:1", "MeleeAttack:2", "Chase"], "воин: Idle → Chase → замах → удар → восстановление → Chase")
	ok(seq.size() > 6 and seq[6] == "MeleeAttack:0", "воин: из погони снова замах")
	ok(chase_speed > 2.6 and chase_speed < 3.2, "воин: в погоне идёт ~3 м/с, есть %.2f" % chase_speed)
	var wexp: float = def.AttackWindup * 60.0
	ok(windups.size() >= 3 and windups.all(func(w): return abs(w - wexp) <= 2), "воин: замах %.0f кадров (%.2f с, у мелкого 0,45), есть %s" % [wexp, def.AttackWindup, str(windups)])
	# От начала одного удара до начала следующего: окно и пауза (отсчёт готовности), кадр погони и новый замах.
	var iexp: float = (def.AttackWindup + def.AttackActiveTime + def.AttackCooldown) * 60.0
	var intervals := []
	for i in range(1, actives.size()):
		intervals.append(actives[i] - actives[i - 1])
	ok(intervals.size() >= 3 and intervals.all(func(x): return abs(x - iexp) <= 3), "воин: интервал ударов %.0f кадров (%.2f с, у мелкого 1,65), есть %s" % [iexp, def.AttackWindup + def.AttackActiveTime + def.AttackCooldown, str(intervals)])
	ok(dmg.size() == actives.size() and dmg.all(func(d): return abs(d - def.AttackDamage) < 0.01), "воин: каждый удар снимает %s (мелкий 10), ударов %d, урон %s" % [def.AttackDamage, actives.size(), str(dmg)])
	var box: Vector3 = e.get_node("HitboxComponent/CollisionShape3D").shape.size
	var m = load(MINION).instantiate()
	var mbox: Vector3 = m.get_node("HitboxComponent/CollisionShape3D").shape.size
	m.free()
	ok(box.x >= 1.7 * mbox.x and box.z > mbox.z, "воин: зона атаки шире, %s против %s у мелкого" % [box, mbox])
	await done(sb)

# Удар героя по воину в замахе не сбивает: оглушения у воина нет.
func warrior_nostun() -> void:
	var sb = make(WARRIOR, Vector3(-10, 0, -10), Vector3(-10, 0, -8.6))
	var e = enemies_of(sb)[0]
	var target: Node3D = sb.get_node("Target")
	ok(e.StateMachine.get("_hitStunState") == null, "воин: у машины нет оглушения")
	ok(await wait_key(e, "MeleeAttack:0", 300) >= 0, "воин: начал замах")
	await frames(10)
	var hurt = e.get_node("HurtboxComponent")
	var hp_before: float = e.Health.Current
	hurt.TakeHit(5.0, target.global_position)
	await frames(2)
	ok(key(e) == "MeleeAttack:0", "воин: попадание в замахе не прерывает удар, состояние %s" % key(e))
	ok(e.Health.Current < hp_before, "воин: урон по воину прошёл")
	await done(sb)

# ---------- рывок ----------

func dash_basic() -> void:
	var sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
	var e = enemies_of(sb)[0]
	var target: Node3D = sb.get_node("Target")
	var hp = target.get_node("HealthComponent")
	var dash = e.get_node("StateMachine/Dash")
	var tel: Node3D = e.get_node("DashTelegraph")
	var hb = e.get_node("DashHitbox")
	var def = e.Def
	ok(is_equal_approx(e.Health.MaxHealth, 400.0) and not def.IsBoss and def.DisplayName != "", "элита: здоровье 400, IsBoss=false, имя «%s»" % def.DisplayName)
	ok(not tel.visible, "подсказка скрыта до рывка")
	var start := await wait_key(e, "Dash:0", 400)
	ok(start >= 0, "элита на 7 м переходит в рывок")
	var seq := []
	var last := ""
	var windup_frames := 0
	var tel_vis_windup := true
	var tel_hidden_after := true
	var tel_len := 0.0
	var dash_frames := 0
	var rec_frames := 0
	var rec_pos = null
	var rec_move := 0.0
	var dmg := []
	var prev_hp: float = hp.Current
	var point_ok := false
	var target_at_start := target.global_position
	var after_rec := ""
	for f in 60 * 4:
		var k := key(e)
		if k != last:
			seq.append(k)
			if k == "Dash:1":
				point_ok = hdist(dash.DashPoint, target_at_start) < 0.05
			last = k
		if k == "Dash:0":
			windup_frames += 1
			tel_vis_windup = tel_vis_windup and tel.visible
			tel_len = tel.global_transform.basis.z.length()
		elif k == "Dash:1":
			dash_frames += 1
			tel_hidden_after = tel_hidden_after and not tel.visible
		elif k == "Dash:2":
			rec_frames += 1
			tel_hidden_after = tel_hidden_after and not tel.visible
			if rec_pos == null:
				rec_pos = e.global_position
			rec_move = max(rec_move, hdist(e.global_position, rec_pos))
		elif rec_frames > 0 and after_rec == "":
			after_rec = k
		if hp.Current < prev_hp - 1e-4:
			dmg.append(prev_hp - hp.Current)
			prev_hp = hp.Current
		await physics_frame
		if after_rec != "":
			break
	print("  последовательность: ", ",".join(seq), "; остановка: ", dash.LastStopReason)
	ok(abs(windup_frames - def.DashWindup * 60.0) <= 2, "подготовка %d кадров (%.2f с)" % [windup_frames, def.DashWindup])
	ok(tel_vis_windup, "подсказка видна все кадры подготовки")
	ok(abs(tel_len - 7.0) < 0.15, "длина подсказки = расстоянию до цели 7 м, есть %.2f" % tel_len)
	ok(tel_hidden_after, "подсказка скрыта в броске и паузе")
	ok(point_ok, "точка броска = положение цели в конце подготовки")
	ok(dash_frames > 0 and dash_frames < 40, "бросок длился %d кадров" % dash_frames)
	ok(dash.LastStopReason == "stalled", "о тело цели бросок останавливается (упёрся), причина %s" % dash.LastStopReason)
	ok(dmg.size() == 1 and abs(dmg[0] - def.DashDamage) < 0.01, "урон рывка ровно один раз, %s" % str(dmg))
	ok(abs(rec_frames - def.DashRecovery * 60.0) <= 2, "пауза после рывка %d кадров (%.2f с)" % [rec_frames, def.DashRecovery])
	ok(rec_move < 0.05, "в паузе элита стоит, сдвиг %.3f м" % rec_move)
	ok(after_rec == "MeleeAttack:0" or after_rec == "DashChase", "после паузы — погоня или удар вблизи: %s" % after_rec)
	ok(not hb.monitoring, "зона рывка выключена после броска")
	await done(sb)

# Цель уходит шагом в сторону во время броска: промах, бросок доходит до запомненной точки.
func dash_sidestep_throw() -> void:
	await sidestep_case("во время броска", -1, false)

# Цель начинает шаг за 0,15 с до конца подготовки и продолжает в броске: промах.
func dash_sidestep_late() -> void:
	await sidestep_case("за 0,15 с до конца подготовки", 9, false)

# Шаг в начале подготовки: враг доворачивает, бросок идёт в новую точку — попадание (так задумано).
func dash_sidestep_early() -> void:
	await sidestep_case("в начале подготовки (успевает довернуть)", 54, true)

# frames_before_end: за сколько кадров до конца подготовки цель начинает идти (6 м/с, 3 м); -1 — с первого кадра броска.
func sidestep_case(label: String, frames_before_end: int, expect_hit: bool) -> void:
	var sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
	var e = enemies_of(sb)[0]
	var target: Node3D = sb.get_node("Target")
	var hp = target.get_node("HealthComponent")
	var dash = e.get_node("StateMachine/Dash")
	var def = e.Def
	ok(await wait_key(e, "Dash:0", 400) >= 0, "сторона (%s): подготовка началась" % label)
	var windup_total := int(round(def.DashWindup * 60.0))
	var move_from := -1
	if frames_before_end >= 0:
		move_from = windup_total - frames_before_end
	var moved := 0.0
	var f := 0
	var hp0: float = hp.Current
	var last_set := target.global_position
	var point_ok := true
	var seen_dash := false
	while f < 240:
		var moving := (move_from >= 0 and f >= move_from) or (move_from < 0 and key(e) == "Dash:1")
		if moving and moved < 3.0:
			target.global_position += Vector3(0.1, 0, 0)
			moved += 0.1
			last_set = target.global_position
		var before := last_set
		await physics_frame
		if key(e) == "Dash:1" and not seen_dash:
			seen_dash = true
			point_ok = hdist(dash.DashPoint, before) < 0.05
		if key(e) == "Dash:2":
			break
		f += 1
	var hit: bool = hp.Current < hp0 - 1e-4
	print("  остановка: %s, точка %s, сдвиг цели %.1f м" % [dash.LastStopReason, dash.DashPoint, moved])
	ok(point_ok, "сторона (%s): бросок идёт в точку цели на конец подготовки" % label)
	if expect_hit:
		ok(hit, "сторона (%s): попадание" % label)
	else:
		ok(not hit, "сторона (%s): промах, урона нет" % label)
		ok(dash.LastStopReason == "arrived" and hdist(e.global_position, dash.DashPoint) < 0.3, "сторона (%s): бросок дошёл до запомненной точки и встал" % label)
	await done(sb)

func dash_wall() -> void:
	var sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
	var e = enemies_of(sb)[0]
	var target: Node3D = sb.get_node("Target")
	var hp = target.get_node("HealthComponent")
	var dash = e.get_node("StateMachine/Dash")
	ok(await wait_key(e, "Dash:0", 400) >= 0, "стена: подготовка началась")
	# Стена появляется на пути броска после начала подготовки (на старте линия была свободна).
	var wall := StaticBody3D.new()
	wall.collision_layer = 1
	wall.collision_mask = 0
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(4, 2, 0.5)
	cs.shape = box
	wall.add_child(cs)
	sb.add_child(wall)
	wall.global_position = Vector3(-10, 1, -6)
	var hp0: float = hp.Current
	ok(await wait_key(e, "Dash:2", 200) >= 0, "стена: бросок кончился, пауза")
	print("  остановка: %s, z врага %.2f (стена с z −6,25)" % [dash.LastStopReason, e.global_position.z])
	ok(dash.LastStopReason == "wall", "стена останавливает бросок (причина %s)" % dash.LastStopReason)
	ok(e.global_position.z < -6.25 - 0.6 and e.global_position.z > -7.2, "враг встал у стены, z %.2f" % e.global_position.z)
	ok(is_equal_approx(hp.Current, hp0), "стена: урона по цели нет")
	await frames(90)
	ok(st(e) != "Dash", "стена: после паузы враг вышел из рывка (%s)" % st(e))
	await done(sb)

# Попадания по элите в подготовке, броске и паузе рывок не сбивают, даже если у машины есть оглушение.
func dash_no_interrupt() -> void:
	for with_stun in [false, true]:
		var sb = load("res://features/enemies/enemy_sandbox.tscn").instantiate()
		sb.set("_respawnOnDeath", false)
		sb.set("_startCount", 1)
		sb.set("_enemyScene", load(ELITE))
		root.add_child(sb)
		var e = enemies_of(sb)[0]
		e.global_position = Vector3(-10, 0, -10)
		var target: Node3D = sb.get_node("Target")
		target.global_position = Vector3(-10, 0, -3)
		var label := "с оглушением" if with_stun else "без оглушения"
		if with_stun:
			e.StateMachine.set("_hitStunState", e.get_node("StateMachine/HitStun"))
		var hurt = e.get_node("HurtboxComponent")
		ok(await wait_key(e, "Dash:0", 400) >= 0, "попадания (%s): подготовка началась" % label)
		var phases := {}
		var broke := false
		var hits := 0
		for f in 200:
			var k := key(e)
			if not k.begins_with("Dash"):
				break
			phases[k] = true
			if f % 6 == 0:
				hurt.TakeHit(1.0, target.global_position)
				hits += 1
			await physics_frame
			var k2 := key(e)
			if k2 == "HitStun":
				broke = true
				break
		ok(not broke and phases.has("Dash:0") and phases.has("Dash:1") and phases.has("Dash:2"), "попадания (%s): %d попаданий в подготовке, броске и паузе не сбили рывок" % [label, hits])
		if with_stun:
			# Контроль: вне рывка оглушение у этой копии работает.
			await frames(5)
			var outside := key(e)
			hurt.TakeHit(1.0, target.global_position)
			ok(st(e) == "HitStun", "попадания (с оглушением): вне рывка (%s) попадание оглушает — проверка не пустая" % outside)
		await done(sb)

func dash_choice() -> void:
	# Вблизи — обычный удар.
	var sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -8.5))
	var e = enemies_of(sb)[0]
	var target: Node3D = sb.get_node("Target")
	var first := ""
	for f in 300:
		await physics_frame
		var s := st(e)
		if s == "MeleeAttack" or s == "Dash":
			first = s
			break
	ok(first == "MeleeAttack", "выбор: на 1,5 м — удар вблизи (%s)" % first)
	await done(sb)
	# 3 м — между AttackRange и DashMinRange: подходит, не рвётся.
	sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -7))
	e = enemies_of(sb)[0]
	first = ""
	for f in 300:
		await physics_frame
		var s := st(e)
		if s == "MeleeAttack" or s == "Dash":
			first = s
			break
	ok(first == "MeleeAttack", "выбор: на 3 м (меньше DashMinRange 4) — подходит и бьёт вблизи (%s)" % first)
	await done(sb)
	# 7 м — рывок; потом цель держится в 7 м: второй рывок только через DashCooldown.
	sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
	e = enemies_of(sb)[0]
	target = sb.get_node("Target")
	var def = e.Def
	ok(await wait_key(e, "Dash:0", 400) >= 0, "выбор: на 7 м — рывок")
	var t0: float = e.Clock
	ok(await wait_key(e, "Dash:2", 200) >= 0, "выбор: первый рывок дошёл до паузы")
	await wait_key(e, "DashChase", 200)
	var second := -1.0
	var melee_between := false
	for f in 60 * 8:
		# Цель уходит на 7 м от врага по диагонали площадки, чтобы рывок был доступен по дистанции.
		var dir := Vector3(-1, 0, 1).normalized()
		target.global_position = flat(e.global_position) + dir * 7.0
		await physics_frame
		var s := st(e)
		if s == "MeleeAttack":
			melee_between = true
		if s == "Dash":
			second = e.Clock
			break
	print("  второй рывок через %.2f с после первого" % (second - t0))
	ok(second > 0 and abs((second - t0) - def.DashCooldown) < 0.1, "выбор: второй рывок через DashCooldown %.1f с" % def.DashCooldown)
	ok(not melee_between, "выбор: на 7 м в ожидании перезарядки удара вблизи нет")
	await done(sb)

func dash_death() -> void:
	for phase in [0, 1, 2]:
		var sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
		var e = enemies_of(sb)[0]
		var target: Node3D = sb.get_node("Target")
		var hp = target.get_node("HealthComponent")
		var tel: Node3D = e.get_node("DashTelegraph")
		var hb = e.get_node("DashHitbox")
		var died := [0]
		e.Died.connect(func(): died[0] += 1)
		ok(await wait_key(e, "Dash:%d" % phase, 500) >= 0, "смерть: дошёл до фазы %d" % phase)
		var hp0: float = hp.Current
		e.Health.TakeDamage(1e6)
		await frames(2)
		ok(died[0] == 1, "смерть в фазе %d: Died один раз" % phase)
		ok(st(e) == "Dead", "смерть в фазе %d: состояние Dead" % phase)
		ok(not tel.visible and not hb.monitoring, "смерть в фазе %d: подсказка скрыта, зона рывка выключена" % phase)
		await frames(160)
		ok(not is_instance_valid(e), "смерть в фазе %d: узел удалён после клипа" % phase)
		ok(died[0] == 1, "смерть в фазе %d: Died так и пришёл один раз" % phase)
		if phase == 1:
			ok(is_equal_approx(hp.Current, hp0), "смерть в броске: урона по цели нет")
		await done(sb)

func dash_target_lost() -> void:
	# Смерть цели в броске.
	var sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
	var e = enemies_of(sb)[0]
	var target: Node3D = sb.get_node("Target")
	var hp = target.get_node("HealthComponent")
	var hb = e.get_node("DashHitbox")
	var landed := [0]
	hb.HitLanded.connect(func(_t, _d, _c): landed[0] += 1)
	ok(await wait_key(e, "Dash:1", 500) >= 0, "смерть цели: бросок начался")
	hp.TakeDamage(1e9)
	await frames(1)
	ok(st(e) == "Idle", "смерть цели в броске: враг в Idle (%s)" % st(e))
	await frames(30)
	ok(landed[0] == 0 and not hb.monitoring, "смерть цели в броске: урона нет, зона выключена")
	await done(sb)
	# Смерть цели в подготовке.
	sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
	e = enemies_of(sb)[0]
	target = sb.get_node("Target")
	var tel: Node3D = e.get_node("DashTelegraph")
	ok(await wait_key(e, "Dash:0", 500) >= 0, "смерть цели: подготовка началась")
	await frames(20)
	target.get_node("HealthComponent").TakeDamage(1e9)
	await frames(1)
	ok(st(e) == "Idle" and not tel.visible, "смерть цели в подготовке: Idle, подсказка скрыта")
	await done(sb)
	# Удаление цели в подготовке и в броске.
	for k in ["Dash:0", "Dash:1"]:
		sb = make(ELITE, Vector3(-10, 0, -10), Vector3(-10, 0, -3))
		e = enemies_of(sb)[0]
		target = sb.get_node("Target")
		tel = e.get_node("DashTelegraph")
		hb = e.get_node("DashHitbox")
		ok(await wait_key(e, k, 500) >= 0, "удаление цели: дошёл до %s" % k)
		target.queue_free()
		await frames(3)
		ok(st(e) == "Idle" and not tel.visible and not hb.monitoring, "удаление цели в %s: Idle, подсказка скрыта, зона выключена" % k)
		await frames(60)
		ok(st(e) == "Idle", "удаление цели в %s: враг так и стоит в Idle" % k)
		await done(sb)

func dash_shield() -> void:
	for front in [true, false]:
		var label := "спереди" if front else "сзади"
		var epos := Vector3(-10, 0, -10) if front else Vector3(-10, 0, 4)
		var sb = make(ELITE, epos, Vector3(-10, 0, -3))
		var e = enemies_of(sb)[0]
		var target: Node3D = sb.get_node("Target")
		var hp = target.get_node("HealthComponent")
		var hurt = target.get_node("HurtboxComponent")
		var guard = load("res://features/dev_tools/probes/FrontGuardProbe.cs").new()
		sb.add_child(guard)
		guard.InstallOn(hurt, target)
		var hb = e.get_node("DashHitbox")
		var c := {"absorbed": 0, "landed": 0, "blocked": 0}
		hb.HitAbsorbed.connect(func(_t, _a): c.absorbed += 1)
		hb.HitLanded.connect(func(_t, _d, _cr): c.landed += 1)
		hurt.HitBlocked.connect(func(_a, _s): c.blocked += 1)
		ok(await wait_key(e, "Dash:1", 500) >= 0, "щит %s: бросок начался" % label)
		var hp0: float = hp.Current
		var t := await wait_key(e, "Dash:2", 120)
		ok(t >= 0, "щит %s: бросок кончился (%d кадров), пауза" % [label, t])
		await frames(80)
		var after := st(e)
		var dealt: float = hp0 - hp.Current
		print("  поглощено %d, нанесено %d, HitBlocked %d, урон %.2f, после паузы %s" % [c.absorbed, c.landed, c.blocked, dealt, after])
		if front:
			ok(c.absorbed == 1 and c.landed == 0 and c.blocked == 1, "щит спереди: HitAbsorbed один раз, HitLanded нет")
			ok(dealt < 1e-4, "щит спереди: урона нет")
		else:
			ok(c.absorbed == 0 and c.landed == 1, "щит сзади: удар прошёл один раз")
			ok(abs(dealt - e.Def.DashDamage) < 0.01, "щит сзади: урон %.2f = DashDamage" % dealt)
		ok(after != "Dash", "щит %s: рывок завершился, враг вышел из него (%s)" % [label, after])
		await done(sb)

func crowd() -> void:
	await crowd_case(2, 3, true)
	# Восемь у неподвижной цели: справочно, без PASS/FAIL (очередь за бьющими — известное ограничение контракта).
	await crowd_case(3, 4, false)

func crowd_case(warriors: int, minions: int, strict: bool) -> void:
	# 3 воина в точках появления песочницы, плюс элита и 4 мелких скелета рядом; цель — мишень песочницы.
	var sb = load("res://features/enemies/enemy_sandbox.tscn").instantiate()
	sb.set("_respawnOnDeath", false)
	sb.set("_startCount", warriors)
	sb.set("_enemyScene", load(WARRIOR))
	root.add_child(sb)
	var target: Node3D = sb.get_node("Target")
	var extra := [[ELITE, Vector3(0, 0, -12)], [MINION, Vector3(-6, 0, -9)], [MINION, Vector3(6, 0, -9)], [MINION, Vector3(-1.5, 0, -11)], [MINION, Vector3(1.5, 0, -11)]].slice(0, 1 + minions)
	for x in extra:
		var en = load(x[0]).instantiate()
		en.position = x[1]
		en.Setup(target)
		sb.add_child(en, true)
	var list := enemies_of(sb)
	var best := {}
	var attacked := {}
	for en in list:
		best[en] = 1e9
		attacked[en] = 0
	for f in 60 * 25:
		await physics_frame
		if OS.get_cmdline_user_args().has("--trace") and f % 120 == 0:
			var line := "  t=%2d " % (f / 60)
			for en in list:
				line += "%s:%s(%.1f,%.1f) " % [str(en.name).replace("Skeleton", "").replace("Warrior", "W").replace("Minion", "M"), st(en), en.global_position.x, en.global_position.z]
			print(line)
		for en in list:
			best[en] = min(best[en], hdist(en.global_position, target.global_position))
			var s := st(en)
			if s == "MeleeAttack" or s == "Dash":
				attacked[en] += 1
	# Запас 1 м сверх AttackRange: обход соседей (RVO) в движке многопоточный, в толпе усиленного воина
	# иногда оттесняют на 0,6–0,7 м, и с запасом 0,6 м проверка падала примерно в одном прогоне из пяти.
	var all_ok := true
	for en in list:
		var r: float = en.Def.AttackRange
		var reached: bool = best[en] <= r + REACH_MARGIN
		all_ok = all_ok and reached
		print("  %s: ближе всего %.2f м (AttackRange %.1f), кадров в атаке %d" % [en.name, best[en], r, attacked[en]])
	var n := 1 + warriors + minions
	if not strict:
		print("  INFO толпа %d: все подошли на AttackRange + %.1f м: %s" % [n, REACH_MARGIN, all_ok])
		await done(sb)
		return
	ok(list.size() == n, "толпа %d: %d врагов" % [n, n])
	ok(all_ok, "толпа %d: каждый хотя бы раз подошёл к цели ближе AttackRange + %.1f м" % [n, REACH_MARGIN])
	await done(sb)
