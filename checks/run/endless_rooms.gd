extends SceneTree

# Шаг 14, сквозной каркас: бесконечный режим на комнате-заглушке в главной сцене, три комнаты подряд и смерть героя.
# Уровень endless_stub (набор только из room_stub, правила endless_rules) выбирается через Session.TrySelectRun.
#   1. Старт: IsEndless, TotalWaves == 0, волну начинает поток комнат; внешний StartNextWave() не работает,
#      волну 1 после выбора применяемой начинает поток; HUD: «Комната 1», без «Дальше» и без ступени.
#   2. Q/E: при заблокированном вводе героя способность не применяется, после снятия — применяется.
#   3. Комната 1 → 2: в бою все двери закрыты, после зачистки до выбора способности тоже; герой стоит в зоне выхода
#      при открытии — уходит сам. Вход новой комнаты напротив выхода, герой на точке входа, смена — в одном кадре
#      физики, камера над героем в этом же кадре, ввод заблокирован на переходе и снят к началу волны, волна — только
#      после роста итерации навигационной карты.
#   4. Враги второй комнаты доходят до героя (навигация новой комнаты работает), множители растут с глубиной.
#   5. Комната 2 → 3: герой входит в зону после открытия; лежащие золото и предметы подобраны при выходе.
#   6. Комната 3 → 4: герой гибнет в кадре смены (обработчик RoomEntered, до роста итерации карты). Заход кончен
#      (RunLost, панель исхода с числом комнат и рекордом, рекорд в профиле), переход сброшен и затемнение снято,
#      блокировка ввода осталась, ни волны новой комнаты, ни переходов, ни ошибки «волна не началась»; RunWon не
#      приходит ни разу. Звук зачистки (запрос wave_cleared к Sound) — на каждой комнате.
# Число проверок не зависит от случая (стороны выходов, состав комнат).
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/run/endless_rooms.gd"

const SCENE := "res://app/main.tscn"
const LEVEL := "endless_stub"
const COIN := 1
const ITEM := 5
const OPPOSITE := {1: 3, 2: 4, 3: 1, 4: 2}
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}

var failures := 0
var checks := 0

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var hud: Node
var loot: Node
var camera: Camera3D
var session: Node
var probe: RefCounted

# Что видели обработчики сигналов.
var run_won := 0
var run_lost := 0
var exits_opened := 0
var leaving := []        # [{side, frame, iteration, locked, transitioning}]
var entered := []        # [{depth, entry, frame, camera_offset, locked}]
var waves := []          # [{wave, iteration, locked, transitioning}]
var actives_used := 0
var cleared_sounds := 0  # запросы wave_cleared к Sound (Played + Dropped)
var fades := []         # toBlack каждого FadeRequested
var kill_on_enter := false
var items_picked := 0
var camera_offset := Vector3.ZERO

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

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)

func nav_iteration() -> int:
	return NavigationServer3D.map_get_iteration_id(hero.get_world_3d().navigation_map)

# ---------- Обработчики ----------

func on_won() -> void:
	run_won += 1

func on_lost() -> void:
	run_lost += 1

func on_exits_opened() -> void:
	exits_opened += 1

func on_leaving(side: int) -> void:
	leaving.append({"side": side, "frame": Engine.get_physics_frames(), "iteration": nav_iteration(),
		"locked": hero.IsInputLocked, "transitioning": flow.IsTransitioning})

func on_entered(depth: int, entry: int) -> void:
	entered.append({"depth": depth, "entry": entry, "frame": Engine.get_physics_frames(),
		"camera_offset": camera.global_position - hero.global_position, "locked": hero.IsInputLocked,
		"hero_at_entry": flat(hero.global_position).distance_to(flat(flow.CurrentRoom.GetEntryPoint(entry).global_position))})
	# Смерть в кадре смены: между переносом героя и ростом итерации карты.
	if kill_on_enter:
		hero.Health.TakeDamage(10000000.0)

func on_wave_started(wave: int, total: int) -> void:
	waves.append({"wave": wave, "total": total, "iteration": nav_iteration(), "locked": hero.IsInputLocked,
		"transitioning": flow.IsTransitioning})

func on_active_used(slot: int, id: String) -> void:
	actives_used += 1

func on_sound(id: StringName) -> void:
	if String(id) == "wave_cleared":
		cleared_sounds += 1

func on_fade(to_black: bool, seconds: float) -> void:
	fades.append(to_black)

func on_item_picked(name: String, rarity: int, named: bool, icon: Texture2D) -> void:
	items_picked += 1

# ---------- Помощники ----------

func alive_enemies() -> Array:
	var res := []
	for e in sc.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

# Бот выбора: без «Запаса здоровья» (пересчёт максимума снимает бессмертие) и «Дополнительной жизни» (перехватывает
# смерть); из применяемых — не лечение (у него «нельзя» при полном здоровье).
func bot_pick() -> String:
	for a in rc.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life" and a.Id != "heal":
			return a.Id
	return rc.CurrentChoice[0].Id

func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(bot_pick())
		await frames(1)

func clear_room() -> int:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive_enemies():
			e.get_node("HealthComponent").TakeDamage(1000000.0)
		await physics_frame
		guard += 1
	return guard

func doors_open() -> int:
	var n := 0
	for side in [1, 2, 3, 4]:
		if flow.CurrentRoom.GetDoor(side).StateId == 2:
			n += 1
	return n

# Точка в зоне двери: в метре от стены внутрь, напротив середины проёма.
func zone_point(side: int) -> Vector3:
	var door: Node3D = flow.CurrentRoom.GetDoor(side)
	return flat(door.global_position) + INWARD[side] * 1.0

func floor_loot() -> int:
	var n := 0
	for p in sc.get_node("Pickups").get_children():
		if is_instance_valid(p) and not p.is_queued_for_deletion() and (p.Kind == COIN or p.Kind == ITEM):
			n += 1
	return n

func press_ability_1() -> void:
	for pressed in [true, false]:
		var ev := InputEventAction.new()
		ev.action = "ability_1"
		ev.pressed = pressed
		Input.parse_input_event(ev)
		await process_frame

# Проверки перехода в комнату depth (номер новой) после выхода через сторону side.
func check_transition(depth: int, side: int, old_room) -> void:
	var l: Dictionary = leaving[depth - 2]
	var e: Dictionary = entered[depth - 2]
	ok(l.side == side and e.depth == depth and flow.Depth == depth, "комната %d: вышли через %d, Depth %d" % [depth, l.side, flow.Depth])
	ok(e.entry == OPPOSITE[side] and flow.CurrentRoom.Entry == OPPOSITE[side], "  вход %d напротив выхода %d" % [e.entry, side])
	ok(e.frame == l.frame, "  смена в одном кадре физики (уход %d, вход %d)" % [l.frame, e.frame])
	ok(e.hero_at_entry < 0.05, "  герой на точке входа новой комнаты (%.3f м)" % e.hero_at_entry)
	ok(e.camera_offset.distance_to(camera_offset) < 0.01, "  камера над героем в кадре смены: смещение %s, покоя %s" % [e.camera_offset, camera_offset])
	ok(l.locked and l.transitioning and e.locked, "  ввод героя заблокирован на переходе")
	var w: Dictionary = waves[depth - 1]
	ok(w.wave == depth and not w.locked and not w.transitioning, "  к началу волны %d ввод снят, переход кончился" % w.wave)
	ok(w.iteration > l.iteration, "  волна после роста итерации карты: %d → %d" % [l.iteration, w.iteration])
	var stage: Node3D = sc.get_node("Stage")
	ok(stage.get_child_count() == 1 and stage.get_child(0) == flow.CurrentRoom and not is_instance_valid(old_room),
		"  под Stage одна новая комната, старая освобождена")
	ok(rc.State == 1 and rc.CurrentWave == depth and hud.get_node("%WaveLabel").text == "Комната %d" % depth,
		"  волна %d идёт, HUD: %s" % [rc.CurrentWave, hud.get_node("%WaveLabel").text])
	ok(doors_open() == 0, "  в бою все двери закрыты")

# ---------- Сценарий ----------

func run() -> void:
	root.size = Vector2i(1152, 648)
	session = root.get_node("Session")
	probe = load("res://app/probes/EndlessProbe.cs").new()
	var tmp := OS.get_environment("CHECKS_TMP")
	if tmp != "":
		session.SavePath = tmp.path_join("endless_rooms_save.json")
	ok(session.TrySelectRun(LEVEL, 1), "Session: выбран уровень %s" % LEVEL)
	change_scene_to_file(SCENE)
	await frames(6)
	sc = current_scene
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	hud = sc.get_node("HudRoot")
	loot = sc.get_node("LootController")
	camera = sc.get_node("FollowCamera")
	# Смещение камеры покоя от героя — из её настроек, как в checks/player/camera_snap.gd.
	var pitch := deg_to_rad(float(camera.get("_pitchDegrees")))
	camera_offset = Vector3(0, sin(pitch), cos(pitch)) * float(camera.get("_distance"))
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	rc.RunWon.connect(on_won)
	rc.RunLost.connect(on_lost)
	rc.WaveStarted.connect(on_wave_started)
	flow.ExitsOpened.connect(on_exits_opened)
	flow.RoomLeaving.connect(on_leaving)
	flow.RoomEntered.connect(on_entered)
	rc.Abilities.ActiveUsed.connect(on_active_used)
	loot.ItemPicked.connect(on_item_picked)
	flow.FadeRequested.connect(on_fade)
	var snd: Node = root.get_node("Sound")
	snd.Played.connect(on_sound)
	snd.Dropped.connect(on_sound)

	print("== Старт")
	ok(rc.Level.Id == LEVEL and rc.IsEndless and rc.TotalWaves == 0 and rc.WavesStartedByRoomFlow,
		"бесконечный уровень: IsEndless, TotalWaves %d, волну начинает поток" % rc.TotalWaves)
	ok(flow.IsSetUp and flow.Depth == 1 and flow.RoomsCleared == 0 and not flow.IsTransitioning, "поток: комната 1, зачищено 0")
	var stage: Node3D = sc.get_node("Stage")
	var room1: Node = flow.CurrentRoom
	ok(stage.get_child_count() == 1 and stage.get_child(0) == room1 and room1.Entry == 3, "под Stage первая комната, вход с юга")
	ok(flat(hero.global_position).distance_to(flat(room1.GetEntryPoint(3).global_position)) < 0.05, "герой на южной точке входа")
	ok(room1.Exits.size() >= 1 and room1.Exits.size() <= 3 and not room1.Exits.has(3), "выходов 1–3, на юг нет: %s" % [room1.Exits])
	ok(rc.State == 2 and rc.CurrentWave == 0 and rc.IsChoosingAbility, "перед волной 1 — выбор применяемой")
	rc.StartNextWave()
	await frames(2)
	ok(rc.State == 2 and rc.CurrentWave == 0, "внешний StartNextWave() при потоке комнат не начинает волну")
	await finish_choices()
	await wait_until(func(): return rc.State == 1, 10)
	ok(rc.State == 1 and rc.CurrentWave == 1 and waves.size() == 1 and waves[0].total == 0, "волну 1 начал поток после выбора")
	ok(hud.get_node("%WaveLabel").text == "Комната 1" and not hud.get_node("%IntermissionPanel").visible and not hud.get_node("%TierLabel").visible,
		"HUD: «%s», без «Дальше» и без ступени" % hud.get_node("%WaveLabel").text)
	ok(doors_open() == 0 and flow.OpenExits.is_empty(), "в бою все двери закрыты")
	var mult1: float = rc.EnemyHealthMultiplier

	print("== Q/E при заблокированном вводе")
	await frames(30)
	hero.SetInputLocked(true)
	await press_ability_1()
	await frames(2)
	ok(actives_used == 0, "ввод заблокирован: Q не применил способность (%d)" % actives_used)
	hero.SetInputLocked(false)
	await press_ability_1()
	await frames(2)
	ok(actives_used == 1, "ввод снят: Q применил способность (%d)" % actives_used)

	print("== Комната 1 → 2: герой в зоне выхода при открытии")
	var guard := await clear_room()
	ok(rc.State == 2 and rc.CurrentWave == 1 and flow.RoomsCleared == 1, "комната 1 зачищена (кадров %d)" % guard)
	ok(probe.EndlessBest(session) == 1, "рекорд в профиле на зачистке: %d" % probe.EndlessBest(session))
	ok(rc.IsChoosingAbility and doors_open() == 0 and exits_opened == 0, "до выбора способности двери закрыты")
	var side1: int = room1.Exits[0]
	hero.global_position = zone_point(side1)
	await frames(5)
	ok(flow.Depth == 1 and doors_open() == 0, "герой у закрытой двери: перехода нет")
	await finish_choices()
	var moved := await wait_until(func(): return flow.Depth == 2 and rc.State == 1, 120)
	ok(moved and exits_opened == 1, "выходы открылись, герой ушёл сам (ExitsOpened %d)" % exits_opened)
	await check_transition(2, side1, room1)
	var mult2: float = rc.EnemyHealthMultiplier
	var spawner: Node = rc.get_node("WaveSpawner")
	ok(mult2 > mult1 and is_equal_approx(spawner.EnemyHealthMultiplier, mult2) and is_equal_approx(spawner.EnemyDamageMultiplier, rc.EnemyDamageMultiplier),
		"множитель здоровья растёт с глубиной: %s → %s, спаунер получил" % [mult1, mult2])

	print("== Враги второй комнаты доходят до героя")
	var hp: float = hero.Health.Current
	var hit := await wait_until(func(): return hero.Health.Current < hp, 1800)
	var near := 99.0
	for e in alive_enemies():
		near = minf(near, flat(e.global_position).distance_to(flat(hero.global_position)))
	ok(hit and near < 3.0, "враги дошли и ударили (ближайший в %.1f м)" % near)

	print("== Комната 2 → 3: вход после открытия, подбор добычи")
	var room2: Node = flow.CurrentRoom
	await clear_room()
	await finish_choices()
	await wait_until(func(): return exits_opened == 2, 30)
	ok(exits_opened == 2 and doors_open() == room2.Exits.size() and flow.OpenExits.size() == room2.Exits.size(),
		"после зачистки и выбора открыты все выходы: %d" % doors_open())
	# Добыча лежит в дальнем углу: выпавшее в бою или подброшенное (элита, пока не выпадет монета или предмет).
	for i in 10:
		if floor_loot() > 0:
			break
		loot.DropFor("elite_warrior", Vector3(-12, 0, 9 - i))
		await frames(3)
	var gold_before: int = loot.GoldCollected
	var items_before := items_picked
	var lying := floor_loot()
	var side2: int = room2.Exits[0]
	await frames(10)
	hero.global_position = zone_point(side2)
	moved = await wait_until(func(): return flow.Depth == 3 and rc.State == 1, 120)
	ok(moved, "герой вошёл в открытую дверь: комната 3")
	await frames(3)
	ok(lying > 0 and loot.GoldCollected + items_picked > gold_before + items_before and floor_loot() == 0,
		"лежавшая добыча подобрана при выходе: лежало %d, золото %d → %d, предметов %d → %d" % [lying, gold_before, loot.GoldCollected, items_before, items_picked])
	await check_transition(3, side2, room2)
	ok(rc.EnemyHealthMultiplier > mult2, "множитель растёт дальше: %s → %s" % [mult2, rc.EnemyHealthMultiplier])

	print("== Комната 3 → 4: смерть героя в кадре смены")
	var room3: Node = flow.CurrentRoom
	await clear_room()
	await finish_choices()
	await wait_until(func(): return exits_opened == 3, 30)
	ok(exits_opened == 3 and flow.RoomsCleared == 3, "комната 3 зачищена, выходы открыты")
	ok(cleared_sounds == 3, "звук зачистки на каждой комнате (запросов wave_cleared: %d)" % cleared_sounds)
	var side3: int = room3.Exits[0]
	var waves_before := waves.size()
	kill_on_enter = true
	hero.global_position = zone_point(side3)
	await wait_until(func(): return rc.State == 4, 120)
	ok(rc.State == 4 and run_lost == 1 and hero.IsDead and flow.Depth == 4 and entered.size() == 3,
		"смерть в обработчике RoomEntered кончает заход: State %d, Depth %d" % [rc.State, flow.Depth])
	ok(not flow.IsTransitioning and fades.size() > 0 and fades[fades.size() - 1] == false,
		"переход сброшен, затемнение снято: %s" % [fades.slice(-2)])
	ok(hero.IsInputLocked, "блокировка ввода мёртвого героя осталась")
	var outcome: Control = hud.get_node("%OutcomePanel")
	var outcome_text: String = hud.get_node("%OutcomeWaveLabel").text
	ok(outcome.visible and hud.get_node("%DefeatTitle").visible and outcome_text == "Пройдено комнат: 3, рекорд: 3",
		"панель исхода: %s" % outcome_text)
	ok(flow.RoomsCleared == 3 and probe.EndlessBest(session) == 3, "пройдено 3 комнаты, рекорд в профиле %d" % probe.EndlessBest(session))
	await frames(180)
	ok(waves.size() == waves_before and leaving.size() == 3 and flow.Depth == 4 and rc.State == 4,
		"после смерти нет ни волны новой комнаты, ни нового перехода (волн %d, уходов %d)" % [waves.size(), leaving.size()])
	ok(cleared_sounds == 3, "после смерти звуков зачистки не прибавилось: %d" % cleared_sounds)
	ok(run_won == 0, "RunWon не пришёл ни разу")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
