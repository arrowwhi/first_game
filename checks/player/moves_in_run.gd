extends SceneTree
# Шаг 13, этап 3: приём на ПКМ в живом заходе (меню → заход через Session и SceneRouter) каждым классом.
#   Воин — блок щитом, лучник — перекат, маг — барьер: приём из HeroClassDef.SecondaryMove, видна своя полоска HUD.
#   События боя захода (RunCombatEvents) и звуки (Sound.Played + Sound.Dropped) — ровно по одному на действие:
#   поднятый щит принял удар, начат перекат, поднят барьер, барьер принял удар, барьер разбит.
#   Отклик на попадание: удар в щит воина подписан «Блок», в барьер мага — «Барьер». Предел барьера мага — из его
#   характеристик (BarrierCapacity = 30 + 2 × Интеллект, у мага 1-го уровня Интеллект из данных класса).
#   Способности на блок щитом (shield_thorns) лучнику и магу не предлагаются ни в одном из 60 выборов.
# Пробы: features/dev_tools/probes/MoveProbe.cs, AbilityProbe.cs. Настоящий user://save.json не трогается.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/player/moves_in_run.gd"
const WARRIOR := "warrior"
const ARCHER := "archer"
const MAGE := "mage"
const OFFER_ROLLS := 60

var checks := 0
var failures := 0
var session: Node
var router: Node
var sound: Node
var requests := {}   # Id звука → число запросов (Played + Dropped)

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

func on_sound(id: StringName) -> void:
	requests[String(id)] = int(requests.get(String(id), 0)) + 1

func req(id: String) -> int:
	return int(requests.get(id, 0))

# Тексты живых надписей отклика на попадание (Label3D под HitFeedback).
func feedback_texts(hud: Node) -> Array:
	var r := []
	for c in hud.HitFeedback.get_children():
		if c is Label3D and not c.is_queued_for_deletion():
			r.append(c.text)
	return r

func action(name: String, pressed: bool) -> void:
	var e := InputEventAction.new()
	e.action = name
	e.pressed = pressed
	Input.parse_input_event(e)

static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func run() -> void:
	root.size = Vector2i(1152, 648)
	await process_frame
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	sound = root.get_node("Sound")
	sound.Played.connect(on_sound)
	sound.Dropped.connect(on_sound)
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)
	for cls in [WARRIOR, ARCHER, MAGE]:
		await run_as_class(cls)
	ok(FileAccess.file_exists(user_save) == user_save_existed, "настоящий user://save.json не создан и не удалён")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	await pframes(5)
	quit(1 if failures > 0 else 0)

func run_as_class(cls: String) -> void:
	print("== Класс ", cls)
	var path := checks_tmp("moves").path_join("run_%s.json" % cls)
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	session.SavePath = path
	session.NewGame(cls)
	router.GoToRun()
	for i in 4:
		await process_frame
	var main: Node = current_scene
	var rc: Node = main.get_node("Run")
	var hero: Node3D = main.get_node("Hero")
	var hud: Node = main.get_node("HudRoot")
	var hurtbox: Node = hero.get_node("HurtboxComponent")
	var probe = load("res://features/dev_tools/probes/MoveProbe.cs").new()
	main.add_child(probe)
	probe.Watch(rc)
	var ab_probe = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	main.add_child(ab_probe)
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await pframes(1)
	main.get_node("Enemies").process_mode = Node.PROCESS_MODE_DISABLED
	hero.set("_aimDeadZone", 100000.0)
	await pframes(3)

	var move_id := {WARRIOR: "shield_block", ARCHER: "dodge_roll", MAGE: "barrier"}
	var move: Resource = hero.SecondaryMove
	ok(move != null and move.Id == move_id[cls], "класс %s: приём на ПКМ %s" % [cls, move.Id if move != null else "нет"])
	ok(hero.Shield.Available == (cls == WARRIOR) and hero.DodgeRoll.Available == (cls == ARCHER) and hero.Barrier.Available == (cls == MAGE),
		"класс %s: включён только свой приём (щит %s, перекат %s, барьер %s)" % [cls, hero.Shield.Available, hero.DodgeRoll.Available, hero.Barrier.Available])
	ok(hud.get_node("%ShieldBar").visible == (cls == WARRIOR) and hud.get_node("%DodgeRollBar").visible == (cls == ARCHER) and hud.get_node("%BarrierBar").visible == (cls == MAGE),
		"класс %s: HUD показывает только полоску своего приёма" % cls)

	requests.clear()
	match cls:
		WARRIOR:
			action("block", true)
			await pframes(15)
			var blocks0: int = probe.Blocks
			hurtbox.TakeHit(10.0, hero.global_position - hero.global_basis.z * 3.0 + Vector3.UP)
			await pframes(10)
			action("block", false)
			await pframes(2)
			var texts: Array = feedback_texts(hud)
			ok(texts.has("Блок") and not texts.has("Барьер"), "воин: над героем «Блок» (%s)" % [texts])
			ok(hero.Shield.Durability < hero.Shield.MaxDurability and probe.Blocks - blocks0 == 1 and req("shield_block") == 1,
				"воин: удар в поднятый щит — одно «при блоке», один звук shield_block (%s)" % [requests])
			ok(probe.DodgeStarts == 0 and probe.BarrierRaises == 0 and req("dodge_roll") == 0 and req("barrier_raise") == 0,
				"воин: ни переката, ни барьера")
		ARCHER:
			action("block", true)
			await pframes(1)
			action("block", false)
			await pframes(30)
			ok(probe.DodgeStarts == 1 and req("dodge_roll") == 1, "лучник: ПКМ — один перекат, одно событие, один звук (%d, %s)" % [probe.DodgeStarts, requests])
			ok(not hero.Shield.IsRaised and probe.Blocks == 0 and probe.BarrierRaises == 0, "лучник: щит не поднят, барьера нет")
		MAGE:
			hero.Mana.Refill()
			action("block", true)
			await pframes(1)
			action("block", false)
			await pframes(3)
			ok(hero.Barrier.IsActive and probe.BarrierRaises == 1 and req("barrier_raise") == 1, "маг: ПКМ — барьер поднят, одно событие, один звук (%s)" % [requests])
			var intel: float = hero.Stats.GetStat(3)
			var cap: float = hero.Stats.GetStat(24)
			ok(intel > 0.0 and is_equal_approx(cap, 30.0 + 2.0 * intel) and is_equal_approx(hero.Barrier.Capacity, cap),
				"маг: предел барьера %s = BarrierCapacity %s = 30 + 2 × Интеллект %s" % [hero.Barrier.Capacity, cap, intel])
			hurtbox.TakeHit(10.0, hero.global_position + Vector3(0, 1, 3))
			await pframes(3)
			var texts: Array = feedback_texts(hud)
			ok(texts.has("Барьер") and not texts.has("Блок"), "маг: над героем «Барьер», а не «Блок» (%s)" % [texts])
			ok(probe.BarrierAbsorbs == 1 and req("barrier_hit") == 1 and probe.BarrierBreaks == 0, "маг: удар в барьер — одно событие, один звук barrier_hit (%s)" % [requests])
			hurtbox.TakeHit(hero.Barrier.Left + 5.0, hero.global_position + Vector3(0, 1, -3))
			await pframes(3)
			ok(probe.BarrierAbsorbs == 2 and probe.LastBarrierLeft == 0.0 and probe.BarrierBreaks == 1 and req("barrier_break") == 1 and req("barrier_hit") == 1,
				"маг: разбивший удар — одно «разбит» и один звук barrier_break, звука попадания нет (%s)" % [requests])
			ok(probe.Blocks == 0 and req("shield_block") == 0 and probe.DodgeStarts == 0, "маг: «при блоке» (шипы щита) барьер не шлёт")

	# Способности на блок щитом — только тому, у кого щит.
	var thorns_seen := 0
	for i in OFFER_ROLLS:
		for id in ab_probe.RegularOfferIds(rc.Abilities):
			if id == "shield_thorns":
				thorns_seen += 1
	if cls == WARRIOR:
		print("  INFO воин: shield_thorns в %d выборах из %d" % [thorns_seen, OFFER_ROLLS])
	else:
		ok(thorns_seen == 0, "класс %s: shield_thorns не предложена ни в одном из %d выборов" % [cls, OFFER_ROLLS])
	router.GoToMainMenu()
	for i in 4:
		await process_frame
