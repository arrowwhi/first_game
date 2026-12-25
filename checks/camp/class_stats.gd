extends SceneTree
# Производные по классу героя (DESIGN.md, 6.6) в лагере: правило ClassStatRelevance (core/Progression/).
#   классы    — у воина, лучника и мага в списке «Производные», в столбце «что дают основные» и на панели
#               характеристик снаряжения есть только нужные классу строки: прочность щита — у класса со слотом щита,
#               прочность барьера — у класса с барьером на ПКМ;
#   смена     — смена класса в лагере (вопрос и «Сменить», как игрок) сразу перестраивает список и столбец:
#               воин → лучник → маг → воин;
#   вёрстка   — при каждом классе содержимое вкладки «Характеристики» (минимум её Margin) влезает в отведённую
#               область на холстах 1152×648 и 1152×864, подсказки на вкладку не заходят;
#   без класса — профиль без классов (Id пуст) показывает все производные и полный столбец, как до классов;
#   данные    — правило по данным класса: три класса из data/classes/ и класс, собранный в памяти со слотом щита
#               и барьером, — путь HeroClassDef → ToSpec → правило; у нового класса обе строки.
# С ключом window — снимки вкладки для воина и мага в CHECKS_TMP/class_stats/shots.
# Пробы: features/dev_tools/probes/StatsScreenProbe.cs. Сохранение — в CHECKS_TMP (путь Session подменён).
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s class_stats.gd -- [window]

const ClassList := preload("res://checks/common/class_list.gd")
const WARRIOR := "warrior"
const ARCHER := "archer"
const MAGE := "mage"
const DERIVED := [10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24]
const SHIELD_DUR := 21
const BARRIER := 24
const STATS_TAB := 1
const INVENTORY_TAB := 0

# Ожидания пишутся руками, а не из того же правила: что скрыто у каждого класса.
const HIDDEN := {
	WARRIOR: [BARRIER],
	ARCHER: [SHIELD_DUR, BARRIER],
	MAGE: [SHIELD_DUR],
	"": [],
}
const HEADER := "Что дают основные характеристики:"
const STR_FULL := "Сила — урон ближнего боя, прочность щита"
const STR_NO_SHIELD := "Сила — урон ближнего боя"
const AGI_LINE := "Ловкость — скорость атаки, урон дальнего боя"
const INT_FULL := "Интеллект — мана, восстановление маны, урон магии, прочность барьера"
const INT_NO_BARRIER := "Интеллект — мана, восстановление маны, урон магии"
const END_LINE := "Выносливость — здоровье, восстановление здоровья"

var checks := 0
var failures := 0
var window := false
var shots_dir := ""
var session: Node
var router: Node
var probe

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

func class_name_of(heroClass: String) -> String:
	return {WARRIOR: "воин", ARCHER: "лучник", MAGE: "маг", "": "без класса"}[heroClass]

# Текст столбца «что дают», которого ждём от класса: по скрытым строкам.
func expected_effects(heroClass: String) -> String:
	var hidden: Array = HIDDEN[heroClass]
	var lines := [HEADER,
		STR_NO_SHIELD if hidden.has(SHIELD_DUR) else STR_FULL,
		AGI_LINE,
		INT_NO_BARRIER if hidden.has(BARRIER) else INT_FULL,
		END_LINE]
	return "\n".join(lines)

# Список «Производные» и столбец «что дают» экрана характеристик: одни и те же проверки при любом классе.
func check_stats_screen(tag: String, stats: Control, heroClass: String) -> void:
	var hidden: Array = HIDDEN[heroClass]
	var shown_count := 0
	for d in DERIVED:
		var want: bool = not hidden.has(d)
		if want: shown_count += 1
		var row = stats.DerivedRow(d)
		ok((row != null) == want, "%s: строка %s %s" % [tag, probe.Name(d), "есть" if want else "скрыта"])
	ok(stats.DerivedRowCount == shown_count, "%s: строк производных %d, ждали %d" % [tag, stats.DerivedRowCount, shown_count])
	var box: Control = stats.get_node("Margin/Columns/DerivedPanel/Derived")
	ok(box.get_child_count() == shown_count, "%s: в панели «Производные» %d узлов строк: прежние убраны" % [tag, box.get_child_count()])
	# Подписи строк в панели — названия ровно тех производных, которые классу нужны.
	var captions := []
	for child in box.get_children():
		captions.append(child.get_node("Caption").text)
	var expected_captions := []
	for d in DERIVED:
		if not hidden.has(d): expected_captions.append(probe.Name(d))
	var sorted := captions.duplicate()
	sorted.sort()
	expected_captions.sort()
	ok(sorted == expected_captions, "%s: подписи строк — названия нужных классу: %s" % [tag, ", ".join(captions)])
	var effects: String = stats.EffectsHintText
	ok(effects == expected_effects(heroClass), "%s: столбец «что дают» — «%s»" % [tag, effects.replace("\n", " | ")])
	ok(effects.contains("прочность щита") == (not hidden.has(SHIELD_DUR)),
		"%s: прочность щита в столбце %s" % [tag, "есть" if not hidden.has(SHIELD_DUR) else "не обещана"])
	ok(effects.contains("прочность барьера") == (not hidden.has(BARRIER)),
		"%s: прочность барьера в столбце %s" % [tag, "есть" if not hidden.has(BARRIER) else "не обещана"])

# Вкладка «Характеристики» влезает: минимум её Margin против страницы вкладки, вкладка не под подсказками.
func stats_layout_problem(camp: Control) -> String:
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	var hints: Control = camp.get_node("Layout/Hints")
	tabs.current_tab = STATS_TAB
	await frames(2)
	var page: Control = tabs.get_current_tab_control()
	var need: Vector2 = page.get_node("Margin").get_combined_minimum_size()
	var have: Rect2 = page.get_global_rect()
	var line := "при %s нужно %s, отведено %s" % [root.get_visible_rect().size, need, have.size]
	print("  вёрстка «Характеристик» ", line)
	if need.x > have.size.x + 0.5 or need.y > have.size.y + 0.5:
		return "не влезает " + line
	if hints.visible and have.end.y > hints.get_global_rect().position.y + 0.5:
		return "заходит под подсказки " + line
	return ""

# Всё про один класс в лагере: экран характеристик, панель снаряжения, вёрстка на двух холстах.
func check_camp_class(camp: Control, heroClass: String) -> void:
	var tag := class_name_of(heroClass)
	ok(probe_class() == heroClass, "%s: класс профиля %s" % [tag, probe_class()])
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	tabs.current_tab = STATS_TAB
	await frames(2)
	var stats: Control = camp.get_node("Layout/Tabs/StatsScreen")
	check_stats_screen(tag, stats, heroClass)
	var inventory: Control = camp.get_node("Layout/Tabs/InventoryScreen")
	var shield_row = inventory.StatRowFor(SHIELD_DUR)
	var want_shield: bool = not HIDDEN[heroClass].has(SHIELD_DUR)
	ok(shield_row != null and shield_row.visible == want_shield,
		"%s: на панели снаряжения прочность щита %s" % [tag, "видна" if want_shield else "скрыта"])
	for size in [Vector2i(1152, 648), Vector2i(1152, 864)]:
		await set_canvas(size)
		var problem: String = await stats_layout_problem(camp)
		ok(problem == "", "%s, холст %s: вкладка «Характеристики» влезает %s" % [tag, size, problem])
	await set_canvas(Vector2i(1152, 648))
	tabs.current_tab = STATS_TAB
	await frames(2)

var class_probe
func probe_class() -> String:
	return class_probe.Class(session)

# Смена класса, как игрок: выбор в списке (Select сигнала не шлёт — шлём сами), затем «Сменить».
func change_class(camp: Control, heroClass: String) -> void:
	var index: int = ClassList.index_of(camp.ClassSelect, heroClass)
	camp.ClassSelect.select(index)
	camp.ClassSelect.item_selected.emit(index)
	await frames(1)
	ok(camp.IsClassConfirmVisible, "выбор класса «%s» — вопрос о смене" % class_name_of(heroClass))
	camp.ClassConfirmButton.pressed.emit()
	# Строки перестраиваются в обработчике ClassChanged, без ожидания кадров: проверка сразу после одного кадра.
	await frames(1)

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	var dir := checks_tmp("class_stats")
	shots_dir = dir.path_join("shots")
	if FileAccess.file_exists(dir + "/save.json"): DirAccess.remove_absolute(dir + "/save.json")
	await set_canvas(Vector2i(1152, 648))
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	probe = load("res://features/dev_tools/probes/StatsScreenProbe.cs").new()
	class_probe = load("res://app/probes/ClassProbe.cs").new()
	var rules: Resource = load("res://data/progression/profile_rules.tres")

	print("== Данные: правило по классу из .tres и по классу в памяти")
	for def in rules.Classes:
		var want := []
		for d in DERIVED:
			if not HIDDEN[def.Id].has(d): want.append(d)
		var got: Array = Array(probe.ShownDerived(def))
		ok(got == want, "%s (%s): правило показывает %s" % [def.Id, class_name_of(def.Id), got])
	var custom: Resource = load("res://shared/HeroClassDef.cs").new()
	custom.Id = "test_paladin"
	custom.HasShieldSlot = true
	custom.SecondaryMove = load("res://data/moves/barrier.tres")
	ok(Array(probe.ShownDerived(custom)) == DERIVED, "новый класс со слотом щита и барьером: видны все производные, обе прочности")
	custom.SecondaryMove = load("res://data/moves/dodge_roll.tres")
	custom.HasShieldSlot = false
	var got_plain: Array = Array(probe.ShownDerived(custom))
	ok(not got_plain.has(SHIELD_DUR) and not got_plain.has(BARRIER) and got_plain.size() == DERIVED.size() - 2,
		"тот же класс без щита и с перекатом: обеих прочностей нет")

	print("== Лагерь: воин → лучник → маг → воин")
	session.SavePath = dir + "/save.json"
	session.NewGame(WARRIOR)
	router.GoToMainMenu()
	await frames(10)
	router.GoToCamp()
	await frames(20)
	var camp: Control = current_scene
	ok(camp.name == "CampScreen", "лагерь открыт")
	await check_camp_class(camp, WARRIOR)
	await shot("class_stats_warrior")
	await change_class(camp, ARCHER)
	await check_camp_class(camp, ARCHER)
	await change_class(camp, MAGE)
	await check_camp_class(camp, MAGE)
	await shot("class_stats_mage")
	await change_class(camp, WARRIOR)
	await check_camp_class(camp, WARRIOR)

	print("== Профиль без классов")
	var scene: PackedScene = load("res://features/camp/stats/stats_screen.tscn")
	var lone: Control = scene.instantiate()
	lone.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.add_child(lone)
	await frames(2)
	ok(probe.SetupClassless(lone, rules) == "", "профиль без классов: Id класса пуст")
	await frames(2)
	check_stats_screen(class_name_of(""), lone, "")

	print("== Основная, все связи которой классу не нужны")
	ok(probe.SetupWithStrengthOnlyForShield(lone, rules, ARCHER) == ARCHER, "лучник, у которого Сила растит только прочность щита")
	await frames(2)
	ok(lone.EffectsHintText == HEADER + "\nСила — этому классу ничего не даёт",
		"столбец: строка Силы есть и говорит, что классу она ничего не даёт: «%s»" % lone.EffectsHintText.replace("\n", " | "))
	ok(lone.DerivedRow(SHIELD_DUR) == null and lone.DerivedRow(BARRIER) == null, "в «Производных» обеих прочностей нет")
	lone.queue_free()
	await frames(2)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if FileAccess.file_exists(dir + "/save.json"): DirAccess.remove_absolute(dir + "/save.json")
	quit(1 if failures > 0 else 0)
