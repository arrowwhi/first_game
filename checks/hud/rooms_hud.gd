extends SceneTree

# Шаг 14, линия HUD: интерфейс бесконечного режима на комнатах (features/hud/HudRoot, ScreenFade, OffscreenArrows).
# Главная сцена, уровень endless_stub (набор только из room_stub), выбор — через Session.TrySelectRun, как endless_rooms.
#   1. Шапка до волны 1 и в бою: «Комната 1», «Рекорд: M» рядом, ступени нет, «Осталось: R / T» по заходу,
#      подсказки «Двери открыты», стрелок к выходам и затемнения нет.
#   2. Комната 1 зачищена: до выбора способности дверей нет; по ExitsOpened — подсказка и зелёные стрелки с древком
#      к каждому открытому выходу (отличаются от стрелок врагов цветом и формой), направление — к своей двери и на её
#      сторону экрана; дверь в кадре получает маркер над собой, а не стрелку. Подсказка и шапка внутри холста при
#      1152×648 и 1152×864 (4:3), подсказка не ложится на строки оружия и способностей.
#   3. Переход 1 → 2: к RoomLeaving экран чёрный, подсказки и стрелок нет; к RoomEntered — уже «Комната 2» без счётчика
#      врагов; к началу волны затемнение снято.
#   4. Затемнение по FadeRequested с длительностью (сигнал подаёт сценарий): плавно в чёрное и обратно, на паузе дерева
#      стоит, новый запрос прерывает прежний, щелчков не ловит; меню паузы открывается поверх чёрного экрана.
#   5. Переход 2 → 3 со смертью героя в кадре смены: экран не чёрный, панель исхода «Пройдено комнат: 2, рекорд: 2» и
#      «Новый рекорд!» (рекорд до захода 1); при рекорде 2 и 5 пометки нет; затемнить экран под панелью нельзя;
#      панель исхода выше затемнения, меню паузы на слое выше HUD; панель внутри холста при обоих размерах.
#   6. «Начать заново»: новый HUD без затемнения, снова «Комната 1». Выход в главное меню посреди затемнения: HUD
#      освобождён, пауза снята.
#   7. Арена (level_01) не изменилась: ступень видна, рекорда нет, «Дальше» есть, «Волна 1 / 10», исход «Волна 1 из 10»
#      без пометки рекорда, ни подсказки дверей, ни стрелок выходов, ни затемнения.
# Число проверок не зависит от случая (стороны и число выходов): проверки по выходам собраны в одну на все двери.
# С ключом window — настоящее окно (1152×648 и 1280×960, холст 1152×864) и снимки в CHECKS_TMP/rooms_hud/shots.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono [--headless] --path . --fixed-fps 60 -s "$PWD/checks/hud/rooms_hud.gd" -- [window]

const SCENE := "res://app/main.tscn"
const LEVEL := "endless_stub"
const ARENA_LEVEL := "level_01"
const RECORD_BEFORE := 1
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
# Куда на экране смотрит стрелка к двери стороны: север — вверх, восток — вправо, запад — влево.
const SCREEN_SIDE := {1: Vector2(0, -1), 2: Vector2(1, 0), 4: Vector2(-1, 0)}
# Где встать, чтобы дверь стороны была далеко за кадром: у противоположной стены.
const FAR_FROM := {1: Vector3(0, 0, 10), 2: Vector3(-12, 0, 0), 4: Vector3(12, 0, 0)}

var failures := 0
var checks := 0
var window := false
var shots_dir := ""

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var hud: CanvasLayer
var camera: Camera3D
var pm: CanvasLayer
var session: Node

var exits_opened := 0
var kill_on_enter := false
var at_leaving := {}
var at_entered := {}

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

func checks_tmp(sub: String) -> String:
	var d := OS.get_environment("CHECKS_TMP")
	if d == "":
		d = OS.get_cache_dir().path_join("game_checks")
	d = d.path_join(sub)
	DirAccess.make_dir_recursive_absolute(d)
	return d

# Снимок после отрисовки кадра; окно, которое macOS не рисует, не держит сценарий дольше 60 кадров.
var drawn := false
func _on_drawn() -> void:
	drawn = true

func shot(name: String) -> void:
	if not window:
		return
	RenderingServer.force_draw()
	drawn = false
	if not RenderingServer.frame_post_draw.is_connected(_on_drawn):
		RenderingServer.frame_post_draw.connect(_on_drawn)
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn:
		print("  снимок %s устарел: окно не рисуется" % name)
	root.get_texture().get_image().save_png(shots_dir + "/" + name + ".png")
	print("  снимок ", shots_dir + "/" + name + ".png")

# Размер холста: без окна — размер корня, с окном — размер окна (1280×960 даёт холст 1152×864).
func set_canvas(big: bool) -> void:
	if window:
		DisplayServer.window_set_size(Vector2i(1280, 960) if big else Vector2i(1152, 648))
	else:
		root.size = Vector2i(1152, 864) if big else Vector2i(1152, 648)
	await pframes(3)

func canvas_name() -> String:
	var s := root.get_visible_rect().size
	return "%dx%d" % [int(s.x), int(s.y)]

# ---------- Обработчики ----------

func on_exits_opened() -> void:
	exits_opened += 1

# HUD подписан на поток раньше сценария (Main, _Ready): к этим обработчикам он уже отработал.
func on_leaving(side: int) -> void:
	at_leaving = {"alpha": hud.Fade.Alpha, "fade_visible": hud.Fade.visible, "hint": hud.DoorsHintVisible,
		"arrows": hud.ExitArrows.VisibleArrowCount + hud.ExitArrows.VisibleMarkerCount}

func on_entered(depth: int, entry: int) -> void:
	at_entered = {"depth": depth, "label": hud.get_node("%WaveLabel").text, "counter": hud.get_node("%WaveCounter").visible,
		"enemies": hud.get_node("%EnemiesLabel").visible, "alpha": hud.Fade.Alpha}
	if kill_on_enter:
		hero.Health.TakeDamage(10000000.0)

# ---------- Помощники ----------

func bind_scene() -> void:
	sc = current_scene
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	hud = sc.get_node("HudRoot")
	camera = sc.get_node("FollowCamera")
	pm = sc.get_node("PauseMenu")

func alive_enemies() -> Array:
	var res := []
	for e in sc.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

# Бот выбора, как в run/endless_rooms: без «Запаса здоровья», «Дополнительной жизни» и лечения.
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

func label(path: String) -> Label:
	return hud.get_node(path)

func enemies_text() -> String:
	return "Осталось: %d / %d" % [rc.EnemiesRemaining, rc.EnemiesTotal]

func place_hero(p: Vector3) -> void:
	hero.global_position = p
	hero.velocity = Vector3.ZERO
	await frames(1)
	camera.SnapToTarget()
	await pframes(2)

func zone_point(side: int) -> Vector3:
	var door: Node3D = flow.CurrentRoom.GetDoor(side)
	return flat(door.global_position) + INWARD[side] * 1.0

func door_aim(door: Node3D) -> Vector3:
	return door.global_position + Vector3.UP * float(hud.ExitArrows.get("_targetHeight"))

func inside(c: Control) -> bool:
	return root.get_visible_rect().encloses(c.get_global_rect())

# Все стороны открытых выходов текущей комнаты.
func open_sides() -> Array:
	var res := []
	for side in [1, 2, 4]:
		if flow.CurrentRoom.GetDoor(side).StateId == 2:
			res.append(side)
	return res

# Стрелки при открытых дверях: от каждой стены — к своей двери за кадром, вблизи — маркер.
func check_exit_arrows() -> void:
	var sides := open_sides()
	var arrows: Control = hud.ExitArrows
	ok(sides.size() >= 1 and flow.OpenExits.size() == sides.size(), "открыто выходов %d: %s" % [sides.size(), sides])

	# Каждая дверь далеко: стрелка указывает на её проекцию и на её сторону экрана.
	var far_ok := true
	var far_info := []
	for side in sides:
		await place_hero(FAR_FROM[side])
		var door: Node3D = flow.CurrentRoom.GetDoor(side)
		var p := door_aim(door)
		var center: Vector2 = arrows.size / 2.0
		var want: Vector2 = (center - camera.unproject_position(p)) if camera.is_position_behind(p) else (camera.unproject_position(p) - center)
		want = want.normalized()
		var found := false
		for d in arrows.ArrowDirections:
			if d.dot(want) > 0.999 and d.dot(SCREEN_SIDE[side]) > 0.7:
				found = true
		far_ok = far_ok and found and hud.DoorsHintVisible
		far_info.append("%d: %s" % [side, arrows.ArrowDirections])
	ok(far_ok, "к каждой далёкой двери — стрелка на её сторону экрана: %s" % [far_info])

	# Каждая дверь в 5 м от героя: в кадре, у неё маркер, а стрелок ровно по числу дверей за кадром.
	var near_ok := true
	var near_info := []
	for side in sides:
		var door: Node3D = flow.CurrentRoom.GetDoor(side)
		await place_hero(flat(door.global_position) + INWARD[side] * 5.0)
		var screen := camera.unproject_position(door_aim(door))
		var in_frame := root.get_visible_rect().grow(-8.0).has_point(screen) and not camera.is_position_behind(door_aim(door))
		var markers: int = arrows.VisibleMarkerCount
		near_ok = near_ok and in_frame and markers >= 1 and markers + arrows.VisibleArrowCount == sides.size()
		# Остриё маркера — проекция точки на _markerHeight м над дверью; у верхнего края маркер прижат к полю стрелок
		# (_topMargin и длина маркера), чтобы не лечь на шапку.
		var want := camera.unproject_position(door.global_position + Vector3.UP * float(arrows.get("_markerHeight")))
		var top: float = float(arrows.get("_topMargin")) + float(arrows.get("_arrowLength")) * float(arrows.get("_markerScale"))
		want.y = maxf(want.y, top)
		var nearest := 1e9
		for m in arrows.MarkerPoints:
			nearest = minf(nearest, m.distance_to(want))
		near_ok = near_ok and nearest < 1.0
		near_info.append("%d: маркеров %d, стрелок %d, в кадре %s, до маркера %.1f px" % [side, markers, arrows.VisibleArrowCount, in_frame, nearest])
	ok(near_ok, "дверь в кадре — маркер над ней, не стрелка: %s" % [near_info])

	var enemy_arrows: Control = hud.EnemyArrows
	ok(arrows != enemy_arrows and arrows.ArrowColor != enemy_arrows.ArrowColor and arrows.ShapeId == 1 and enemy_arrows.ShapeId == 0,
		"стрелки выходов отличаются от стрелок врагов: цвет %s против %s, форма %d против %d"
		% [arrows.ArrowColor, enemy_arrows.ArrowColor, arrows.ShapeId, enemy_arrows.ShapeId])
	ok(enemy_arrows.VisibleArrowCount == 0, "в перерыве стрелок на врагов нет")

# Подсказка дверей и шапка внутри холста при 1152×648 и 1152×864, снимки.
func check_doors_fit() -> void:
	await place_hero(FAR_FROM[1])
	var fit := true
	var info := []
	for big in [false, true]:
		await set_canvas(big)
		var hint: Control = hud.get_node("%DoorsHint")
		var parts: Array[Control] = [hint, hud.get_node("%WaveCounter"), label("%WaveLabel"), label("%RecordLabel")]
		for c in parts:
			fit = fit and inside(c)
		for other in ["%WeaponSlotsBar", "%AbilitySlotsBar"]:
			fit = fit and not hint.get_global_rect().intersects(hud.get_node(other).get_global_rect())
		info.append("%s: подсказка %s" % [canvas_name(), hint.get_global_rect()])
		await shot("doors_open_" + canvas_name())
	await set_canvas(false)
	ok(fit, "подсказка «Двери открыты» и шапка внутри холста, не на строках оружия и способностей: %s" % [info])

# Затемнение по сигналу с длительностью: сценарий сам просит, как поток линии захода.
func check_fade_tween() -> void:
	var fade: ColorRect = hud.Fade
	flow.emit_signal("FadeRequested", true, 0.5)
	await pframes(15)
	var mid: float = fade.Alpha
	ok(mid > 0.2 and mid < 0.8 and fade.visible and fade.IsFading, "за 0,25 с из 0,5 — полутьма: %.2f" % mid)
	ok(fade.mouse_filter == Control.MOUSE_FILTER_IGNORE, "затемнение щелчков не ловит")
	paused = true
	await pframes(30)
	ok(absf(fade.Alpha - mid) < 1e-4, "на паузе дерева затемнение стоит: %.3f → %.3f" % [mid, fade.Alpha])
	await shot("fade_mid")
	paused = false
	await pframes(30)
	ok(is_equal_approx(fade.Alpha, 1.0) and fade.visible and not fade.IsFading, "после паузы дошло до чёрного: %.2f" % fade.Alpha)

	# Меню паузы — свой слой над HUD: открывается поверх чёрного экрана, затемнение под ним не меняется.
	ok(pm.Open() and pm.IsOpen and paused and pm.layer > hud.layer and is_equal_approx(fade.Alpha, 1.0),
		"меню паузы поверх затемнения: слой %d над HUD %d" % [pm.layer, hud.layer])
	await shot("pause_over_fade")
	pm.Close()
	await pframes(2)

	flow.emit_signal("FadeRequested", false, 0.5)
	await pframes(15)
	var back: float = fade.Alpha
	await pframes(30)
	ok(back > 0.2 and back < 0.8 and is_equal_approx(fade.Alpha, 0.0) and not fade.visible,
		"снятие за 0,5 с: на середине %.2f, в конце %.2f, слой скрыт" % [back, fade.Alpha])

	flow.emit_signal("FadeRequested", true, 0.5)
	await pframes(10)
	flow.emit_signal("FadeRequested", false, 0.0)
	var at_once: float = fade.Alpha
	await pframes(40)
	ok(at_once == 0.0 and fade.Alpha == 0.0 and not fade.visible, "запрос за 0 с прерывает плавный: сразу %.2f, потом %.2f" % [at_once, fade.Alpha])

func check_outcome_fit() -> void:
	var fit := true
	var info := []
	for big in [false, true]:
		await set_canvas(big)
		var content: Control = hud.get_node("%OutcomePanel/Center/Content")
		fit = fit and inside(content) and inside(label("%NewRecordLabel"))
		info.append("%s: %s" % [canvas_name(), content.get_global_rect()])
		await shot("outcome_new_record_" + canvas_name())
	await set_canvas(false)
	ok(fit, "панель исхода с пометкой рекорда внутри холста: %s" % [info])

# ---------- Сценарий ----------

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	shots_dir = checks_tmp("rooms_hud/shots")
	await set_canvas(false)
	session = root.get_node("Session")
	var tmp := OS.get_environment("CHECKS_TMP")
	if tmp != "":
		session.SavePath = tmp.path_join("rooms_hud_save.json")
	ok(session.TrySelectRun(LEVEL, 1), "Session: выбран уровень %s" % LEVEL)
	change_scene_to_file(SCENE)
	await frames(6)
	bind_scene()
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	hud.SetupRecord(RECORD_BEFORE)
	flow.ExitsOpened.connect(on_exits_opened)
	flow.RoomLeaving.connect(on_leaving)
	flow.RoomEntered.connect(on_entered)

	print("== Шапка до волны 1 и в бою")
	ok(rc.IsEndless and flow.IsSetUp and rc.State == 2 and rc.IsChoosingAbility, "бесконечный заход, перед волной 1 выбор")
	ok(hud.get_node("%WaveCounter").visible and label("%WaveLabel").visible and label("%WaveLabel").text == "Комната 1",
		"до волны 1 уже видна «%s»" % label("%WaveLabel").text)
	ok(label("%RecordLabel").visible and label("%RecordLabel").text == "Рекорд: %d" % RECORD_BEFORE and not label("%TierLabel").visible,
		"рядом «%s», ступени нет" % label("%RecordLabel").text)
	ok(not hud.DoorsHintVisible and hud.ExitArrows.VisibleArrowCount == 0 and hud.Fade.Alpha == 0.0 and not hud.Fade.visible,
		"ни подсказки дверей, ни стрелок выходов, ни затемнения")
	await finish_choices()
	await wait_until(func(): return rc.State == 1 and rc.EnemiesTotal > 0, 30)
	await pframes(2)
	ok(rc.State == 1 and label("%WaveLabel").text == "Комната 1" and label("%EnemiesLabel").visible and label("%EnemiesLabel").text == enemies_text(),
		"в бою: «%s», «%s»" % [label("%WaveLabel").text, label("%EnemiesLabel").text])
	var before: int = rc.EnemiesRemaining
	await wait_until(func(): return alive_enemies().size() > 0, 600)
	alive_enemies()[0].get_node("HealthComponent").TakeDamage(1000000.0)
	await wait_until(func(): return rc.EnemiesRemaining < before, 30)
	await pframes(2)
	ok(rc.EnemiesRemaining == before - 1 and label("%EnemiesLabel").text == enemies_text(), "убит один: «%s»" % label("%EnemiesLabel").text)
	ok(not hud.DoorsHintVisible and hud.ExitArrows.VisibleArrowCount == 0, "в бою подсказки дверей и стрелок выходов нет")
	await pframes(20)
	await shot("room_battle")

	print("== Комната 1 зачищена: двери открыты")
	await clear_room()
	await pframes(2)
	ok(rc.State == 2 and rc.IsChoosingAbility and exits_opened == 0 and not hud.DoorsHintVisible and hud.ExitArrows.VisibleArrowCount == 0,
		"до выбора способности дверей нет и подсказки нет")
	ok(label("%RecordLabel").text == "Рекорд: 1" and label("%WaveLabel").text == "Комната 1" and not label("%EnemiesLabel").visible,
		"после зачистки: «%s», «%s», без счётчика врагов" % [label("%WaveLabel").text, label("%RecordLabel").text])
	await finish_choices()
	await wait_until(func(): return exits_opened == 1, 30)
	await pframes(2)
	ok(exits_opened == 1 and hud.DoorsHintVisible and label("%DoorsHint").text == "Двери открыты", "по ExitsOpened — «%s»" % label("%DoorsHint").text)
	await check_exit_arrows()
	await check_doors_fit()

	print("== Переход 1 → 2")
	var side1: int = open_sides()[0]
	await place_hero(zone_point(side1))
	await wait_until(func(): return flow.Depth == 2 and rc.State == 1, 120)
	ok(at_leaving.get("alpha", -1.0) == 1.0 and at_leaving.fade_visible and not at_leaving.hint and at_leaving.arrows == 0,
		"к RoomLeaving экран чёрный, подсказки и стрелок нет: %s" % [at_leaving])
	ok(at_entered.get("depth", 0) == 2 and at_entered.label == "Комната 2" and at_entered.counter and not at_entered.enemies and at_entered.alpha == 1.0,
		"к RoomEntered — «%s» под затемнением, без счётчика врагов" % at_entered.get("label", ""))
	# Поток снимает затемнение за FadeInSeconds уже в бою (линия захода, 14.C): ждём его конца.
	await wait_until(func(): return hud.Fade.Alpha == 0.0 and not hud.Fade.IsFading, int(flow.FadeInSeconds * 60.0) + 10)
	ok(rc.State == 1 and hud.Fade.Alpha == 0.0 and not hud.Fade.visible and label("%WaveLabel").text == "Комната 2" and label("%EnemiesLabel").text == enemies_text(),
		"волна 2: затемнение снято, «%s», «%s»" % [label("%WaveLabel").text, label("%EnemiesLabel").text])
	ok(not hud.DoorsHintVisible and hud.ExitArrows.VisibleArrowCount + hud.ExitArrows.VisibleMarkerCount == 0, "в новой комнате подсказки и стрелок выходов нет")

	print("== Затемнение с длительностью")
	await check_fade_tween()

	print("== Переход 2 → 3: смерть героя в кадре смены")
	await clear_room()
	await finish_choices()
	await wait_until(func(): return exits_opened == 2, 30)
	await pframes(2)
	ok(hud.DoorsHintVisible and label("%RecordLabel").text == "Рекорд: 2", "комната 2 зачищена: рекорд растёт вместе с пройденным — «%s»" % label("%RecordLabel").text)
	kill_on_enter = true
	await place_hero(zone_point(open_sides()[0]))
	await wait_until(func(): return rc.State == 4, 120)
	await pframes(2)
	var outcome: Control = hud.get_node("%OutcomePanel")
	var fade: ColorRect = hud.Fade
	ok(rc.State == 4 and flow.Depth == 3 and outcome.visible and label("%DefeatTitle").visible, "заход кончен в кадре смены: панель «Поражение»")
	ok(fade.Alpha == 0.0 and not fade.visible and not hud.DoorsHintVisible and hud.ExitArrows.VisibleArrowCount + hud.ExitArrows.VisibleMarkerCount == 0,
		"экран не чёрный, подсказки и стрелок выходов нет")
	ok(label("%OutcomeWaveLabel").text == "Пройдено комнат: 2, рекорд: 2" and label("%NewRecordLabel").visible,
		"исход: «%s», «Новый рекорд!» при 2 > %d" % [label("%OutcomeWaveLabel").text, RECORD_BEFORE])
	await check_outcome_fit()
	hud.SetupRecord(2)
	ok(label("%OutcomeWaveLabel").text == "Пройдено комнат: 2, рекорд: 2" and not label("%NewRecordLabel").visible,
		"рекорд до захода 2: «%s», пометки нет (равенство — не новый)" % label("%OutcomeWaveLabel").text)
	hud.SetupRecord(5)
	ok(label("%OutcomeWaveLabel").text == "Пройдено комнат: 2, рекорд: 5" and not label("%NewRecordLabel").visible,
		"рекорд до захода 5: «%s», пометки нет" % label("%OutcomeWaveLabel").text)
	hud.SetupRecord(RECORD_BEFORE)
	ok(label("%NewRecordLabel").visible, "рекорд до захода снова %d: пометка вернулась" % RECORD_BEFORE)
	flow.emit_signal("FadeRequested", true, 0.0)
	await pframes(2)
	ok(fade.Alpha == 0.0 and not fade.visible, "под панелью исхода экран не затемняется")
	ok(fade.get_index() < outcome.get_index() and fade.get_index() < hud.get_node("%HealthBar").get_index()
		and fade.get_index() > hud.get_node("%EnemyHealthBars").get_index(),
		"порядок HUD: полоски врагов %d < затемнение %d < здоровье %d … исход %d"
		% [hud.get_node("%EnemyHealthBars").get_index(), fade.get_index(), hud.get_node("%HealthBar").get_index(), outcome.get_index()])

	print("== Перезапуск и выход посреди затемнения")
	hud.get_node("%RestartButton").pressed.emit()
	await frames(8)
	bind_scene()
	ok(is_instance_valid(hud) and hud.Fade.Alpha == 0.0 and not hud.Fade.visible and label("%WaveLabel").text == "Комната 1"
		and not hud.get_node("%OutcomePanel").visible, "после «Начать заново»: новый HUD без затемнения, «%s»" % label("%WaveLabel").text)
	flow.emit_signal("FadeRequested", true, 0.5)
	await pframes(10)
	var old_hud := hud
	ok(hud.Fade.IsFading and pm.Open(), "посреди затемнения открыта пауза")
	pm.get_node("Root/Center/Panel/Buttons/MainMenu").pressed.emit()
	await pframes(2)
	if pm.IsConfirmVisible:
		pm.get_node("Root/Confirm/Panel/Box/Buttons/Confirm").pressed.emit()
	await pframes(8)
	ok(current_scene.name == "MainMenu" and not paused and not is_instance_valid(old_hud), "выход в главное меню: HUD освобождён, пауза снята")

	print("== Арена не изменилась")
	ok(session.TrySelectRun(ARENA_LEVEL, 1), "Session: выбран уровень %s" % ARENA_LEVEL)
	change_scene_to_file(SCENE)
	await frames(6)
	bind_scene()
	ok(not rc.IsEndless and not flow.IsSetUp, "заход на арене, поток комнат не настроен")
	await finish_choices()
	await pframes(2)
	ok(hud.get_node("%IntermissionPanel").visible and label("%TierLabel").visible and not label("%RecordLabel").visible,
		"перед волной 1 — «Дальше», ступень «%s», рекорда нет" % label("%TierLabel").text)
	rc.StartNextWave()
	await wait_until(func(): return rc.State == 1, 30)
	await pframes(2)
	ok(label("%WaveLabel").text == "Волна 1 / %d" % rc.TotalWaves and label("%TierLabel").visible and not label("%RecordLabel").visible,
		"в бою «%s», ступень видна, рекорда нет" % label("%WaveLabel").text)
	ok(not hud.DoorsHintVisible and hud.ExitArrows.VisibleArrowCount + hud.ExitArrows.VisibleMarkerCount == 0 and hud.Fade.Alpha == 0.0,
		"ни подсказки дверей, ни стрелок выходов, ни затемнения")
	hero.Health.TakeDamage(10000000.0)
	await wait_until(func(): return rc.State == 4, 60)
	await pframes(2)
	ok(hud.get_node("%OutcomePanel").visible and label("%OutcomeWaveLabel").text == "Волна 1 из %d" % rc.TotalWaves and not label("%NewRecordLabel").visible,
		"исход на арене: «%s», без пометки рекорда" % label("%OutcomeWaveLabel").text)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
