extends SceneTree
# Вкладка «Таланты» (features/camp/talents) на тестовой сцене features/dev_tools/talents_screen_test.tscn, профиль в памяти.
#   воин     — три ветки, вид узлов (закрыт, не хватает очков, можно взять, взят), покупка щелчком мыши, все отказы,
#              описание с числами под мышью, сброс, новый уровень;
#   маг      — выбор стихии щелчком, чужих веток нет, смена стихии возвращает очки только её ветки, «Не менять»;
#   заглушка — профиль без дерева; класс меняется — вкладка перестраивается, раскладки классов свои;
#   тексты   — у каждого узла название влезает в кнопку, самое длинное описание влезает по высоте.
# Лагерь, сохранение и холст 1152×648 — checks/camp/talents_camp.gd.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
const Mouse := preload("res://checks/common/mouse.gd")
const SCENE := "res://features/dev_tools/talents_screen_test.tscn"
const LOCKED := 0
const UNAFFORDABLE := 1
const AVAILABLE := 2
const MAXED := 3

var checks := 0
var failures := 0
var t: Node
var screen: Control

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
	await frames(2)

func buy(node: String) -> void:
	await click(screen.View.NodeButton(node))

func looks(nodes: Array) -> Array:
	return nodes.map(func(n): return screen.View.NodeButton(n).Look)

# Щелчок по узлу, который купить нельзя: раскладка та же, сигнала нет, в описании причина.
func refused(node: String, reason: String) -> void:
	var before: String = t.Loadout
	var signals: int = t.ChangedCount
	await buy(node)
	ok(t.Loadout == before and t.ChangedCount == signals and screen.View.DetailsStatus == reason,
		"отказ %s: «%s», раскладка %s" % [node, screen.View.DetailsStatus, t.Loadout])

func run() -> void:
	root.size = Vector2i(1152, 648)
	await frames(2)
	t = load(SCENE).instantiate()
	root.add_child(t)
	await frames(3)
	screen = t.Screen
	await check_warrior()
	await check_mage()
	await check_no_tree()
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	t.queue_free()
	await frames(2)
	quit(1 if failures > 0 else 0)

func check_warrior() -> void:
	print("== Воин")
	same(Array(screen.View.ColumnIds), ["warrior_blood", "warrior_rage", "warrior_sweep"], "колонки")
	ok(screen.HasTree and screen.View.ChoicePanel == null and not screen.ChangeButton.visible, "дерево есть, выбора ветки нет")
	same([screen.FreeText, screen.SpentText], ["Свободные очки: 5", "Вложено: 0 из 5"], "счётчики")
	same(screen.View.BranchTitle("warrior_blood"), "Кровь: 0 из 10", "заголовок ветки")
	ok(screen.ResetButton.disabled, "сбрасывать нечего: кнопка выключена")
	var blood := ["bloodthirst", "feast", "thick_blood", "blood_shield"]
	same(looks(blood), [AVAILABLE, LOCKED, LOCKED, LOCKED], "вид узлов Крови")
	var button: Button = screen.View.NodeButton("bloodthirst")
	same([button.NameText, button.RankText], ["Жажда крови", "0 / 3 · цена 1"], "подписи узла")
	ok(screen.View.DetailsText.contains("Наведите мышь"), "до наведения — общая подсказка")
	await hover(button)
	ok(screen.View.DetailsText.contains("Кровь, корень ветки\nРанг 0 из 3, цена ранга: 1")
		and screen.View.DetailsText.contains("лечат на 2 / 4 / 6% нанесённого урона")
		and screen.View.DetailsStatus == "Щёлкните, чтобы взять ранг. Цена в очках: 1.", "описание корня: " + screen.View.DetailsText.replace("\n", " | "))
	same(t.ChangedCount, 0, "наведение ничего не покупает")

	await refused("feast", "Закрыт: сначала возьмите «Жажда крови».")
	await refused("blood_shield", "Закрыт: сначала возьмите «Жажда крови».")
	await buy("bloodthirst")
	same([t.Loadout, t.ChangedCount], ["free=4 branch= bloodthirst=1", 1], "куплен корень, сигнал один")
	same(looks(blood), [AVAILABLE, AVAILABLE, AVAILABLE, LOCKED], "второй ярус открыт")
	ok(screen.View.NodeButton("bloodthirst") == button, "после покупки кнопка та же, колонки не перестроены")
	ok(screen.View.DetailsText.contains("Ранг 1 из 3") and screen.View.DetailsText.contains("2 / 4 / 6%"), "описание начатого узла: ранг и числа всех рангов")
	await refused("blood_shield", "Закрыт: сначала возьмите «Пир» или «Густая кровь».")
	await buy("feast")
	await refused("blood_shield", "Закрыт: в ветке «Кровь» нужно вложить очков: 5, сейчас 3.")
	await refused("feast", "Взят полностью.")
	same(screen.View.NodeButton("feast").RankText, "1 / 1 · взят", "подпись взятого узла")
	await buy("bloodthirst")
	await buy("bloodthirst")
	same(t.Loadout, "free=0 branch= bloodthirst=3 feast=1", "вложены все пять")
	ok(screen.View.DetailsText.contains("лечат на 6% нанесённого"), "описание взятого узла: только его числа")
	same(looks(blood), [MAXED, MAXED, UNAFFORDABLE, UNAFFORDABLE], "взятые и те, на что не хватает очков")
	await refused("blood_shield", "Не хватает очков: цена 3, свободно 0.")
	same([screen.FreeText, screen.SpentText, screen.View.BranchTitle("warrior_blood"), screen.View.BranchTitle("warrior_rage")],
		["Свободные очки: 0", "Вложено: 5 из 5", "Кровь: 5 из 10", "Ярость: 0 из 10"], "счётчики после трат")
	for i in 3:
		t.GiveLevel()
	same([screen.FreeText, looks(blood)], ["Свободные очки: 3", [MAXED, MAXED, AVAILABLE, AVAILABLE]], "новые уровни видны сразу")
	await buy("blood_shield")
	same(t.Loadout, "free=0 branch= blood_shield=1 bloodthirst=3 feast=1", "куплен ключевой узел")
	var before: int = t.ChangedCount
	await click(screen.ResetButton)
	same([t.Loadout, t.ChangedCount - before], ["free=8 branch=", 1], "«Сбросить» вернула всё, сигнал один")
	ok(screen.ResetButton.disabled and screen.View.BranchTitle("warrior_blood") == "Кровь: 0 из 10", "после сброса")
	await buy("anger")
	await check_texts()

# Подписи каждого узла внутри своей кнопки, описание каждого узла не выше отведённого.
func check_texts() -> void:
	var problems := []
	var margin: Control = screen.get_node("Margin")
	var seen := 0
	for button in screen.find_children("*", "Button", true, false):
		if button.has_node("Box/Name"):
			seen += 1
			var box: Control = button.get_node("Box")
			var need := box.get_combined_minimum_size()
			if need.x > box.size.x + 0.5 or need.y > box.size.y + 0.5:
				problems.append("%s: подписям нужно %s, есть %s" % [button.NameText, need, box.size])
			await hover(button)
			if margin.get_combined_minimum_size().y > margin.size.y + 0.5:
				problems.append("%s: описание, нужно %s, есть %s" % [button.NameText, margin.get_combined_minimum_size(), margin.size])
	ok(problems.is_empty() and seen == 12, "подписи и описания влезают: %s, узлов %d %s" % [t.HeroClass, seen, problems])

func check_mage() -> void:
	print("== Лучник и маг")
	t.NextClass()
	await frames(3)
	same([t.HeroClass, Array(screen.View.ColumnIds), t.Loadout],
		["archer", ["archer_marksmanship", "archer_ricochet", "archer_hunt"], "free=8 branch="], "лучник: свои ветки и очки")
	ok(screen.View.DetailsText.contains("Наведите мышь"), "описание прежнего класса убрано")
	await buy("sharp_eye")
	same(t.Loadout, "free=7 branch= sharp_eye=1", "лучник покупает")
	await check_texts()
	t.NextClass()
	await frames(3)
	same([t.HeroClass, Array(screen.View.ColumnIds)], ["mage", ["", "mage_sorcerer", "mage_overload"]], "маг: выбор стихии и общие ветки")
	var choice: Control = screen.View.ChoicePanel
	same(Array(choice.BranchIds), ["mage_fire", "mage_ice", "mage_lightning"], "три стихии на выбор")
	ok(not screen.ChangeButton.visible and choice.MessageText.contains("Выберите стихию"), "менять ещё нечего")
	await buy("recoil")
	same(t.Loadout, "free=7 branch= recoil=1", "общая ветка открыта и до выбора")
	await hover(choice.BranchButton("mage_fire"))
	ok(screen.View.DetailsText.begins_with("Огонь\nСтихия\n«Пламя». Стихия огня") and screen.View.DetailsText.contains("«Жар», «Широкое пламя», «Пожар»"),
		"описание стихии: " + screen.View.DetailsText.replace("\n", " | "))
	var signals: int = t.ChangedCount
	await click(choice.BranchButton("mage_fire"))
	same([t.Loadout, t.ChangedCount - signals], ["free=7 branch=mage_fire recoil=1", 1], "выбран огонь")
	same(Array(screen.View.ColumnIds), ["mage_fire", "mage_sorcerer", "mage_overload"], "на месте выбора — ветка огня")
	ok(screen.View.NodeButton("frost") == null and screen.View.ChoicePanel == null, "чужих стихий нет")
	await buy("flame")
	await buy("heat")
	same(t.Loadout, "free=4 branch=mage_fire flame=1 heat=1 recoil=1", "куплены узлы огня")
	await check_texts()

	print("== Смена стихии")
	signals = t.ChangedCount
	await click(screen.ChangeButton)
	same(Array(screen.View.ColumnIds), ["", "mage_sorcerer", "mage_overload"], "«Сменить стихию» открыла выбор")
	ok(screen.View.ChoicePanel.MessageText.contains("Сейчас: Огонь. Очки её ветки вернутся: 3"), screen.View.ChoicePanel.MessageText)
	same(screen.ChangeButton.text, "Не менять стихию", "кнопка стала отменой")
	await click(screen.ChangeButton)
	same(Array(screen.View.ColumnIds), ["mage_fire", "mage_sorcerer", "mage_overload"], "«Не менять»: ветка на месте")
	await click(screen.ChangeButton)
	await click(screen.View.ChoicePanel.BranchButton("mage_fire"))
	same([t.Loadout, t.ChangedCount - signals, screen.View.ColumnIds[0]],
		["free=4 branch=mage_fire flame=1 heat=1 recoil=1", 0, "mage_fire"], "та же стихия: ничего не изменилось")
	for e in [["mage_ice", "free=7 branch=mage_ice recoil=1"], ["mage_lightning", "free=7 branch=mage_lightning recoil=1"]]:
		await click(screen.ChangeButton)
		await click(screen.View.ChoicePanel.BranchButton(e[0]))
		same([t.Loadout, screen.View.ColumnIds[0]], [e[1], e[0]], "смена стихии: вернулись только её очки")
		await check_texts()
	await buy("discharge")
	await click(screen.ResetButton)
	same([t.Loadout, screen.View.ColumnIds[0]], ["free=8 branch=mage_lightning", "mage_lightning"], "сброс оставил стихию")
	t.NextClass()
	await frames(3)
	same([t.HeroClass, t.Loadout], ["warrior", "free=7 branch= anger=1"], "назад к воину: его раскладка цела")
	same([screen.View.NodeButton("anger").RankText, screen.ChangeButton.visible], ["1 / 3 · цена 1", false], "и видна на экране")

func check_no_tree() -> void:
	print("== Без дерева, повторный вход")
	# Экран вне дерева сцены события не слушает, а при возврате показывает модель заново.
	var index := screen.get_index()
	var ids_before := Array(screen.View.ColumnIds)
	t.remove_child(screen)
	t.NextClass()
	same(Array(screen.View.ColumnIds), ids_before, "экран вне дерева смену класса не слышит")
	t.add_child(screen)
	t.move_child(screen, index)
	await frames(3)
	same([screen.View.ColumnIds[0], screen.FreeText], ["archer_marksmanship", "Свободные очки: 7"], "класс сменили, пока экрана не было")
	# Цвета подписей кнопки берут из темы: после повторного входа они не должны слиться в один цвет по умолчанию.
	var colors := {}
	for b in screen.find_children("*", "Button", true, false):
		if b.has_node("Box/Name") and "Look" in b:
			colors[b.Look] = b.get_node("Box/Name").get_theme_color("font_color")
	var distinct := {}
	for c in colors.values():
		distinct[c] = true
	ok(colors.size() >= 2 and distinct.size() >= 2, "после возврата подписи узлов разных видов разного цвета: %s" % [colors])
	t.UseProfileWithoutTree()
	await frames(3)
	var stub: Control = screen.get_node("Margin/Stub")
	ok(not screen.HasTree and stub.is_visible_in_tree() and stub.text.contains("нет дерева талантов"), "класс без дерева: заглушка")
	ok(screen.View.ColumnIds.is_empty() and not screen.ResetButton.is_visible_in_tree(), "веток и кнопок нет")
	t.NextClass()
	await frames(3)
	ok(screen.HasTree and not stub.visible and screen.View.ColumnIds.size() == 3, "класс с деревом: вкладка снова обычная")
