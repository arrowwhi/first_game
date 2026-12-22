extends SceneTree
# Проверка настроек шага 12: шины звука, режим и размер окна, VSync, переназначение клавиш (действует в заходе,
# дубль отклоняется, сброс), файл settings.cfg по подменённому пути (пишется только после изменения, читается
# заново), повреждённый файл, подсказка управления. Проба: app/probes/SettingsProbe.cs.
# Папка файлов — CHECKS_TMP (или второй аргумент), снимки — только в окне.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s settings.gd -- <headless|window> [<папка>]
const Mouse := preload("res://checks/common/mouse.gd")
var checks := 0
var failures := 0
var dir := ""
var mode := "headless"
var shots := ""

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

func tap_shift_tab() -> void:
	var e := InputEventKey.new()
	e.physical_keycode = KEY_TAB
	e.keycode = KEY_TAB
	e.shift_pressed = true
	e.pressed = true
	Input.parse_input_event(e)
	await frames(2)
	var r := e.duplicate()
	r.pressed = false
	Input.parse_input_event(r)
	await frames(2)

# Tab и Shift+Tab по n раз: фокус всё время внутри box. Возвращает число побывавших в фокусе элементов.
func tab_stays_inside(box: Control, n: int) -> int:
	var seen := {}
	for i in n:
		await tap_key(KEY_TAB)
		var f = root.gui_get_focus_owner()
		if f == null or not box.is_ancestor_of(f): return -1
		seen[f] = true
	for i in n:
		await tap_shift_tab()
		var f = root.gui_get_focus_owner()
		if f == null or not box.is_ancestor_of(f): return -1
		seen[f] = true
	return seen.size()

func tap_mouse(button: int) -> void:
	var e := InputEventMouseButton.new()
	e.button_index = button
	e.position = Mouse.to_window(root, Vector2(20, 20))
	e.global_position = e.position
	e.pressed = true
	Input.parse_input_event(e)
	await frames(2)
	var r := e.duplicate()
	r.pressed = false
	Input.parse_input_event(r)
	await frames(2)

func shot(name: String) -> void:
	if mode != "window": return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(shots)
	root.get_texture().get_image().save_png(shots + "/" + name + ".png")
	print("  снимок ", name)

func first_event(action: String) -> InputEvent:
	var ev := InputMap.action_get_events(action)
	return ev[0] if ev.size() > 0 else null

func phys(action: String) -> int:
	var e = first_event(action)
	return e.physical_keycode if e is InputEventKey else -1

func file_text(path: String) -> String:
	return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() > 0: mode = args[0]
	dir = args[1] if args.size() > 1 else checks_tmp("settings_" + mode)
	shots = checks_tmp("settings_" + mode).path_join("shots")
	DirAccess.make_dir_recursive_absolute(dir)
	for f in ["settings.cfg", "settings.cfg.tmp", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	var cfg := dir + "/settings.cfg"
	var initial_mode := DisplayServer.window_get_mode()
	root.size = Vector2i(1152, 648)
	var probe: Node = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(probe)
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	probe.SetPath(cfg)

	print("== Шины и первое чтение")
	ok(AudioServer.bus_count == 3 and AudioServer.get_bus_name(0) == "Master" and AudioServer.get_bus_name(1) == "Music"
		and AudioServer.get_bus_name(2) == "Sfx", "шины Master, Music, Sfx из default_bus_layout.tres")
	ok(AudioServer.get_bus_send(1) == "Master" and AudioServer.get_bus_send(2) == "Master", "Music и Sfx идут в Master")
	ok(not probe.IsLoaded(), "до первого экрана настройки не читались")
	ok(InputMap.has_action("pause") and phys("pause") == KEY_ESCAPE and first_event("pause").device == -1, "действие pause: Esc, все устройства")
	router.GoToMainMenu()
	await frames(5)
	var menu: Node = current_scene
	ok(menu.name == "MainMenu" and probe.IsLoaded(), "главное меню прочитало настройки")
	ok(not FileAccess.file_exists(cfg), "запуск меню файл не создаёт")
	var settings: Control = menu.get_node("SettingsScreen")
	var hint: Control = menu.get_node("ControlsHint")
	var settings_button: Button = menu.get_node("Center/Box/Buttons/Settings")
	var controls_button: Button = menu.get_node("Center/Box/Buttons/Controls")

	print("== Открыть и закрыть без изменений")
	settings_button.pressed.emit()
	await frames(2)
	ok(settings.visible, "«Настройки» открывает экран")
	ok(not menu.get_node("Center").visible, "кнопки меню скрыты, пока открыты настройки")
	var seen_n: int = await tab_stays_inside(settings, 40)
	ok(seen_n > 10, "Tab и Shift+Tab по 40 раз: фокус не уходит с настроек (элементов %d)" % seen_n)
	if mode == "window":
		await shot("settings_menu_tab")
	await tap_key(KEY_ESCAPE)
	ok(not settings.visible, "Esc закрывает экран")
	ok(not FileAccess.file_exists(cfg), "закрытие без изменений файл не пишет")
	ok(root.gui_get_focus_owner() == settings_button and menu.get_node("Center").visible, "меню снова видно, фокус вернулся на «Настройки»")
	controls_button.pressed.emit()
	await frames(2)
	ok(hint.visible and not menu.get_node("Center").visible, "подсказка открыта, кнопки меню скрыты")
	var seen_h: int = await tab_stays_inside(hint, 10)
	ok(seen_h >= 1, "Tab в подсказке не уходит на кнопки меню")
	await tap_key(KEY_ESCAPE)
	ok(not hint.visible and menu.get_node("Center").visible and root.gui_get_focus_owner() == controls_button, "подсказка закрыта, фокус на «Управление»")

	print("== Громкость")
	settings_button.pressed.emit()
	await frames(2)
	var left := "Center/Panel/Box/Columns/Left/"
	settings.get_node(left + "Sound/MasterSlider").value = 50
	settings.get_node(left + "Sound/MusicSlider").value = 0
	settings.get_node(left + "Sound/SfxSlider").value = 25
	await frames(1)
	ok(absf(AudioServer.get_bus_volume_db(0) - linear_to_db(0.5)) < 0.01 and not AudioServer.is_bus_mute(0),
		"Master 50 %% → %.2f дБ" % AudioServer.get_bus_volume_db(0))
	ok(AudioServer.is_bus_mute(1), "Music 0 % → шина заглушена")
	ok(absf(AudioServer.get_bus_volume_db(2) - linear_to_db(0.25)) < 0.01, "Sfx 25 %% → %.2f дБ" % AudioServer.get_bus_volume_db(2))
	ok(settings.get_node(left + "Sound/MasterValue").text == "50 %", "подпись «50 %»")
	ok(is_equal_approx(probe.Volume("Master"), 0.5) and probe.Volume("Music") == 0.0, "значения в GameSettings")

	print("== Экран")
	var wmode: OptionButton = settings.get_node(left + "Screen/WindowMode")
	var wsize: OptionButton = settings.get_node(left + "Screen/WindowSize")
	var vsync: CheckBox = settings.get_node(left + "VSync")
	ok(wsize.item_count == 4 and wsize.get_item_text(0) == "1152 × 648" and wsize.selected == 0, "размеры окна: %d, первый «%s»" % [wsize.item_count, wsize.get_item_text(0)])
	ok(vsync.button_pressed, "VSync включена по умолчанию")
	wsize.select(1)
	wsize.item_selected.emit(1)
	await frames(10)
	ok(probe.WindowSize() == Vector2i(1280, 720), "размер окна 1280 × 720 в настройках")
	if mode == "window":
		var real := DisplayServer.window_get_size()
		print("  размер окна по DisplayServer: ", real, ", масштаб экрана ", DisplayServer.screen_get_scale())
		ok(real == Vector2i(1280, 720) or real == Vector2i(2560, 1440), "окно реально стало 1280 × 720: %s" % real)
	vsync.button_pressed = false
	await frames(2)
	ok(not probe.VSync(), "VSync выключена в настройках")
	if mode == "window":
		ok(DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED, "VSync выключена в DisplayServer")
	wmode.select(1)
	wmode.item_selected.emit(1)
	await frames(2)
	ok(probe.Fullscreen() and wsize.disabled, "полный экран; выбор размера недоступен")
	if mode == "window":
		await frames(90)
		ok(DisplayServer.window_get_mode() == DisplayServer.WINDOW_MODE_FULLSCREEN, "окно в полноэкранном режиме: %d" % DisplayServer.window_get_mode())
		wmode.select(0)
		wmode.item_selected.emit(0)
		await frames(90)
		ok(DisplayServer.window_get_mode() == DisplayServer.WINDOW_MODE_WINDOWED, "обратно в окно: %d" % DisplayServer.window_get_mode())
		print("  размер после возврата: ", DisplayServer.window_get_size())
	if mode == "headless":
		ok(DisplayServer.window_get_mode() == initial_mode, "без окна DisplayServer не трогается (режим %d)" % initial_mode)

	print("== Переназначение")
	var row = settings.GetRow("move_up")
	row.KeyButton.pressed.emit()
	await frames(1)
	ok(settings.IsWaiting and row.KeyText == "Нажмите…", "ожидание клавиши: «%s»" % row.KeyText)
	ok(settings.MessageText.contains("Движение вверх") and settings.MessageText.contains("Esc"), "подсказка: %s" % settings.MessageText)
	await tap_key(KEY_S)
	ok(settings.IsWaiting and phys("move_up") == KEY_W, "S (вниз) отклонена, вверх по-прежнему W")
	ok(settings.MessageText.contains("Движение вниз") and settings.MessageText.contains("S"), "сообщение о дубле: %s" % settings.MessageText)
	if mode == "window":
		await shot("settings_conflict")
	await tap_key(KEY_QUOTELEFT)
	ok(settings.IsWaiting and settings.MessageText.contains("отладочная панель"), "` занята панелью: %s" % settings.MessageText)
	for k in [KEY_ENTER, KEY_KP_ENTER, KEY_SPACE]:
		await tap_key(k)
		ok(settings.IsWaiting and phys("move_up") == KEY_W and settings.MessageText.contains("нажатие кнопки в меню"),
			"%s занята ui_accept: %s" % [OS.get_keycode_string(k), settings.MessageText])
	await tap_key(KEY_TAB)
	ok(settings.IsWaiting and phys("move_up") == KEY_W and settings.MessageText.contains("переход по кнопкам меню"), "Tab занята ui_focus_next: %s" % settings.MessageText)
	var dbg_vis: bool = menu.get_node_or_null("DebugPanel") == null
	ok(dbg_vis, "в меню отладочной панели нет (` ничего не переключил)")
	await tap_mouse(MOUSE_BUTTON_WHEEL_UP)
	ok(settings.IsWaiting and phys("move_up") == KEY_W, "колесо мыши не привязывается")
	await tap_key(KEY_ESCAPE)
	ok(not settings.IsWaiting and settings.visible and row.KeyText == "W", "Esc отменяет ожидание, экран открыт, «%s»" % row.KeyText)
	row.KeyButton.pressed.emit()
	await frames(1)
	await tap_key(KEY_I)
	ok(not settings.IsWaiting and phys("move_up") == KEY_I and row.KeyText == "I", "вверх → I: «%s»" % row.KeyText)
	ok(first_event("move_up").device == -1 and InputMap.action_get_events("move_up").size() == 1, "новая привязка для всех устройств, одна")
	ok(root.gui_get_focus_owner() == row.KeyButton, "фокус на кнопке строки")
	# Атака на среднюю кнопку мыши: ПКМ занята приёмом класса.
	var arow = settings.GetRow("attack")
	arow.KeyButton.pressed.emit()
	await frames(1)
	await tap_mouse(MOUSE_BUTTON_RIGHT)
	ok(settings.IsWaiting and settings.MessageText.contains("Приём класса") and settings.MessageText.contains("ПКМ"), "ПКМ занята: %s" % settings.MessageText)
	await tap_mouse(MOUSE_BUTTON_MIDDLE)
	var ae = first_event("attack")
	ok(not settings.IsWaiting and ae is InputEventMouseButton and ae.button_index == MOUSE_BUTTON_MIDDLE and arow.KeyText == "Колёсико",
		"атака → колёсико: «%s»" % arow.KeyText)
	# Пауза на P.
	var prow = settings.GetRow("pause")
	prow.KeyButton.pressed.emit()
	await frames(1)
	await tap_key(KEY_P)
	ok(phys("pause") == KEY_P and prow.KeyText == "P", "пауза → P")
	# Стрелки (ui_left и др.) не запрещены.
	var srow = settings.GetRow("swap_weapon")
	srow.KeyButton.pressed.emit()
	await frames(1)
	await tap_key(KEY_LEFT)
	ok(not settings.IsWaiting and phys("swap_weapon") == KEY_LEFT, "стрелка разрешена: смена оружия → Left")
	srow.KeyButton.pressed.emit()
	await frames(1)
	await tap_key(KEY_X)
	ok(phys("swap_weapon") == KEY_X, "смена оружия снова X")
	# Та же клавиша, что уже стоит, — не дубль.
	row.KeyButton.pressed.emit()
	await frames(1)
	await tap_key(KEY_I)
	ok(not settings.IsWaiting and phys("move_up") == KEY_I, "та же клавиша принимается без сообщения о дубле")
	if mode == "window":
		row.KeyButton.pressed.emit()
		await frames(1)
		await shot("settings_waiting")
		await tap_key(KEY_ESCAPE)
	ok(not FileAccess.file_exists(cfg), "пока экран открыт, файл не пишется")
	await tap_key(KEY_ESCAPE)
	ok(not settings.visible and FileAccess.file_exists(cfg), "после изменений и закрытия файл записан")
	var text := file_text(cfg)
	print("  --- settings.cfg ---\n", text, "  ---")
	ok(text.contains("move_up=\"key:%d\"" % KEY_I) and text.contains("attack=\"mouse:3\"") and text.contains("pause=\"key:%d\"" % KEY_P)
		and not text.contains("move_down") and text.contains("version=1"), "в файле только изменённые клавиши и версия")
	ok(not FileAccess.file_exists(cfg + ".tmp"), "временного файла не осталось")

	print("== Подсказка управления")
	controls_button.pressed.emit()
	await frames(2)
	ok(hint.visible and hint.KeyTextOf("move_up") == "I" and hint.KeyTextOf("attack") == "Колёсико" and hint.KeyTextOf("pause") == "P"
		and hint.KeyTextOf("block") == "ПКМ" and hint.KeyTextOf("ability_1") == "Q",
		"подсказка показывает новые клавиши: %s %s %s" % [hint.KeyTextOf("move_up"), hint.KeyTextOf("attack"), hint.KeyTextOf("pause")])
	if mode == "window":
		await shot("controls_hint")
	# Пауза перенесена на P: P закрывает подсказку так же, как Esc.
	await tap_key(KEY_P)
	ok(not hint.visible and root.gui_get_focus_owner() == controls_button, "P (пауза) закрывает подсказку, фокус на «Управление»")

	print("== Чтение при следующем запуске")
	InputMap.load_from_project_settings()
	AudioServer.set_bus_volume_db(0, 0.0)
	ok(phys("move_up") == KEY_W, "InputMap сброшен к project.godot (имитация перезапуска)")
	probe.LoadSettings()
	ok(phys("move_up") == KEY_I and phys("pause") == KEY_P and first_event("attack").button_index == MOUSE_BUTTON_MIDDLE, "клавиши прочитаны из файла")
	ok(is_equal_approx(probe.Volume("Master"), 0.5) and probe.Volume("Music") == 0.0 and is_equal_approx(probe.Volume("Sfx"), 0.25), "громкости прочитаны")
	ok(absf(AudioServer.get_bus_volume_db(0) - linear_to_db(0.5)) < 0.01 and AudioServer.is_bus_mute(1), "громкости применены к шинам")
	ok(probe.Fullscreen() == (mode != "window") and probe.WindowSize() == Vector2i(1280, 720) and not probe.VSync(), "экран прочитан")
	ok(probe.LastLoadError() == "", "без замечаний")

	print("== Клавиши в заходе")
	router.GoToRun()
	await frames(10)
	var scene: Node = current_scene
	var rc: Node = scene.get_node("Run")
	var hero: Node3D = scene.get_node("Hero")
	var pm: Node = scene.get_node("PauseMenu")
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	await frames(5)
	var p0 := hero.global_position
	key_event(KEY_W, true)
	await frames(30)
	key_event(KEY_W, false)
	await frames(10)
	ok(hero.global_position.distance_to(p0) < 0.05, "старая клавиша W героя не двигает (%.3f)" % hero.global_position.distance_to(p0))
	p0 = hero.global_position
	key_event(KEY_I, true)
	await frames(30)
	key_event(KEY_I, false)
	await frames(10)
	ok(hero.global_position.distance_to(p0) > 0.5 and hero.global_position.z < p0.z, "новая клавиша I двигает героя вверх (%.2f)" % hero.global_position.distance_to(p0))
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "Esc больше не ставит паузу")
	await tap_key(KEY_P)
	ok(pm.IsOpen and paused, "P ставит паузу")
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "Esc (ui_cancel) закрывает открытую паузу")
	await tap_key(KEY_P)
	await tap_key(KEY_P)
	ok(not pm.IsOpen and not paused, "повторная P закрывает паузу")
	# Настройки из паузы: сброс клавиш.
	await tap_key(KEY_P)
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(2)
	var ps: Control = pm.get_node("SettingsScreen")
	ok(ps.visible and ps.KeyTextOf("move_up") == "I", "настройки из паузы показывают текущие клавиши")
	ps.get_node("Center/Panel/Box/Columns/Right/ResetBindings").pressed.emit()
	await frames(1)
	ok(phys("move_up") == KEY_W and phys("pause") == KEY_ESCAPE and first_event("attack").button_index == MOUSE_BUTTON_LEFT
		and ps.KeyTextOf("move_up") == "W", "«Клавиши по умолчанию» вернули project.godot")
	ok(ps.MessageText != "", "сообщение о сбросе: %s" % ps.MessageText)
	# Громкость в паузе тоже работает: экран живёт на паузе дерева.
	ps.get_node(left + "Sound/SfxSlider").value = 80
	await frames(1)
	ok(is_equal_approx(probe.Volume("Sfx"), 0.8), "ползунок двигается на паузе")
	await tap_key(KEY_ESCAPE)
	ok(not ps.visible and pm.IsOpen and paused, "Esc закрывает сначала настройки, пауза остаётся")
	text = file_text(cfg)
	ok(not text.contains("[input]") and text.contains("sfx=0.8"), "после сброса в файле нет клавиш, громкость новая")
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "второй Esc закрывает паузу")
	p0 = hero.global_position
	key_event(KEY_W, true)
	await frames(30)
	key_event(KEY_W, false)
	await frames(10)
	ok(hero.global_position.distance_to(p0) > 0.5, "после сброса W снова двигает героя")

	print("== Экран настроек вынут из дерева открытым")
	await tap_key(KEY_ESCAPE)
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(2)
	ok(ps.visible and paused, "настройки из паузы открыты")
	var seen_p: int = await tab_stays_inside(ps, 40)
	ok(seen_p > 10, "в паузе Tab и Shift+Tab по 40 раз не уходят с настроек (элементов %d)" % seen_p)
	ps.get_node(left + "Sound/SfxSlider").value = 60
	await frames(1)
	ok(ps.IsDirty and file_text(cfg).contains("sfx=0.8"), "громкость изменена, файл ещё старый")
	router.GoToMainMenu()
	await frames(6)
	ok(current_scene.name == "MainMenu" and not paused and file_text(cfg).contains("sfx=0.6"), "смена сцены с открытыми настройками: файл записан (sfx=0.6)")

	print("== Повреждённый файл")
	var bad := "[audio\nmaster=\n@@@ это не настройки"
	var f := FileAccess.open(cfg, FileAccess.WRITE)
	f.store_string(bad)
	f.close()
	probe.LoadSettings()
	ok(probe.LastLoadError() != "" and probe.Volume("Master") == 1.0 and probe.WindowSize() == Vector2i(1152, 648) and phys("move_up") == KEY_W,
		"испорченный файл: умолчания, замечание «%s»" % probe.LastLoadError())
	ok(file_text(cfg) == bad, "испорченный файл не тронут")
	f = FileAccess.open(cfg, FileAccess.WRITE)
	f.store_string('[audio]\nmaster="громко"\nmusic=7\n[display]\nwidth=123\nheight=45\nvsync=1\n[input]\nmove_up="key:abc"\nmove_down="key:%d"\nmove_left="key:%d"\ntoggle_debug_panel="key:65"\n' % [KEY_W, KEY_S])
	f.close()
	probe.LoadSettings()
	ok(probe.Volume("Master") == 1.0 and probe.Volume("Music") == 1.0 and probe.WindowSize() == Vector2i(1152, 648) and probe.VSync(),
		"неверные значения → умолчания (music 7 обрезана до 1)")
	ok(phys("move_up") == KEY_W and phys("move_down") == KEY_S and phys("move_left") == KEY_A, "дубли в файле → все клавиши по умолчанию")
	# Обмен клавишами в файле — не дубль.
	f = FileAccess.open(cfg, FileAccess.WRITE)
	f.store_string('[input]\nmove_up="key:%d"\nmove_down="key:%d"\n' % [KEY_S, KEY_W])
	f.close()
	probe.LoadSettings()
	ok(phys("move_up") == KEY_S and phys("move_down") == KEY_W and probe.LastLoadError() == "", "обмен клавишами из файла принят")
	f = FileAccess.open(cfg, FileAccess.WRITE)
	f.store_string('[input]\nattack="key:%d"\n' % KEY_SPACE)
	f.close()
	probe.LoadSettings()
	ok(first_event("attack") is InputEventMouseButton and probe.LastLoadError() != "", "пробел (ui_accept) в файле → клавиши по умолчанию: %s" % probe.LastLoadError())
	probe.SetPath(dir + "/settings.cfg")
	InputMap.load_from_project_settings()
	DirAccess.remove_absolute(cfg)
	probe.LoadSettings()
	ok(phys("move_up") == KEY_W and probe.LastLoadError() == "" and not FileAccess.file_exists(cfg), "без файла — умолчания, файл не создан")

	router.GoToMainMenu()
	await frames(5)
	ok(current_scene.name == "MainMenu" and not paused, "в меню, без паузы")
	if mode == "window":
		# Полный экран с растяжением интерфейса из project.godot ([display] window/stretch).
		probe.SetFullscreen(true)
		current_scene.get_node("Center/Box/Buttons/Settings").pressed.emit()
		await frames(90)
		ok(root.content_scale_mode == Window.CONTENT_SCALE_MODE_CANVAS_ITEMS, "растяжение canvas_items, окно %s, холст %s" % [DisplayServer.window_get_size(), root.get_visible_rect().size])
		await shot("fullscreen_stretch")
		await tap_key(KEY_ESCAPE)
		probe.SetFullscreen(false)
		await frames(60)
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	for fn in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + fn): DirAccess.remove_absolute(dir + "/" + fn)
	probe.queue_free()
	quit(1 if failures > 0 else 0)
