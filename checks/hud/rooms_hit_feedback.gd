extends SceneTree

# Шаг 14, линия HUD: цифры урона и вспышки (HitFeedback), полоски врагов (EnemyHealthBars) и стрелки (OffscreenArrows)
# при смене комнаты бесконечного режима. Главная сцена, уровень endless_stub, выбор — через Session.TrySelectRun.
# Три перехода подряд (1 → 2 → 3 → 4), на каждом:
#   1. В комнате с открытыми выходами — лишний скелет не из волны рядом с героем: HUD следит за ним (полоска здоровья,
#      цифры), удары по нему и по герою дают цифры и вспышки, полоска видна, стрелки к выходам есть.
#   2. По RoomLeaving (обработчик сценария идёт после HUD) — серия ударов по герою сверх обоих пределов и удар по
#      скелету: перед сменой у отклика ровно 40 надписей и 24 вспышки.
#   3. По RoomEntered (после HUD): у отклика нет ни одной надписи и вспышки прошлой комнаты, узлов-детей в дереве нет.
#      Сразу, в том же кадре, ещё одна серия: снова ровно 40 надписей и 24 вспышки, и узлов вспышек в дереве не больше
#      предела (очищенные не идут в предел, но и не остаются в дереве рядом с новыми).
#   4. Через кадр: полоски врагов не следят ни за кем и ничего не рисуют, HUD не помнит дверей, стрелок к выходам и
#      на врагов нет.
#   5. Через полсекунды в новой комнате удар по герою снова даёт свою цифру и вспышку (счёт пределов не задохнулся).
# Арена (level_01): цифра, показанная в перерыве, переживает начало следующей волны и уходит сама, когда доживёт.
# Удары подаёт сценарий вызовом TakeHit: число проверок и их итог от боя не зависят.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/hud/rooms_hit_feedback.gd"

const SCENE := "res://app/main.tscn"
const LEVEL := "endless_stub"
const ARENA_LEVEL := "level_01"
const MINION := "res://features/enemies/skeleton_minion/skeleton_minion.tscn"
const TRANSITIONS := 3
# Ударов в серии: больше обоих пределов отклика.
const BURST := 50
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
# Метка удара после перехода: такой цифры больше никто не покажет.
const MARK_DAMAGE := 777.0

var failures := 0
var checks := 0

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var hud: CanvasLayer
var fb: Node3D
var camera: Camera3D
var session: Node

var max_numbers := 0
var max_effects := 0
var exits_opened := 0
var extra: Node3D = null
var at_leaving := {}
var at_entered := {}
var after_burst := {}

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

func pframes(n: int) -> void:
	for i in n:
		await process_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

# ---------- Отклик ----------

# Дети отклика в дереве: надписи (Label3D) и вспышки (CPUParticles3D); alive — без ждущих удаления в конце кадра.
func fb_nodes(kind: String, alive: bool) -> int:
	var n := 0
	for c in fb.get_children():
		if alive and c.is_queued_for_deletion():
			continue
		if kind == "label" and c is Label3D:
			n += 1
		elif kind == "fx" and c is CPUParticles3D:
			n += 1
		elif kind == "any":
			n += 1
	return n

func has_label(text: String) -> bool:
	for c in fb.get_children():
		if c is Label3D and not c.is_queued_for_deletion() and c.text == text:
			return true
	return false

func feedback_state() -> Dictionary:
	return {"numbers": fb.LiveNumberCount, "effects": fb.LiveEffectCount, "labels": fb_nodes("label", false),
		"fx": fb_nodes("fx", false), "alive": fb_nodes("any", true)}

func hit_hero(damage: float) -> void:
	hero.get_node("HurtboxComponent").TakeHit(damage, hero.global_position + Vector3(1, 0, 0))

func hit_extra() -> void:
	if extra != null and is_instance_valid(extra) and extra.is_inside_tree():
		extra.get_node("HurtboxComponent").TakeHit(0.1, hero.global_position)

func burst() -> void:
	for i in BURST:
		hit_hero(1.0)

# ---------- Обработчики (HUD подписан на поток раньше сценария: к ним он уже отработал) ----------

func on_exits_opened() -> void:
	exits_opened += 1

func on_leaving(_side: int) -> void:
	burst()
	hit_extra()
	at_leaving = feedback_state()

func on_entered(_depth: int, _entry: int) -> void:
	at_entered = feedback_state()
	burst()
	after_burst = feedback_state()

# ---------- Заход ----------

func bind_scene() -> void:
	sc = current_scene
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	hud = sc.get_node("HudRoot")
	fb = hud.HitFeedback
	camera = sc.get_node("FollowCamera")
	# Не больше миллиона: здоровье — float, и при 1e9 удар в 1 его не уменьшает (цифры не будет).
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()

func alive_enemies() -> Array:
	var res := []
	for e in sc.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

func bot_pick() -> String:
	for a in rc.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life" and a.Id != "heal":
			return a.Id
	return rc.CurrentChoice[0].Id

func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(bot_pick())
		await frames(1)

func clear_room() -> void:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive_enemies():
			e.get_node("HealthComponent").TakeDamage(1000000.0)
		await physics_frame
		guard += 1

func place_hero(p: Vector3) -> void:
	hero.global_position = p
	hero.velocity = Vector3.ZERO
	await frames(1)
	camera.SnapToTarget()
	await pframes(2)

func open_sides() -> Array:
	var res := []
	for side in [1, 2, 4]:
		if flow.CurrentRoom.GetDoor(side).StateId == 2:
			res.append(side)
	return res

# Лишний скелет не из волны рядом с героем: заход его не считает, HUD следит за ним, как за врагом волны.
func spawn_extra() -> void:
	extra = load(MINION).instantiate()
	extra.Setup(hero)
	# Корень врагов стоит в начале координат: локальная позиция до входа в дерево — она же мировая.
	extra.position = hero.global_position + Vector3(2.5, 0, 0)
	sc.get_node("Enemies").add_child(extra)
	hud.HitFeedback.TrackEnemy(extra)
	hud.EnemyHealthBars.TrackEnemy(extra)

func transition(n: int) -> void:
	var depth: int = flow.Depth
	print("== Переход %d → %d" % [depth, depth + 1])
	await clear_room()
	await finish_choices()
	await wait_until(func(): return exits_opened == n, 60)
	await place_hero(Vector3(0, 0, 4))
	spawn_extra()
	await frames(2)
	hit_hero(1.0)
	hit_extra()
	await pframes(3)
	var sides := open_sides()
	var bars: Control = hud.EnemyHealthBars
	var exit_marks: int = hud.ExitArrows.VisibleArrowCount + hud.ExitArrows.VisibleMarkerCount
	ok(fb.LiveNumberCount >= 2 and fb.LiveEffectCount >= 1 and bars.TrackedCount == 1 and bars.VisibleBarCount == 1
		and hud.OpenExitCount == sides.size() and sides.size() >= 1 and exit_marks == sides.size(),
		"комната %d: надписей %d, вспышек %d, полосок врагов %d (видно %d), дверей %d, стрелок и маркеров выходов %d"
		% [depth, fb.LiveNumberCount, fb.LiveEffectCount, bars.TrackedCount, bars.VisibleBarCount, hud.OpenExitCount, exit_marks])

	at_leaving = {}
	at_entered = {}
	after_burst = {}
	var door: Node3D = flow.CurrentRoom.GetDoor(sides[0])
	hero.global_position = flat(door.global_position) + INWARD[sides[0]] * 1.0
	await wait_until(func(): return flow.Depth == depth + 1, 120)
	ok(at_leaving.get("numbers", -1) == max_numbers and at_leaving.get("effects", -1) == max_effects,
		"к RoomLeaving после серии ударов в отклике ровно предел: %s" % [at_leaving])
	ok(at_entered.get("numbers", -1) == 0 and at_entered.get("effects", -1) == 0 and at_entered.get("alive", -1) == 0
		and at_entered.get("labels", -1) == 0 and at_entered.get("fx", -1) == 0,
		"к RoomEntered цифр и вспышек прошлой комнаты нет: %s" % [at_entered])
	ok(after_burst.get("numbers", -1) == max_numbers and after_burst.get("effects", -1) == max_effects
		and after_burst.get("labels", -1) == max_numbers and after_burst.get("fx", -1) == max_effects,
		"серия в кадре смены: снова ровно предел, узлов вспышек в дереве %d из %d: %s"
		% [after_burst.get("fx", -1), max_effects, after_burst])

	# Кадр после смены: _Process виджетов прошёл, отрисовка этого кадра — уже без прошлой комнаты.
	await pframes(2)
	var enemy_arrows: int = hud.EnemyArrows.VisibleArrowCount + hud.EnemyArrows.VisibleMarkerCount
	exit_marks = hud.ExitArrows.VisibleArrowCount + hud.ExitArrows.VisibleMarkerCount
	ok(not is_instance_valid(extra) and bars.TrackedCount == 0 and bars.VisibleBarCount == 0 and hud.OpenExitCount == 0
		and exit_marks == 0 and enemy_arrows == 0,
		"после смены: скелет прошлой комнаты удалён, полосок врагов %d (видно %d), дверей %d, стрелок выходов %d, на врагов %d"
		% [bars.TrackedCount, bars.VisibleBarCount, hud.OpenExitCount, exit_marks, enemy_arrows])

	# Серия в кадре смены доживает своё (вспышки 0,3 с), затем новый удар — своя цифра и вспышка.
	await frames(30)
	hit_hero(MARK_DAMAGE)
	ok(has_label("-%d" % int(MARK_DAMAGE)) and fb.LiveEffectCount >= 1 and fb.LiveNumberCount <= max_numbers
		and fb.LiveEffectCount <= max_effects,
		"комната %d: новый удар снова даёт цифру и вспышку (надписей %d, вспышек %d)" % [depth + 1, fb.LiveNumberCount, fb.LiveEffectCount])
	await wait_until(func(): return rc.State == 1, 120)

func run() -> void:
	root.size = Vector2i(1152, 648)
	session = root.get_node("Session")
	var tmp := OS.get_environment("CHECKS_TMP")
	if tmp != "":
		session.SavePath = tmp.path_join("rooms_hit_feedback_save.json")
	ok(session.TrySelectRun(LEVEL, 1), "Session: выбран уровень %s" % LEVEL)
	change_scene_to_file(SCENE)
	await frames(6)
	bind_scene()
	max_numbers = int(fb.get("_maxNumbers"))
	max_effects = int(fb.get("_maxEffects"))
	ok(rc.IsEndless and flow.IsSetUp and max_numbers > 0 and max_effects > 0 and BURST > max_numbers and BURST > max_effects,
		"бесконечный заход; пределы отклика: %d надписей, %d вспышек" % [max_numbers, max_effects])
	flow.ExitsOpened.connect(on_exits_opened)
	flow.RoomLeaving.connect(on_leaving)
	flow.RoomEntered.connect(on_entered)

	await finish_choices()
	await wait_until(func(): return rc.State == 1, 60)
	for n in range(1, TRANSITIONS + 1):
		await transition(n)
	ok(flow.Depth == TRANSITIONS + 1, "пройдено переходов: %d" % (flow.Depth - 1))

	print("== Арена: цифры доживают своё")
	flow.ExitsOpened.disconnect(on_exits_opened)
	flow.RoomLeaving.disconnect(on_leaving)
	flow.RoomEntered.disconnect(on_entered)
	ok(session.TrySelectRun(ARENA_LEVEL, 1), "Session: выбран уровень %s" % ARENA_LEVEL)
	change_scene_to_file(SCENE)
	await frames(6)
	bind_scene()
	ok(not rc.IsEndless and not flow.IsSetUp, "заход на арене, поток комнат не настроен")
	await finish_choices()
	rc.StartNextWave()
	await wait_until(func(): return rc.State == 1, 30)
	await clear_room()
	await finish_choices()
	await frames(2)
	var mark := "-%d" % int(MARK_DAMAGE)
	hit_hero(MARK_DAMAGE)
	rc.StartNextWave()
	var started := await wait_until(func(): return rc.State == 1, 30)
	await frames(10)
	ok(started and has_label(mark) and fb.LiveNumberCount >= 1, "волна 2 началась, цифра перерыва «%s» ещё видна" % mark)
	var gone := await wait_until(func(): return not has_label(mark), 90)
	ok(gone, "цифра «%s» ушла сама, когда дожила" % mark)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
