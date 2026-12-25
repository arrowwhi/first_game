extends SceneTree

# Звуки комнат бесконечного режима (шаг 14, линия 14.E1): слушатель боя RunSounds и музыка Main.
#   - выходы открылись → doors_open через RunSounds._exitsOpenedSoundDelay (0,6 с), а не в кадре открытия: с выбором
#     способности — после ability_chosen, без выбора (пул исчерпан) — после wave_cleared, которые идут в кадре открытия;
#   - шаг в открытую дверь (FadeRequested в черноту) → room_transition в том же кадре;
#   - новая комната (RoomEntered) → doors_close в том же кадре, через время затемнения после room_transition;
#   - звук дверей, который ещё не прозвучал, снимается шагом в дверь и поражением;
#   - музыка: босс → music_boss, после комнаты босса трек босса доигрывает зачистку, вход в следующую комнату
#     возвращает music_battle; поражение — music_menu.
# Уровень endless_stub_boss (период босса 2) с набором из одной способности с одним взятием: выбор есть только после
# комнаты 1, дальше выходы открываются в кадре зачистки. Как в run/endless_flow, сценарий создаёт main.tscn сам.
# Считает сигналы Sound.Played / Sound.Dropped: «запрос» = Played + Dropped (пределы MinInterval считаются по часам,
# а кадры --fixed-fps без окна идут быстрее, поэтому отброшенный пределом запрос тоже засчитывается).
# Задержки меряются кадрами физики (--fixed-fps 60: кадр — 1/60 с). Число проверок от случая не зависит.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/audio/room_sounds.gd"

const SCENE := "res://app/main.tscn"
const LEVEL_BOSS := "res://data/levels/endless/endless_stub_boss.tres"
const CRIT := "res://data/abilities/crit_chance.tres"
const INWARD := {1: Vector3(0, 0, 1), 2: Vector3(-1, 0, 0), 3: Vector3(0, 0, -1), 4: Vector3(1, 0, 0)}
const ROOM_IDS := ["doors_open", "doors_close", "room_transition"]
# Задержка звука дверей в кадрах (0,6 с при 60 кадрах) и допуск на округление отсчёта.
const DOORS_DELAY_FRAMES := 36
const DOORS_TOLERANCE := 2

var checks := 0
var failures := 0

var sc: Node
var rc: Node
var flow: Node
var hero: CharacterBody3D
var snd: Node

# Журнал запросов звука: [{id, frame, played}] в порядке прихода.
var requests := []
var opened_frames := []
var fade_frames := []      # кадры FadeRequested(true)
var entered_frames := []
var cleared_frames := {}   # волна → кадр WaveCleared
var wave_enemies := []

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func frame() -> int:
	return Engine.get_physics_frames()

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

# ---------- Журнал ----------

func on_played(id: StringName) -> void: requests.append({"id": String(id), "frame": frame(), "played": true})
func on_dropped(id: StringName) -> void: requests.append({"id": String(id), "frame": frame(), "played": false})
func on_exits_opened() -> void: opened_frames.append(frame())
func on_fade(to_black: bool, _seconds: float) -> void:
	if to_black:
		fade_frames.append(frame())
func on_entered(_depth: int, _entry: int) -> void: entered_frames.append(frame())
func on_wave_cleared(wave: int, _total: int) -> void: cleared_frames[wave] = frame()
# Враги волны и призванные — в один список: зачистка убивает всех.
func on_spawned(enemy) -> void: wave_enemies.append(enemy)

func mark() -> int:
	return requests.size()

# Запросы id с отметки m: кадры прихода.
func frames_of(m: int, id: String) -> Array:
	var res := []
	for r in requests.slice(m):
		if r.id == id:
			res.append(r.frame)
	return res

func ids_since(m: int) -> String:
	var res := []
	for r in requests.slice(m):
		res.append("%s@%d%s" % [r.id, r.frame, "" if r.played else "(drop)"])
	return str(res)

# ---------- Помощники захода ----------

func alive(list: Array) -> Array:
	var res := []
	for e in list:
		if is_instance_valid(e) and not e.IsDead:
			res.append(e)
	return res

func clear_room() -> void:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive(wave_enemies):
			e.Health.TakeDamage(10000000.0)
		await physics_frame
		guard += 1

func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)

func door_point(side: int, inward: float) -> Vector3:
	var door: Node3D = flow.CurrentRoom.GetDoor(side)
	return Vector3(door.global_position.x, 0, door.global_position.z) + INWARD[side] * inward

# Герой входит в первый выход открытой комнаты; ждём начала волны новой комнаты.
func go_next() -> bool:
	var depth: int = flow.Depth
	await wait_until(func(): return flow.OpenExits.size() > 0, 60)
	hero.global_position = door_point(flow.CurrentRoom.Exits[0], 1.0)
	return await wait_until(func(): return flow.Depth == depth + 1 and rc.State == 1 and not flow.IsTransitioning, 240)

# Звук дверей пришёл один раз, через задержку после кадра открытия выходов.
func check_doors_delay(m: int, opened: int, what: String) -> void:
	var got: Array = frames_of(m, "doors_open")
	var delay: int = (got[0] - opened) if got.size() == 1 else -1
	ok(got.size() == 1 and absi(delay - DOORS_DELAY_FRAMES) <= DOORS_TOLERANCE,
		"%s: один doors_open через %d кадров (%.3f с) после открытия выходов (%s)" % [what, delay, delay / 60.0, ids_since(m)])

# ---------- Сценарий ----------

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	root.size = Vector2i(1152, 648)
	var session: Node = root.get_node("Session")
	var tmp := OS.get_environment("CHECKS_TMP")
	if tmp != "":
		session.SavePath = tmp.path_join("room_sounds_save.json")
	snd = root.get_node("Sound")
	snd.Played.connect(on_played)
	snd.Dropped.connect(on_dropped)

	# Набор из одной обычной способности с одним взятием: выбор после комнаты 1, дальше пул исчерпан.
	var crit = load(CRIT).duplicate()
	crit.MaxTakes = 1
	var pool = load("res://features/abilities/AbilityPoolDef.cs").new()
	pool.Id = "room_sounds_pool"
	pool.Abilities.append(crit)
	sc = load(SCENE).instantiate()
	sc.set("_defaultLevel", load(LEVEL_BOSS))
	sc.set("_endlessSeed", 4242)
	sc.get_node("Run/Abilities").set("_pool", pool)
	var m0 := mark()
	root.add_child(sc)
	current_scene = sc
	await frames(6)
	rc = sc.get_node("Run")
	flow = rc.get_node("RoomFlow")
	hero = sc.get_node("Hero")
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	rc.WaveCleared.connect(on_wave_cleared)
	rc.EnemySpawned.connect(on_spawned)
	flow.ExitsOpened.connect(on_exits_opened)
	flow.FadeRequested.connect(on_fade)
	flow.RoomEntered.connect(on_entered)
	# Враги волны 1 появились до подписки (StartRun внутри Main._Ready).
	for e in sc.get_node("Enemies").get_children():
		wave_enemies.append(e)

	print("== Начало захода")
	ok(flow.IsSetUp and sc.get_node("RunSounds").IsSetUp and rc.State == 1, "поток комнат и слушатель звука подключены, волна 1 идёт")
	ok(String(snd.CurrentMusic) == "music_battle", "боевой трек (%s)" % snd.CurrentMusic)
	var room_at_start := 0
	for id in ROOM_IDS:
		room_at_start += frames_of(m0, id).size()
	ok(room_at_start == 0, "первая комната ставится без звуков комнат (%s)" % ids_since(m0))

	print("== Комната 1: зачистка, выбор, двери")
	var m := mark()
	await clear_room()
	ok(rc.State == 2 and rc.IsChoosingAbility and opened_frames.is_empty(), "после зачистки — выбор, выходы закрыты")
	await frames(10)
	ok(frames_of(m, "doors_open").is_empty(), "пока идёт выбор, звука дверей нет")
	await finish_choices()
	await frames(DOORS_DELAY_FRAMES + 10)
	ok(opened_frames.size() == 1, "после выбора выходы открыты")
	var chosen := frames_of(m, "ability_chosen")
	var cleared := frames_of(m, "wave_cleared")
	check_doors_delay(m, opened_frames[0] if opened_frames.size() > 0 else -1000, "комната 1")
	var doors := frames_of(m, "doors_open")
	if chosen.size() == 1 and cleared.size() == 1 and doors.size() == 1:
		print("  интервалы: wave_cleared → ability_chosen %d кадров, ability_chosen → doors_open %d кадров (%.3f с)" % [
			chosen[0] - cleared[0], doors[0] - chosen[0], (doors[0] - chosen[0]) / 60.0])
	ok(chosen.size() == 1 and doors.size() == 1 and doors[0] - chosen[0] >= DOORS_DELAY_FRAMES - DOORS_TOLERANCE,
		"doors_open не ложится на ability_chosen")

	print("== Переход в комнату 2")
	m = mark()
	ok(await go_next(), "комната 2, волна %d" % rc.CurrentWave)
	var tr := frames_of(m, "room_transition")
	var dc := frames_of(m, "doors_close")
	ok(tr.size() == 1 and fade_frames.size() == 1 and tr[0] == fade_frames[0],
		"шаг в дверь: один room_transition в кадре затемнения (%s, затемнение %s)" % [ids_since(m), str(fade_frames)])
	ok(dc.size() == 1 and entered_frames.size() == 1 and dc[0] == entered_frames[0],
		"новая комната: один doors_close в кадре RoomEntered (%s, вход %s)" % [ids_since(m), str(entered_frames)])
	if tr.size() == 1 and dc.size() == 1:
		print("  room_transition → doors_close: %d кадров (%.3f с), затемнение %.2f с" % [dc[0] - tr[0], (dc[0] - tr[0]) / 60.0, flow.FadeOutSeconds])
	var ws := frames_of(m, "wave_start")
	if ws.size() == 1 and dc.size() == 1:
		print("  doors_close → wave_start: %d кадров" % (ws[0] - dc[0]))
	ok(frames_of(m, "doors_open").is_empty(), "при переходе звука дверей нет")

	print("== Комната 2: босс")
	var has_boss := await wait_until(func():
		for e in wave_enemies:
			if is_instance_valid(e) and e.Def.IsBoss: return true
		return false, 600)
	ok(has_boss and String(snd.CurrentMusic) == "music_boss", "босс появился — трек босса (%s)" % snd.CurrentMusic)
	m = mark()
	var opened_before := opened_frames.size()
	await clear_room()
	await frames(DOORS_DELAY_FRAMES + 10)
	ok(rc.State == 2 and not rc.IsChoosingAbility and opened_frames.size() == opened_before + 1,
		"комната босса зачищена, выбора нет, выходы открыты")
	var cl2 := frames_of(m, "wave_cleared")
	var opened2: int = opened_frames[opened_before] if opened_frames.size() > opened_before else -1000
	ok(cl2.size() == 1 and cl2[0] == opened2, "без выбора выходы открылись в кадре зачистки (зачистка %s, открытие %d)" % [str(cl2), opened2])
	check_doors_delay(m, opened2, "комната босса")
	var d2 := frames_of(m, "doors_open")
	if cl2.size() == 1 and d2.size() == 1:
		print("  интервал wave_cleared → doors_open: %d кадров (%.3f с)" % [d2[0] - cl2[0], (d2[0] - cl2[0]) / 60.0])
	ok(String(snd.CurrentMusic) == "music_boss", "после зачистки босса трек босса доигрывает (%s)" % snd.CurrentMusic)

	print("== Комната 3: боевой трек вернулся")
	m = mark()
	var depth_before: int = flow.Depth
	await wait_until(func(): return flow.OpenExits.size() > 0, 60)
	hero.global_position = door_point(flow.CurrentRoom.Exits[0], 1.0)
	var music_at_entry := ""
	await wait_until(func(): return flow.Depth == depth_before + 1, 120)
	music_at_entry = String(snd.CurrentMusic)
	await wait_until(func(): return rc.State == 1 and not flow.IsTransitioning, 240)
	ok(flow.Depth == 3 and music_at_entry == "music_battle" and frames_of(m, "music_battle").size() == 1,
		"вход в комнату после босса: music_battle (%s, %s)" % [music_at_entry, ids_since(m)])
	await frames(60)
	ok(String(snd.CurrentMusic) == "music_battle", "в комнате 3 боевой трек (%s)" % snd.CurrentMusic)

	print("== Комната 3: шаг в дверь раньше звука дверей")
	# Герой стоит в зоне выхода, когда выходы открываются: переход начинается через кадр-два, до конца задержки.
	hero.global_position = door_point(flow.CurrentRoom.Exits[0], 1.0)
	m = mark()
	var fades_before := fade_frames.size()
	opened_before = opened_frames.size()
	await clear_room()
	await wait_until(func(): return flow.Depth == 4 and rc.State == 1 and not flow.IsTransitioning, 240)
	await frames(DOORS_DELAY_FRAMES + 10)
	var early: int = fade_frames[fades_before] - opened_frames[opened_before] if fade_frames.size() > fades_before and opened_frames.size() > opened_before else -1
	ok(early >= 0 and early < DOORS_DELAY_FRAMES - DOORS_TOLERANCE, "переход начался через %d кадров после открытия, до звука дверей" % early)
	ok(frames_of(m, "doors_open").is_empty() and frames_of(m, "room_transition").size() == 1 and frames_of(m, "doors_close").size() == 1,
		"звук дверей снят шагом в дверь, переход и вход прозвучали (%s)" % ids_since(m))

	print("== Комната 4: поражение раньше звука дверей")
	m = mark()
	await clear_room()
	await frames(5)
	ok(rc.State == 2 and opened_frames.size() == opened_before + 2, "комната 4 зачищена, выходы открыты")
	hero.Health.TakeDamage(100000000.0)
	await frames(DOORS_DELAY_FRAMES + 10)
	ok(rc.State == 4 and frames_of(m, "defeat").size() == 1, "заход проигран, одно поражение")
	ok(frames_of(m, "doors_open").is_empty(), "после поражения звука дверей нет (%s)" % ids_since(m))
	ok(String(snd.CurrentMusic) == "music_menu", "после поражения — музыка меню (%s)" % snd.CurrentMusic)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
