extends SceneTree
# Вкладка «Таланты» в настоящем лагере (DESIGN.md, 6.7): герой живёт в Session, сохраняет CampScreen.
#   сохранение — каждая покупка, сброс и выбор стихии щелчком мыши попадают в файл, отказ файл не пишет; после загрузки
#                файла и нового входа в лагерь вкладка показывает ту же раскладку;
#   класс      — смена класса списком лагеря перестраивает вкладку, раскладки обоих классов в файле;
#   вёрстка    — холсты 1152×648 и 1152×864: содержимому вкладки (минимум её Margin) хватает страницы у всех классов,
#                в выборе стихии и с самым длинным описанием; колонки и описание внутри страницы.
# С ключом window — снимки воина и мага до и после выбора стихии в CHECKS_TMP/talents_camp/shots.
# Виды узлов, все отказы и смена стихии подробно — checks/camp/talents_screen.gd. Проба: app/probes/TalentProbe.cs.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> -- [window]
const Mouse := preload("res://checks/common/mouse.gd")
const ClassList := preload("res://checks/common/class_list.gd")

var checks := 0
var failures := 0
var window := false
var shots_dir := ""
var path := ""
var probe
var session: Node
var router: Node
var camp: Control
var screen: Control
var drawn := false

func _initialize() -> void:
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func same(got: Variant, want: Variant, msg: String) -> void:
	ok(got == want, "%s: %s%s" % [msg, got, "" if got == want else " (нужно %s)" % [want]])

# Временная папка прогона: CHECKS_TMP от раннера, иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func frames(n := 2) -> void:
	for i in n:
		await process_frame

func hover(c: Control) -> void:
	var m := InputEventMouseMotion.new()
	m.position = Mouse.to_window(root, c.get_global_rect().get_center())
	m.global_position = m.position
	Input.parse_input_event(m)
	await frames(2)

func click(c: Control) -> void:
	if not root.get_visible_rect().encloses(c.get_global_rect()):
		ok(false, "%s вне окна: %s" % [c.name, c.get_global_rect()])
	await hover(c)
	for pressed in [true, false]:
		var e := InputEventMouseButton.new()
		e.button_index = MOUSE_BUTTON_LEFT
		e.pressed = pressed
		e.position = Mouse.to_window(root, c.get_global_rect().get_center())
		e.global_position = e.position
		Input.parse_input_event(e)
		await process_frame
	await frames(3)

func buy(node: String) -> void:
	await click(screen.View.NodeButton(node))

func shot(name: String) -> void:
	if not window:
		return
	await frames(3)
	drawn = false
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn:
		print("  снимок %s устарел: окно не рисуется" % name)
	DirAccess.make_dir_recursive_absolute(shots_dir)
	root.get_texture().get_image().save_png(shots_dir + "/" + name + ".png")
	print("  снимок ", shots_dir + "/" + name + ".png")

# Линия между узлами стоит на месте и после смены размера окна: посередине между ними на снимке — цвет взятой ветки.
func check_link(from: String, to: String) -> void:
	if not window:
		return
	var a: Rect2 = screen.View.NodeButton(from).get_global_rect()
	var b: Rect2 = screen.View.NodeButton(to).get_global_rect()
	var middle := (Vector2(a.get_center().x, a.end.y) + Vector2(b.get_center().x, b.position.y)) / 2.0
	var color := root.get_texture().get_image().get_pixelv(Vector2i(Mouse.to_window(root, middle)))
	ok(color.r > 0.8 and color.g > 0.6 and color.b < 0.5, "линия %s — %s на месте, цвет %s" % [from, to, color])

func set_canvas(size: Vector2i) -> void:
	if window:
		DisplayServer.window_set_size(size)
	else:
		root.size = size
	await frames(4)

# Раскладки в файле сохранения: Id класса → {branch, ranks}. Числа JSON в GDScript — float, поэтому ранги в int.
func saved_talents() -> Dictionary:
	var hero: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path))["hero"]
	var all: Dictionary = hero.get("talents", {})
	for c in all:
		for node in all[c].get("ranks", {}):
			all[c]["ranks"][node] = int(all[c]["ranks"][node])
	return all

func open_talents() -> void:
	router.GoToCamp()
	await frames(20)
	camp = current_scene
	screen = camp.get_node("Layout/Tabs/TalentsScreen")
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	tabs.current_tab = tabs.get_tab_idx_from_control(screen)
	await frames(3)

# Смена класса, как её делает игрок: Select не шлёт item_selected, поэтому сигнал шлём сами.
func change_class(id: String) -> void:
	var index: int = ClassList.index_of(camp.ClassSelect, id)
	camp.ClassSelect.select(index)
	camp.ClassSelect.item_selected.emit(index)
	await frames(2)
	await click(camp.ClassConfirmButton)

# Влезает ли вкладка: минимум её содержимого против страницы, колонки и описание внутри страницы. Пусто — да.
func layout_problems(tag: String) -> Array:
	var page: Rect2 = screen.get_global_rect()
	var need: Vector2 = screen.get_node("Margin").get_combined_minimum_size()
	print("  %s: содержимому нужно %s, отведено %s" % [tag, need, page.size])
	var problems := []
	if need.x > page.size.x + 0.5 or need.y > page.size.y + 0.5:
		problems.append("%s: нужно %s, отведено %s" % [tag, need, page.size])
	var body: Node = screen.get_node("Margin/Content/Body")
	for part in body.get_node("Columns").get_children() + [body.get_node("Details"), screen.get_node("Margin/Content/EffectsNote")]:
		if part.visible and not page.encloses(part.get_global_rect()):
			problems.append("%s: %s за краем: %s" % [tag, part.name, part.get_global_rect()])
	return problems

func check_layout(tag: String) -> void:
	var problems := []
	for size in [Vector2i(1152, 648), Vector2i(1152, 864)]:
		await set_canvas(size)
		problems += layout_problems("%s, холст %s" % [tag, size])
	await set_canvas(Vector2i(1152, 648))
	ok(problems.is_empty(), "%s: вкладка влезает в холст %s" % [tag, problems])

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	RenderingServer.frame_post_draw.connect(func(): drawn = true)
	var dir := checks_tmp("talents_camp")
	shots_dir = dir.path_join("shots")
	path = dir + "/save.json"
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	# Настоящий курсор над окном не должен вмешиваться: его движение между нажатием и отпусканием сорвало бы щелчок.
	# Окно пропускает мышь системы, а события Input.parse_input_event приходят по-прежнему.
	if window:
		DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_MOUSE_PASSTHROUGH, true)
	await set_canvas(Vector2i(1152, 648))
	probe = load("res://app/probes/TalentProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = path
	session.NewGame("warrior")

	print("== Новый герой")
	await open_talents()
	same([screen.FreeText, screen.SpentText], ["Свободные очки: 0", "Вложено: 0 из 0"], "уровень 1: очков нет")
	var written := FileAccess.get_file_as_string(path)
	# Метка вместо файла: запись при отказе её затёрла бы (тот же текст профиля от «не писали» не отличить).
	var marker := "метка: файл не трогали"
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(marker)
	f.close()
	await buy("bloodthirst")
	var untouched: bool = FileAccess.get_file_as_string(path) == marker
	f = FileAccess.open(path, FileAccess.WRITE)
	f.store_string(written)
	f.close()
	ok(screen.View.DetailsStatus.begins_with("Не хватает очков") and untouched,
		"отказ: «%s», файл не изменился" % screen.View.DetailsStatus)
	var note: Label = screen.get_node("Margin/Content/EffectsNote")
	ok(not note.visible, "воин: таланты действуют, пометки нет")

	print("== Воин: покупка и сброс в файле")
	probe.LevelUp(session, 11)
	same(screen.FreeText, "Свободные очки: 11", "новые уровни видны сразу")
	for node in ["bloodthirst", "bloodthirst", "bloodthirst", "feast", "blood_shield", "circular_strike", "circular_strike"]:
		await buy(node)
	var warrior := {"ranks": {"blood_shield": 1, "bloodthirst": 3, "circular_strike": 2, "feast": 1}}
	same(saved_talents(), {"warrior": warrior}, "раскладка в файле сразу после щелчков")
	same(camp.StatusText, "", "строка состояния пуста")
	await hover(screen.View.NodeButton("circular_strike"))
	await check_layout("воин, самое длинное описание")
	await hover(screen.View.NodeButton("circular_strike"))
	await shot("warrior")
	check_link("bloodthirst", "feast")

	print("== Маг: выбор стихии")
	await change_class("mage")
	same(Array(screen.View.ColumnIds), ["", "mage_sorcerer", "mage_overload"], "после смены класса вкладка мага, стихия не выбрана")
	same(screen.FreeText, "Свободные очки: 11", "у мага свои очки")
	ok(note.is_visible_in_tree() and note.text.contains("пока не действуют") and note.get_line_count() == 1,
		"у мага узлы без эффектов — пометка одной строкой: " + note.text)
	await hover(screen.View.ChoicePanel.BranchButton("mage_fire"))
	await check_layout("маг, выбор стихии")
	await hover(screen.View.ChoicePanel.BranchButton("mage_fire"))
	await shot("mage_choice")
	await click(screen.View.ChoicePanel.BranchButton("mage_ice"))
	same(saved_talents(), {"mage": {"branch": "mage_ice", "ranks": {}}, "warrior": warrior}, "стихия в файле, раскладка воина цела")
	for node in ["frost", "brittleness", "brittleness", "ice_barrier", "deep_freeze", "recoil"]:
		await buy(node)
	var mage := {"branch": "mage_ice", "ranks": {"brittleness": 2, "deep_freeze": 1, "frost": 1, "ice_barrier": 1, "recoil": 1}}
	same(saved_talents(), {"mage": mage, "warrior": warrior}, "раскладка мага в файле")
	await hover(screen.View.NodeButton("deep_freeze"))
	await check_layout("маг, ветка льда")
	await hover(screen.View.NodeButton("deep_freeze"))
	await shot("mage_ice")
	await click(screen.ChangeButton)
	await check_layout("маг, смена стихии")
	await shot("mage_change")
	await click(screen.ChangeButton)

	print("== Загрузка")
	ok(probe.Load(session) and probe.LoadWarnings(session) == "", "файл загружен без предупреждений")
	await open_talents()
	same([screen.View.ColumnIds[0], screen.FreeText, screen.SpentText, screen.View.BranchTitle("mage_ice")],
		["mage_ice", "Свободные очки: 1", "Вложено: 10 из 11", "Лёд: 9 из 10"], "после загрузки вкладка показывает ту же раскладку")
	same(screen.View.NodeButton("brittleness").RankText, "2 / 3 · цена 1", "ранг узла после загрузки")
	await click(screen.ChangeButton)
	await click(screen.View.ChoicePanel.BranchButton("mage_lightning"))
	same(saved_talents()["mage"], {"branch": "mage_lightning", "ranks": {"recoil": 1}}, "смена стихии в файле: очки льда вернулись")
	await change_class("warrior")
	same([screen.View.ColumnIds[0], screen.SpentText], ["warrior_blood", "Вложено: 10 из 11"], "воин: прежняя раскладка на экране")
	await click(screen.ResetButton)
	same(saved_talents().keys(), ["mage"], "сброс в файле: пустая раскладка воина не пишется")
	note = screen.get_node("Margin/Content/EffectsNote")
	ok(not note.visible, "снова воин — пометки нет")
	await change_class("archer")
	ok(note.is_visible_in_tree(), "лучник: пометка есть")
	await hover(screen.View.NodeButton("second_skin"))
	await check_layout("лучник")
	await shot("archer")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	DirAccess.remove_absolute(path)
	quit(1 if failures > 0 else 0)
