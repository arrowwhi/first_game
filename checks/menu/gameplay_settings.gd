extends SceneTree
# Галочки отклика на попадание в настройках (шаг 12): «Цифры урона», «Вспышки попаданий», «Тряска камеры».
# В заходе из паузы: выключить — цифр, вспышек и тряски нет; включить — есть; файл и новый заход берут значения
# из настроек; тряска на паузе: картинка на месте, меню не дрожит (снимки в окне).
# Проба: app/probes/SettingsProbe.cs. Папка файлов — CHECKS_TMP (или первый аргумент), снимки — только в окне.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s gameplay_settings.gd -- [<папка>] [window]
var checks := 0
var failures := 0
var window := false
var shots_dir := ""

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond: print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)


# Временная папка прогона: CHECKS_TMP от раннера, иначе подпапка системной временной папки.
func checks_tmp(sub: String) -> String:
	var d := OS.get_environment("CHECKS_TMP")
	if d == "":
		d = OS.get_cache_dir().path_join("game_checks")
	d = d.path_join(sub)
	DirAccess.make_dir_recursive_absolute(d)
	return d

func frames(n: int) -> void:
	for i in n: await process_frame

func pframes(n: int) -> void:
	for i in n: await physics_frame

func key_event(code: int, pressed: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.pressed = pressed
	Input.parse_input_event(e)

func tap_key(code: int) -> void:
	key_event(code, true)
	await frames(2)
	key_event(code, false)
	await frames(2)

func file_text(path: String) -> String:
	return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

func enemies_of(scene: Node) -> Array:
	var r := []
	for e in scene.get_node("Enemies").get_children():
		if e.get("Health") != null and not e.IsDead: r.append(e)
	return r

func finish_choices(rc) -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)

var scene: Node
var rc: Node
var hero: Node3D
var fb: Node
var cam: Node
var pm: Node
var enemy: Node3D

func bind_run() -> void:
	scene = current_scene
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	fb = scene.get_node("HudRoot").HitFeedback
	cam = scene.get_node("FollowCamera")
	pm = scene.get_node("PauseMenu")
	hero.Health.SetMaxHealth(1e6)
	hero.Health.Restore()
	hero.set("_aimDeadZone", 100000)

func start_wave() -> void:
	await finish_choices(rc)
	rc.StartNextWave()
	enemy = null
	for i in 600:
		var en := enemies_of(scene)
		if en.size() > 0:
			enemy = en[0]
			break
		await physics_frame
	enemy.Health.SetMaxHealth(1e7)
	enemy.Health.Restore()
	# Враг стоит в 2 м перед героем; остальных убираем, чтобы они не били героя.
	for e in enemies_of(scene):
		if e != enemy: e.Health.TakeDamage(1e9)

# Удар по врагу и по герою; что появилось: [цифр по врагу, вспышек, сила тряски, макс. сдвиг картинки за 5 кадров].
func hit_both() -> Array:
	var n0: int = fb.LiveNumberCount
	var e0: int = fb.LiveEffectCount
	enemy.get_node("HurtboxComponent").TakeHit(10.0, hero.global_position)
	await frames(1)
	var dn: int = fb.LiveNumberCount - n0
	var de: int = fb.LiveEffectCount - e0
	hero.Shield.Lower()
	var hp0: float = hero.Health.Current
	var took: bool = hero.get_node("HurtboxComponent").TakeHit(30.0, hero.global_position + hero.global_basis.z * 2.0)
	var tr: float = cam.Trauma
	var max_off := 0.0
	for i in 5:
		await frames(1)
		tr = maxf(tr, cam.Trauma)
		max_off = maxf(max_off, cam.ShakeOffset.length())
	print("    удар по герою: принят %s, здоровье %.1f → %.1f, неуязвим %s" % [took, hp0, hero.Health.Current, hero.Health.IsInvulnerable])
	return [dn, de, tr, max_off]

# Пауза → Настройки → три галочки → Назад → снять паузу.
func set_toggles(on: bool) -> void:
	await tap_key(KEY_ESCAPE)
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(2)
	var ss: Control = pm.get_node("SettingsScreen")
	var left := "Center/Panel/Box/Columns/Left/"
	for n in ["DamageNumbers", "HitEffects", "CameraShake"]:
		var cb: CheckBox = ss.get_node(left + n)
		ok(cb.button_pressed != on, "галочка %s была %s" % [n, not on])
		cb.button_pressed = on
		await frames(1)
	ok(fb.DamageNumbersEnabled == on and fb.HitEffectsEnabled == on and cam.ShakeEnabled == on,
		"на паузе применено сразу: цифры %s, вспышки %s, тряска %s" % [fb.DamageNumbersEnabled, fb.HitEffectsEnabled, cam.ShakeEnabled])
	await tap_key(KEY_ESCAPE)
	await tap_key(KEY_ESCAPE)
	ok(not paused and not pm.IsOpen, "пауза снята")

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	window = args.has("window")
	var dir: String = args[0] if args.size() > 0 and args[0] != "window" else checks_tmp("gameplay_settings")
	shots_dir = checks_tmp("gameplay_settings").path_join("shots")
	DirAccess.make_dir_recursive_absolute(dir)
	var cfg := dir + "/settings.cfg"
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	root.size = Vector2i(1152, 648)
	var probe: Node = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(probe)
	probe.SetPath(cfg)
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	ok(session.TrySelectRun("level_01", 1), "уровень выбран")
	router.GoToRun()
	await frames(8)
	bind_run()
	ok(probe.DamageNumbers() and probe.HitEffects() and probe.CameraShake(), "по умолчанию все три галочки включены")
	ok(fb.DamageNumbersEnabled and fb.HitEffectsEnabled and cam.ShakeEnabled, "Main передал их HUD и камере")
	await start_wave()
	ok(enemy != null, "враг есть")

	print("== Всё включено")
	var r := await hit_both()
	ok(r[0] >= 1 and r[1] >= 1 and r[2] > 0.0 and r[3] > 0.0, "цифры %d, вспышки %d, тряска %.2f, сдвиг %.3f" % r)
	await frames(80)

	print("== Тряска на паузе: картинка на месте")
	hero.Shield.Lower()
	hero.get_node("HurtboxComponent").TakeHit(200.0, hero.global_position + hero.global_basis.z * 2.0)
	await frames(2)
	ok(cam.ShakeOffset.length() > 0.0, "трясёт: сдвиг %.3f" % cam.ShakeOffset.length())
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and paused, "пауза сразу после удара")
	var tr0: float = cam.Trauma
	var imgs := []
	for i in 3:
		if window: await RenderingServer.frame_post_draw
		else: await process_frame
		ok(cam.ShakeOffset == Vector3.ZERO and is_equal_approx(cam.Trauma, tr0), "кадр %d паузы: сдвига нет, сила %.3f стоит" % [i + 1, cam.Trauma])
		if window:
			var img := root.get_texture().get_image()
			DirAccess.make_dir_recursive_absolute(shots_dir)
			img.save_png(shots_dir + "/pause_after_hit_%d.png" % (i + 1))
			imgs.append(img)
	if window:
		var same := true
		for i in range(1, imgs.size()):
			if imgs[i].get_data() != imgs[0].get_data(): same = false
		ok(same, "три снимка паузы подряд совпадают попиксельно: меню и картинка не дрожат")
	await tap_key(KEY_ESCAPE)
	await frames(3)
	ok(cam.ShakeOffset.length() > 0.0 and cam.Trauma < tr0, "после паузы тряска продолжается: %.3f" % cam.Trauma)
	await frames(80)

	print("== Выключить из паузы")
	await set_toggles(false)
	ok(not FileAccess.file_exists(cfg) or file_text(cfg).contains("damage_numbers=false"), "файл записан при закрытии настроек")
	ok(file_text(cfg).contains("damage_numbers=false") and file_text(cfg).contains("hit_effects=false") and file_text(cfg).contains("camera_shake=false"),
		"в файле [game] три false")
	r = await hit_both()
	ok(r[0] == 0 and fb.LiveNumberCount == 0, "цифр урона нет: %d" % r[0])
	ok(r[1] == 0 and fb.LiveEffectCount == 0, "вспышек нет: %d" % r[1])
	ok(r[2] == 0.0 and r[3] == 0.0, "камера не трясётся: сила %.2f, сдвиг %.3f" % [r[2], r[3]])

	print("== Включить обратно")
	await set_toggles(true)
	r = await hit_both()
	ok(r[0] >= 1 and r[1] >= 1 and r[2] > 0.0 and r[3] > 0.0, "снова работают: цифры %d, вспышки %d, тряска %.2f, сдвиг %.3f" % r)
	await frames(80)

	print("== Новый заход берёт значения из файла")
	await set_toggles(false)
	probe.LoadSettings()
	ok(not probe.DamageNumbers() and not probe.HitEffects() and not probe.CameraShake() and probe.LastLoadError() == "", "файл прочитан заново: всё выключено")
	router.GoToRun()
	await frames(8)
	bind_run()
	ok(not fb.DamageNumbersEnabled and not fb.HitEffectsEnabled and not cam.ShakeEnabled, "в новом заходе HUD и камера выключены")
	await start_wave()
	r = await hit_both()
	ok(r[0] == 0 and r[1] == 0 and r[2] == 0.0, "в новом заходе отклика нет: %s" % [r])

	print("== Главное меню: настройки пишутся, применять некуда")
	router.GoToMainMenu()
	await frames(6)
	var menu := current_scene
	menu.get_node("Center/Box/Buttons/Settings").pressed.emit()
	await frames(2)
	var ms: Control = menu.get_node("SettingsScreen")
	ms.get_node("Center/Panel/Box/Columns/Left/CameraShake").button_pressed = true
	await frames(1)
	await tap_key(KEY_ESCAPE)
	ok(probe.CameraShake() and file_text(cfg).contains("camera_shake=true") and file_text(cfg).contains("damage_numbers=false"), "из меню: тряска включена и записана")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	probe.queue_free()
	quit(1 if failures > 0 else 0)
