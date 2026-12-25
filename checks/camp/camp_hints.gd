extends SceneTree
# Подсказки вкладок лагеря и кнопка «Настройки» в лагере (DESIGN.md, 11).
#   подсказки — под вкладками строка текущей вкладки и общая строка о классе и режиме захода (своя у бесконечного
#               режима — он выбран по умолчанию — и у арены, со ступенями только у арены), доля цены продажи из
#               price_rules.tres; что даёт каждая основная — в столбце экрана характеристик, из правил профиля;
#   вёрстка   — на холстах 1152×648 и 1152×864 содержимое каждой вкладки (минимальный размер её Margin) влезает
#               в отведённую область, подсказки на вкладки не заходят (и с подсказкой арены); вдвое длиннее
#               подсказка характеристик —
#               вёрстка держится; подсказка лагеря в 12 раз длиннее — проверка это ловит;
#   Esc       — пока настройки закрыты, лагерь на Esc не отвечает, как раньше;
#   настройки — «Настройки» открывает экран поверх лагеря, лагерь скрыт, Tab и Shift+Tab не уводят фокус за экран;
#               громкость доходит до шины AudioServer; галочка «Подсказки управления» прячет подсказки сразу;
#               Esc закрывает экран, фокус возвращается на «Настройки», файл записан (подменённый путь);
#               включённая обратно галочка возвращает подсказки.
# С ключом window — снимки в CHECKS_TMP/camp_hints/shots. Проба: app/probes/SettingsProbe.cs.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s camp_hints.gd -- [window]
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

func key_event(code: int, pressed: bool, shift := false) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.shift_pressed = shift
	e.pressed = pressed
	Input.parse_input_event(e)

func tap_key(code: int, shift := false) -> void:
	key_event(code, true, shift)
	await frames(2)
	key_event(code, false, shift)
	await frames(2)

func tap_action(action: String) -> void:
	var e := InputEventAction.new()
	e.action = action
	e.pressed = true
	Input.parse_input_event(e)
	await frames(2)
	var r := InputEventAction.new()
	r.action = action
	r.pressed = false
	Input.parse_input_event(r)
	await frames(2)

# Сколько разных узлов получили фокус за n нажатий Tab и n нажатий Shift+Tab; −1 — фокус ушёл за пределы box.
func tab_stays_inside(box: Control, n: int) -> int:
	var seen := {}
	for shift in [false, true]:
		for i in n:
			await tap_key(KEY_TAB, shift)
			var f = root.gui_get_focus_owner()
			if f == null or not box.is_ancestor_of(f): return -1
			seen[f] = true
	return seen.size()

func file_text(path: String) -> String:
	return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

var drawn := false
func _on_drawn() -> void:
	drawn = true

func shot(name: String) -> void:
	if not window: return
	drawn = false
	if not RenderingServer.frame_post_draw.is_connected(_on_drawn):
		RenderingServer.frame_post_draw.connect(_on_drawn)
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn: print("  снимок %s устарел: окно не рисуется" % name)
	DirAccess.make_dir_recursive_absolute(shots_dir)
	root.get_texture().get_image().save_png(shots_dir + "/" + name + ".png")
	print("  снимок ", shots_dir + "/" + name + ".png")

# Холст нужного размера: без окна — root.size, с окном — размер окна (растяжение expand даёт холст того же размера).
func set_canvas(size: Vector2i) -> void:
	if window:
		DisplayServer.window_set_size(size)
	else:
		root.size = size
	await frames(3)

# Что не влезает. На каждой видимой вкладке: минимальный размер содержимого экрана (его Margin: у корня экрана,
# простого Control, минимум 0) против отведённой вкладке области; вкладка не заходит под подсказки; подсказки
# и строка состояния на холсте. Пустой список — всё влезает. Текущая вкладка возвращается.
func layout_problems(camp: Control) -> Array:
	var problems := []
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	var hints: Control = camp.get_node("Layout/Hints")
	var status_bar: Control = camp.get_node("Layout/StatusBar")
	var view: Rect2 = root.get_visible_rect()
	var was := tabs.current_tab
	for i in tabs.get_tab_count():
		if tabs.is_tab_hidden(i):
			continue
		tabs.current_tab = i
		await frames(2)
		var page: Control = tabs.get_current_tab_control()
		var need: Vector2 = page.get_node("Margin").get_combined_minimum_size()
		var have: Rect2 = page.get_global_rect()
		var line := "%s при %s: содержимому нужно %s, отведено %s, подсказки с y %.0f" % [tabs.get_tab_title(i),
			view.size, need, have.size, hints.get_global_rect().position.y]
		print("  ", line)
		if need.x > have.size.x + 0.5 or need.y > have.size.y + 0.5:
			problems.append("не влезает: " + line)
		if hints.visible and have.end.y > hints.get_global_rect().position.y + 0.5:
			problems.append("вкладка заходит под подсказки: " + line)
		if not view.encloses(hints.get_global_rect()) or status_bar.get_global_rect().end.y > view.end.y + 0.5:
			problems.append("подсказки или строка состояния за краем холста: " + line)
	tabs.current_tab = was
	await frames(2)
	return problems

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	var dir := checks_tmp("camp_hints")
	shots_dir = dir.path_join("shots")
	var cfg := dir + "/settings.cfg"
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	if window:
		DisplayServer.window_set_size(Vector2i(1152, 648))
	else:
		root.size = Vector2i(1152, 648)
	await frames(3)
	var probe: Node = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(probe)
	probe.SetPath(cfg)
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"
	session.NewGame("warrior")  # воин
	router.GoToMainMenu()
	await frames(10)
	router.GoToCamp()
	await frames(20)
	var camp: Control = current_scene
	ok(camp.name == "CampScreen", "лагерь открыт")

	print("== Подсказки вкладок")
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	var camp_line := "В бесконечном режиме враги сильнее с каждой комнатой"
	ok(camp.AreHintsVisible and tabs.current_tab == 0, "подсказки видны, вкладка «Снаряжение»")
	var t: String = camp.HintsText
	print("  снаряжение: ", t.replace("\n", " | "))
	ok(t.contains("другого класса не надеваются") and t.contains("сравнит его с надетым") and t.contains(camp_line)
		and t.split("\n").size() == 2, "снаряжение: чужой класс, сравнение и строка о классе и режиме")
	await shot("camp_hints_inventory")
	tabs.current_tab = 1
	await frames(2)
	t = camp.HintsText
	print("  характеристики: ", t.replace("\n", " | "))
	ok(t.contains("«Применить»") and t.contains(camp_line) and t.split("\n").size() == 2,
		"характеристики: подтверждение очков и строка о классе и режиме")
	var stats: Control = camp.get_node("Layout/Tabs/StatsScreen")
	var effects: String = stats.EffectsHintText
	print("  столбец характеристик: ", effects.replace("\n", " | "))
	ok(effects.contains("Сила — урон ближнего боя, прочность щита")
		and effects.contains("Выносливость — здоровье, восстановление здоровья") and effects.split("\n").size() == 5,
		"в столбце экрана характеристик — что даёт каждая из четырёх основных (из правил)")
	await shot("camp_hints_stats")
	tabs.current_tab = 2
	await frames(2)
	t = camp.HintsText
	print("  таланты: ", t.replace("\n", " | "))
	ok(t.contains("одно очко талантов") and t.contains("Сброс бесплатный") and t.contains(camp_line)
		and t.split("\n").size() == 2, "таланты: откуда очки, бесплатный сброс и строка о классе и режиме")
	await shot("camp_hints_talents")
	tabs.current_tab = 3
	await frames(2)
	t = camp.HintsText
	print("  магазин: ", t.replace("\n", " | "))
	var prices: Resource = load("res://data/progression/price_rules.tres")
	var percent := "%d %%" % roundi(prices.SellFraction * 100.0)
	ok(t.contains("приносит " + percent + " цены покупки") and t.contains("после каждого захода") and t.contains(camp_line)
		and t.split("\n").size() == 2, "магазин: доля продажи из данных (%s) и обновление после захода" % percent)
	await shot("camp_hints_shop")
	tabs.current_tab = 0
	await frames(2)
	var view: Rect2 = root.get_visible_rect()
	var row: Control = camp.get_node("Layout/TopBar/Row")
	var layout: Control = camp.get_node("Layout")
	ok(row.get_combined_minimum_size().x + 32.0 <= view.size.x and layout.get_combined_minimum_size().y <= view.size.y,
		"лагерь с подсказками и кнопкой «Настройки» влезает в холст %s: строка %s, всё %s"
		% [view.size, row.get_combined_minimum_size(), layout.get_combined_minimum_size()])
	var menu_rect: Rect2 = camp.get_node("Layout/TopBar/Row/Menu").get_global_rect()
	ok(view.encloses(menu_rect), "кнопка «В меню» целиком на экране: %s" % menu_rect)

	print("== Вёрстка вкладок с подсказками")
	var problems := []
	for size in [Vector2i(1152, 648), Vector2i(1152, 864)]:
		await set_canvas(size)
		problems = await layout_problems(camp)
		ok(problems.is_empty(), "холст %s: содержимое каждой вкладки влезает, подсказки на вкладки не заходят %s"
			% [size, problems])
	await set_canvas(Vector2i(1152, 648))
	# У арены своя строка о ступенях: с ней вёрстка тоже держится, и в ней нет слов о бесконечном режиме.
	var modes: OptionButton = camp.ModeSelect
	modes.select(modes.get_item_index(1))
	modes.item_selected.emit(modes.get_item_index(1))
	await frames(2)
	t = camp.HintsText
	print("  арена: ", t.replace("\n", " | "))
	problems = await layout_problems(camp)
	ok(problems.is_empty() and t.contains("Следующая ступень арены открывается победой") and not t.contains(camp_line),
		"«Арена»: строка о ступенях арены, содержимое вкладок влезает %s" % [problems])
	modes.select(modes.get_item_index(0))
	modes.item_selected.emit(modes.get_item_index(0))
	await frames(2)
	# Подсказка о характеристиках собирается из данных и может вырасти: вдвое длиннее — вёрстка держится.
	# Втрое уже не влезает: столбец выше панели «Производные» (её минимум и задаёт высоту вкладки).
	var effects_label: Label = stats.get("_effectsHint")
	var effects_text := effects_label.text
	effects_label.text = effects_text + "\n" + effects_text
	problems = await layout_problems(camp)
	ok(problems.is_empty(), "подсказка характеристик вдвое длиннее — содержимое вкладок влезает %s" % [problems])
	effects_label.text = effects_text
	# Сама проверка ловит переполнение: подсказка лагеря в 12 раз длиннее сжимает вкладки.
	var camp_hint: Label = camp.get_node("Layout/Hints/Box/CampHint")
	var camp_hint_text := camp_hint.text
	camp_hint.text = (camp_hint_text + " ").repeat(12)
	problems = await layout_problems(camp)
	ok(not problems.is_empty(), "подсказка лагеря в 12 раз длиннее — проверка вёрстки это ловит: %d замечаний" % problems.size())
	camp_hint.text = camp_hint_text
	await frames(3)
	problems = await layout_problems(camp)
	ok(problems.is_empty(), "тексты возвращены — снова всё влезает %s" % [problems])

	print("== Esc, пока настройки закрыты")
	var settings: Control = camp.Settings
	var button: Button = camp.SettingsButton
	await tap_key(KEY_ESCAPE)
	ok(current_scene == camp and not settings.visible and layout.visible, "Esc в лагере ничего не открывает и не закрывает")

	print("== Настройки из лагеря")
	button.grab_focus()
	await tap_action("ui_accept")
	ok(settings.visible and not layout.visible, "«Настройки» (Enter на кнопке) открыли экран, лагерь скрыт")
	var f = root.gui_get_focus_owner()
	ok(f != null and settings.is_ancestor_of(f), "фокус на экране настроек: %s" % (f.name if f else "<нет>"))
	var seen := await tab_stays_inside(settings, 20)
	ok(seen >= 10, "Tab и Shift+Tab ходят только по настройкам: %d узлов" % seen)
	var slider: HSlider = settings.get_node("Center/Panel/Box/Columns/Left/Sound/MasterSlider")
	slider.value = 50
	await frames(1)
	var bus := AudioServer.get_bus_index("Master")
	ok(absf(AudioServer.get_bus_volume_db(bus) - linear_to_db(0.5)) < 0.01, "громкость 50 %% дошла до шины: %.2f дБ" % AudioServer.get_bus_volume_db(bus))
	var cb: CheckBox = settings.get_node("Center/Panel/Box/Columns/Left/ControlHints")
	ok(cb.button_pressed, "галочка «Подсказки управления» включена")
	cb.button_pressed = false
	await frames(1)
	ok(not camp.AreHintsVisible and not probe.ControlHints() and stats.EffectsHintText == "",
		"галочка выключена: подсказки лагеря и столбец характеристик скрыты сразу")
	ok(not FileAccess.file_exists(cfg), "пока экран открыт, файл не пишется")
	await shot("camp_settings")
	await tap_key(KEY_ESCAPE)
	ok(not settings.visible and layout.visible and root.gui_get_focus_owner() == button,
		"Esc закрыл настройки, фокус на «Настройки»")
	var text := file_text(cfg)
	ok(text.contains("master=0.5") and text.contains("control_hints=false"), "файл записан при закрытии: громкость и галочка")
	ok(not camp.AreHintsVisible and camp.HintsText == "", "после закрытия подсказок нет")
	await tap_key(KEY_ESCAPE)
	ok(current_scene == camp and not settings.visible, "второй Esc в лагере ничего не делает")

	print("== Галочка обратно")
	button.pressed.emit()
	await frames(2)
	cb.button_pressed = true
	await frames(1)
	settings.get_node("Center/Panel/Box/Footer/Back").pressed.emit()
	await frames(2)
	ok(camp.AreHintsVisible and camp.HintsText.contains(camp_line) and stats.EffectsHintText.contains("Сила — ")
		and root.gui_get_focus_owner() == button, "«Назад»: подсказки и столбец характеристик снова видны, фокус на «Настройки»")
	ok(file_text(cfg).contains("control_hints=true"), "в файле control_hints=true")
	router.GoToCamp()
	await frames(20)
	ok(current_scene.name == "CampScreen" and current_scene.AreHintsVisible, "новый вход в лагерь: подсказки видны")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	for f2 in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f2): DirAccess.remove_absolute(dir + "/" + f2)
	probe.queue_free()
	quit(1 if failures > 0 else 0)
