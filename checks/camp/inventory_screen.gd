extends SceneTree

# Проверка экрана экипировки и рюкзака. Запуск из корня репозитория:
# godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл>
# Проба: features/dev_tools/probes/InventoryProbe.cs.
const Mouse := preload("res://checks/common/mouse.gd")

const EQ := 0
const BP := 1
const W1 := 1
const W2 := 2
const SHIELD := 3
const HELMET := 4
const CHEST := 5
const BOOTS := 6
const AMULET := 7
# ItemSlot: Weapon 1, Shield 2, Helmet 3, Chest 4, Boots 5, Amulet 6
const T_WEAPON := 1
const T_SHIELD := 2
const T_HELMET := 3
const T_CHEST := 4
const T_BOOTS := 5
const T_AMULET := 6
var out_dir := checks_tmp("shots") + "/"

var t
var s
var probe
var theme: Theme
var passed := 0
var failed := 0
var eq_signals := 0
var bp_signals := 0
var drops := []
var windowed := false
var last_mouse := Vector2.ZERO

func _initialize():
	call_deferred("_start")

func ok(cond: bool, msg: String):
	if cond:
		passed += 1
		print("PASS ", msg)
	else:
		failed += 1
		print("FAIL ", msg)

func frames(n := 2):
	for i in n:
		await process_frame

func cell(x: int, y: int):
	return s.CellAt(Vector2i(x, y))

func center(c) -> Vector2:
	return c.get_global_rect().get_center()

func mouse_button(pos: Vector2, pressed: bool, double := false):
	var e := InputEventMouseButton.new()
	e.double_click = double
	e.button_index = MOUSE_BUTTON_LEFT
	e.pressed = pressed
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	if pressed:
		e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func mouse_move(pos: Vector2, held: bool):
	var e := InputEventMouseMotion.new()
	e.relative = pos - last_mouse
	last_mouse = pos
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	if held:
		e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func shot(name: String):
	if windowed:
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(out_dir + name)

func drag(from_pos: Vector2, to_pos: Vector2, shot_name := "") -> bool:
	mouse_move(from_pos, false)
	await frames(2)
	mouse_button(from_pos, true)
	await frames(2)
	var started := false
	for i in range(1, 9):
		mouse_move(from_pos.lerp(to_pos, i / 8.0), true)
		await frames(1)
		if root.gui_is_dragging():
			started = true
	if shot_name != "":
		await shot(shot_name)
	mouse_button(to_pos, false)
	await frames(3)
	return started

func double_click(pos: Vector2):
	mouse_move(pos, false)
	await frames(1)
	mouse_button(pos, true)
	await frames(1)
	mouse_button(pos, false)
	await frames(1)
	mouse_button(pos, true, true)
	await frames(1)
	mouse_button(pos, false)
	await frames(3)

# После удачного переноса курсор стоит над ячейкой-целью: подсказка видна и показывает её новый предмет.
func tooltip_after_drop(c, base_id: String, label: String):
	await frames(2)
	var tip = s.get_node("Tooltip")
	# В окне после переноса Godot заново проверяет наведение по системному курсору, а он не над ячейкой:
	# приходит mouse_exited и подсказка прячется. Видимость проверяется без окна, в окне — только содержимое.
	if not windowed:
		ok(tip.visible, "%s: подсказка видна после переноса" % label)
	var want = load("res://data/items/bases/%s.tres" % base_id).DisplayName
	ok(tip.get_node("Box/Name").text == want, "%s: подсказка о новом предмете %s: %s" % [label, want, tip.get_node("Box/Name").text])
	ok(tip.get_node("Box/Name").get_theme_color("font_color") == c.BorderColor, "%s: цвет редкости как у ячейки" % label)
	ok(tip.get_global_rect().position.distance_to(c.get_global_rect().end) < 400, "%s: подсказка рядом с ячейкой" % label)

func park():
	# Курсор в пустое место: подсказка прячется, наведение не мешает следующему действию.
	mouse_move(Vector2(1100, 40), false)
	await frames(2)

# После каждого действия: экран совпадает с Core, сигналы наружу пришли ровно столько раз, сколько ожидалось.
var eq_before := 0
var bp_before := 0
func begin():
	eq_before = eq_signals
	bp_before = bp_signals
	drops.clear()

func expect(name: String, eq_n: int, bp_n: int):
	var mm = probe.Mismatch()
	ok(mm == "", "%s: экран совпадает с Core (%s)" % [name, mm])
	ok(eq_signals - eq_before == eq_n, "%s: EquipmentChanged %d, ждали %d" % [name, eq_signals - eq_before, eq_n])
	ok(bp_signals - bp_before == bp_n, "%s: BackpackChanged %d, ждали %d" % [name, bp_signals - bp_before, bp_n])
	ok(t.EquipmentSignals == eq_signals and t.BackpackSignals == bp_signals, "%s: счётчики тестовой сцены совпадают" % name)
	print("  [%s] статус: %s" % [name, s.StatusText])

func _start():
	windowed = DisplayServer.get_name() != "headless"
	root.size = Vector2i(1152, 648)
	Input.use_accumulated_input = false
	theme = load("res://shared/ui/ui_theme.tres")
	change_scene_to_file("res://features/dev_tools/inventory_screen_test.tscn")
	await frames(5)
	t = current_scene
	s = t.get_node("Layout/InventoryScreen")
	probe = load("res://features/dev_tools/probes/InventoryProbe.cs").new()
	root.add_child(probe)
	probe.Bind(t, s)
	s.connect("EquipmentChanged", func(): eq_signals += 1)
	s.connect("BackpackChanged", func(): bp_signals += 1)
	for i in 20:
		cell(BP, i).connect("Dropped", func(f, to): drops.append([f, to]))
	for k in range(1, 8):
		cell(EQ, k).connect("Dropped", func(f, to): drops.append([f, to]))

	ok(root.get_visible_rect().encloses(cell(BP, 19).get_global_rect()), "рюкзак в окне")
	ok(probe.Mismatch() == "", "начальное состояние совпадает: " + probe.Mismatch())
	ok(s.MarkedActiveWeapon == W1, "отмечено оружие 1")
	ok(cell(EQ, BOOTS).get_node("EmptyHint").visible and cell(EQ, BOOTS).get_node("EmptyHint").text == "Сапоги", "пустые сапоги с подписью")
	ok(cell(EQ, W2).get_node("EmptyHint").text == "Оружие 2", "пустое оружие 2 с подписью")
	var rar := {}
	for i in probe.Count():
		rar[cell(BP, i).BorderColor] = true
	ok(rar.size() == 4, "в рюкзаке четыре цвета редкостей")
	await shot("inv_overview.png")

	await check_tooltip()
	await check_equip()
	await check_weapons()
	await check_refusals()
	await check_backpack_order()
	await check_full()
	await check_reset()
	print("ИТОГ: проверок %d, провалов %d" % [passed + failed, failed])
	quit(0 if failed == 0 else 1)

func check_tooltip_for(i: int, label: String):
	var tip = s.get_node("Tooltip")
	var c = cell(BP, i)
	mouse_move(center(c), false)
	await frames(3)
	ok(tip.visible, "%s: подсказка по наведению" % label)
	var cmp = probe.Compare(i)
	ok(tip.get_node("Box/Compare").visible, "%s: блок сравнения виден" % label)
	var title = tip.get_node("Box/Compare/CompareTitle").text
	if cmp["equipped_key"] != 0:
		ok(title.ends_with(cmp["equipped_name"]), "%s: сравнение с надетым %s: %s" % [label, cmp["equipped_name"], title])
	else:
		ok(title.ends_with("место пусто"), "%s: место пусто: %s" % [label, title])
	var rows = tip.get_node("Box/Compare/CompareRows").get_children()
	var stats = tip.get_node("Box/Compare/CompareStats").get_children()
	ok(rows.size() == cmp["props"].size() and stats.size() == cmp["stats"].size(), "%s: число строк сравнения" % label)
	var all_rows = rows + stats
	var want = cmp["props"] + cmp["stats"]
	for k in min(all_rows.size(), want.size()):
		ok(all_rows[k].Value == want[k], "%s: строка %s: %s против ItemComparison %s" % [label, all_rows[k].Caption, all_rows[k].Value, want[k]])
		var sign = cmp["signs"][k]
		var key = "better" if sign > 0 else ("worse" if sign < 0 else "same")
		ok(all_rows[k].get_node("Value").get_theme_color("font_color") == theme.get_color(key, "ItemColors"), "%s: цвет %s у %s" % [label, key, all_rows[k].Value])
	ok(root.get_visible_rect().encloses(tip.get_global_rect()), "%s: подсказка в окне" % label)
	print("  [%s] сравнение: %s" % [label, want])
	return cmp

func check_tooltip():
	# шлем рюкзака против надетого шлема
	var helm = -1
	for i in probe.Count():
		if probe.BackpackType(i) == T_HELMET and probe.AffixCount(i) > 0:
			helm = i
	if helm < 0:
		helm = probe.FindBackpack(T_HELMET)
	ok(helm >= 0, "в рюкзаке есть шлем")
	var cmp = await check_tooltip_for(helm, "подсказка шлема")
	ok(cmp["equipped_key"] == probe.EquipKey(HELMET), "шлем сравнивается с надетым шлемом")
	await shot("inv_tooltip.png")
	# оружие рюкзака против активного (меч в месте 1)
	var weapon = probe.FindBackpack(T_WEAPON)
	cmp = await check_tooltip_for(weapon, "подсказка оружия")
	ok(cmp["equipped_key"] == probe.EquipKey(W1), "оружие сравнивается с активным местом")
	# надетый: без сравнения
	var tip = s.get_node("Tooltip")
	mouse_move(center(cell(EQ, HELMET)), false)
	await frames(3)
	ok(tip.visible and not tip.get_node("Box/Compare").visible, "у надетого нет сравнения")
	await park()
	ok(not tip.visible, "уход курсора прячет подсказку")

func check_equip():
	# 1) перетаскиванием: сапоги из рюкзака в пустое место
	var boots = probe.FindBackpack(T_BOOTS)
	var key = probe.BackpackKey(boots)
	var n = probe.Count()
	var armor = probe.Stat(14)
	var move = probe.Stat(15)
	begin()
	var started = await drag(center(cell(BP, boots)), center(cell(EQ, BOOTS)), "inv_drag_valid.png")
	ok(started, "перетаскивание сапог началось")
	ok(drops.size() == 1, "Dropped на сапоги: %s" % [drops])
	ok(probe.EquipKey(BOOTS) == key and probe.Count() == n - 1, "сапоги надеты, рюкзак -1")
	ok(s.StatusText.begins_with("Надет"), "статус надевания: " + s.StatusText)
	ok(probe.Stat(14) > armor or probe.Stat(15) > move, "характеристики выросли: броня %f→%f, бег %f→%f" % [armor, probe.Stat(14), move, probe.Stat(15)])
	await tooltip_after_drop(cell(EQ, BOOTS), probe.EquipBase(BOOTS), "сапоги надеты")
	ok(not s.get_node("Tooltip").get_node("Box/Compare").visible, "у надетого после переноса сравнения нет")
	ok(s.StatRowFor(14).Value != "" , "строка брони заполнена")
	expect("надеть перетаскиванием", 1, 1)
	await park()

	# 2) двойным щелчком: амулет в пустое место
	var amulet = probe.FindBackpack(T_AMULET)
	key = probe.BackpackKey(amulet)
	n = probe.Count()
	var before = probe.Snapshot()
	var amulet_affixes = probe.AffixCount(amulet)
	begin()
	await double_click(center(cell(BP, amulet)))
	ok(probe.EquipKey(AMULET) == key and probe.Count() == n - 1, "амулет надет двойным щелчком")
	ok(s.StatusText.begins_with("Надет"), "статус: " + s.StatusText)
	# у амулета нет главного свойства: характеристики меняются, только если есть бонусы
	ok((probe.Snapshot()["stats"] != before["stats"]) == (amulet_affixes > 0), "характеристики от амулета (бонусов %d)" % amulet_affixes)
	expect("надеть двойным щелчком", 1, 1)
	await park()

	# 3) обмен: шлем рюкзака на надетый шлем, прежний встаёт в ту же ячейку
	var helm = probe.FindBackpack(T_HELMET)
	var new_helm = probe.BackpackKey(helm)
	var old_helm = probe.EquipKey(HELMET)
	n = probe.Count()
	begin()
	await drag(center(cell(BP, helm)), center(cell(EQ, HELMET)))
	ok(probe.EquipKey(HELMET) == new_helm and probe.BackpackKey(helm) == old_helm and probe.Count() == n, "обмен шлемов")
	ok(s.StatusText.begins_with("Обмен"), "статус обмена: " + s.StatusText)
	await tooltip_after_drop(cell(EQ, HELMET), probe.EquipBase(HELMET), "обмен шлемов")
	expect("обмен перетаскиванием", 1, 1)
	await park()

	# 4) снять перетаскиванием на пустую ячейку: в конец рюкзака
	key = probe.EquipKey(BOOTS)
	n = probe.Count()
	begin()
	await drag(center(cell(EQ, BOOTS)), center(cell(BP, 19)))
	ok(probe.EquipKey(BOOTS) == 0 and probe.BackpackKey(n) == key and probe.Count() == n + 1, "сапоги сняты в конец рюкзака")
	ok(s.StatusText.begins_with("Снят"), "статус снятия: " + s.StatusText)
	expect("снять перетаскиванием", 1, 1)
	await park()

	# 5) снять двойным щелчком
	key = probe.EquipKey(AMULET)
	n = probe.Count()
	begin()
	await double_click(center(cell(EQ, AMULET)))
	ok(probe.EquipKey(AMULET) == 0 and probe.BackpackKey(n) == key, "амулет снят двойным щелчком")
	expect("снять двойным щелчком", 1, 1)
	await park()

	# 6) снаряжение → занятая ячейка рюкзака с подходящим предметом: обмен
	var bp_helm = probe.FindBackpack(T_HELMET)
	var bp_key = probe.BackpackKey(bp_helm)
	var eq_key = probe.EquipKey(HELMET)
	begin()
	await drag(center(cell(EQ, HELMET)), center(cell(BP, bp_helm)))
	ok(probe.EquipKey(HELMET) == bp_key and probe.BackpackKey(bp_helm) == eq_key, "обмен шлема из снаряжения на ячейку рюкзака")
	ok(s.StatusText.begins_with("Обмен"), "статус: " + s.StatusText)
	expect("обмен из снаряжения", 1, 1)
	await park()

	# 7) двойной щелчок по пустой ячейке: ничего
	var status = s.StatusText
	begin()
	await double_click(center(cell(EQ, BOOTS)))
	ok(s.StatusText == status, "двойной щелчок по пустому месту не меняет статус")
	expect("двойной щелчок по пустому", 0, 0)
	await park()

func check_weapons():
	# двойной щелчок по оружию рюкзака: место 1 занято, место 2 пусто → во второе (оружие своего класса, шаг 13)
	var w = probe.FindBackpackByClass(T_WEAPON, true)
	var key = probe.BackpackKey(w)
	var sword = probe.EquipKey(W1)
	begin()
	await double_click(center(cell(BP, w)))
	ok(probe.EquipKey(W2) == key and probe.EquipKey(W1) == sword, "оружие двойным щелчком во второе место")
	ok(s.StatusText.contains("Оружие 2"), "статус называет место: " + s.StatusText)
	expect("оружие во второе место", 1, 1)
	await park()

	# обмен оружия между местами перетаскиванием: активное место остаётся первым, в руках теперь другое
	var second = probe.EquipKey(W2)
	var shield_before = probe.Stat(21)
	var before = probe.Snapshot()
	begin()
	await drag(center(cell(EQ, W1)), center(cell(EQ, W2)))
	ok(drops.size() == 1, "Dropped между местами оружия")
	ok(probe.EquipKey(W1) == second and probe.EquipKey(W2) == sword, "оружие поменялось местами")
	await tooltip_after_drop(cell(EQ, W2), probe.EquipBase(W2), "обмен оружия")
	ok(probe.ActiveWeapon() == W1 and s.MarkedActiveWeapon == W1, "активное место осталось первым")
	ok(s.StatusText == "Оружие поменялось местами.", "статус: " + s.StatusText)
	print("  прочность щита %f → %f (в руках %s)" % [shield_before, probe.Stat(21), probe.EquipBase(W1)])
	if probe.EquipBase(W1) != "sword":
		ok(probe.Stat(21) < shield_before, "щит выключился: в руках не меч")
	expect("обмен оружия", 1, 0)
	await park()

	# обратно и перенос в пустое место
	begin()
	await drag(center(cell(EQ, W2)), center(cell(EQ, W1)))
	ok(probe.EquipKey(W1) == sword and probe.EquipKey(W2) == second, "оружие вернулось")
	ok(probe.Snapshot()["stats"] == before["stats"], "характеристики как до обмена")
	expect("обмен оружия обратно", 1, 0)
	await park()
	begin()
	await double_click(center(cell(EQ, W2)))
	expect("снять второе оружие", 1, 1)
	await park()
	begin()
	await drag(center(cell(EQ, W1)), center(cell(EQ, W2)))
	ok(probe.EquipKey(W1) == 0 and probe.EquipKey(W2) == sword, "меч переложен в пустое место 2")
	ok(s.StatusText.contains("переложен"), "статус: " + s.StatusText)
	expect("переложить оружие", 1, 0)
	await park()
	# подсказка оружия при пустых руках сравнивает со вторым местом
	var bw = probe.FindBackpack(T_WEAPON)
	var cmp = await check_tooltip_for(bw, "подсказка при пустых руках")
	ok(cmp["equipped_key"] == sword, "при пустых руках сравнение со вторым местом")
	await park()
	begin()
	await drag(center(cell(EQ, W2)), center(cell(EQ, W1)))
	ok(probe.EquipKey(W1) == sword and probe.EquipKey(W2) == 0, "меч вернулся в место 1")
	expect("вернуть меч", 1, 0)
	await park()

func refused_drag(from_cell, to_cell, label: String, reason_prefix: String, shot_name := ""):
	var before = probe.Snapshot()
	begin()
	var started = await drag(center(from_cell), center(to_cell), shot_name)
	ok(started, "%s: перетаскивание началось" % label)
	ok(drops.size() == 0, "%s: ячейка не приняла (нет Dropped)" % label)
	ok(s.StatusText.begins_with(reason_prefix), "%s: причина в статусе: %s" % [label, s.StatusText])
	ok(probe.Snapshot() == before, "%s: модель не изменилась" % label)
	expect(label, 0, 0)
	await park()

func check_refusals():
	var helm = probe.FindBackpack(T_HELMET)
	await refused_drag(cell(BP, helm), cell(EQ, BOOTS), "шлем в сапоги", "Отказ:", "inv_drag.png")
	ok(s.StatusText.contains("«Сапоги»"), "причина называет место: " + s.StatusText)
	await shot("inv_refusal.png")
	await refused_drag(cell(EQ, HELMET), cell(EQ, CHEST), "шлем в нагрудник", "Отказ:")
	await refused_drag(cell(EQ, SHIELD), cell(EQ, W2), "щит в оружие 2", "Отказ:")
	# Шаг 13: герой тестовой сцены — воин; в рюкзаке есть и чужое оружие (лук, посох). Чужое не надевается,
	# причина в статусе называет класс предмета.
	var foreign = probe.FindBackpackByClass(T_WEAPON, false)
	ok(foreign >= 0, "в рюкзаке есть оружие чужого класса: %s" % (probe.BaseOf(foreign) if foreign >= 0 else ""))
	await refused_drag(cell(BP, foreign), cell(EQ, W2), "чужое оружие в оружие 2", "Не тот класс:")
	var w = probe.FindBackpackByClass(T_WEAPON, true)
	await refused_drag(cell(BP, w), cell(EQ, SHIELD), "оружие в щит", "Отказ:")
	# курсор показывает запрет над неподходящей ячейкой
	var shield_cell = cell(EQ, SHIELD)
	var data = null
	mouse_move(center(cell(BP, w)), false)
	await frames(2)
	mouse_button(center(cell(BP, w)), true)
	await frames(2)
	for i in range(1, 9):
		mouse_move(center(cell(BP, w)).lerp(center(shield_cell), i / 8.0), true)
		await frames(1)
	data = root.gui_get_drag_data()
	ok(data != null and not shield_cell._can_drop_data(Vector2.ZERO, data), "фильтр щита отвергает оружие заранее")
	ok(cell(EQ, W2)._can_drop_data(Vector2.ZERO, data), "фильтр оружия 2 принимает оружие")
	mouse_button(center(shield_cell), false)
	await frames(3)
	await park()

func check_backpack_order():
	# на занятую ячейку — поменять местами
	var a = probe.BackpackKey(0)
	var b = probe.BackpackKey(3)
	var n = probe.Count()
	begin()
	await drag(center(cell(BP, 0)), center(cell(BP, 3)))
	ok(probe.BackpackKey(0) == b and probe.BackpackKey(3) == a and probe.Count() == n, "ячейки 0 и 3 поменялись")
	await tooltip_after_drop(cell(BP, 3), probe.BaseOf(3), "перестановка")
	ok(s.get_node("Tooltip").get_node("Box/Compare").visible, "у предмета рюкзака после переноса есть сравнение")
	ok(s.StatusText == "Предметы в рюкзаке поменялись местами.", "статус: " + s.StatusText)
	expect("перестановка в рюкзаке", 0, 1)
	await park()
	# на пустую ячейку — в конец
	var k1 = probe.BackpackKey(1)
	var k2 = probe.BackpackKey(2)
	begin()
	await drag(center(cell(BP, 1)), center(cell(BP, 19)))
	ok(probe.BackpackKey(n - 1) == k1 and probe.BackpackKey(1) == k2 and probe.Count() == n, "ячейка 1 ушла в конец")
	ok(s.StatusText.contains("в конец"), "статус: " + s.StatusText)
	expect("в конец рюкзака", 0, 1)
	await park()
	# последний на пустую — уже в конце, ничего
	begin()
	await drag(center(cell(BP, n - 1)), center(cell(BP, 19)))
	ok(probe.BackpackKey(n - 1) == k1, "последний остался последним")
	ok(s.StatusText.contains("последний"), "статус: " + s.StatusText)
	expect("последний в конец", 0, 0)
	await park()

func check_full():
	begin()
	t.get_node("Layout/Footer/Box/Bar/Fill").emit_signal("pressed")
	await frames(2)
	ok(probe.IsFull(), "рюкзак полон")
	# изменение модели не через экран: ячейки обновились, сигналов наружу нет
	expect("наполнить кнопкой сцены", 0, 0)
	ok(s.BackpackCountText.contains("20 из 20"), "счётчик: " + s.BackpackCountText)
	await shot("inv_full.png")
	# снять двойным щелчком некуда
	var before = probe.Snapshot()
	begin()
	await double_click(center(cell(EQ, CHEST)))
	ok(s.StatusText == "Отказ: рюкзак полон, снять предмет некуда.", "отказ при снятии: " + s.StatusText)
	ok(probe.Snapshot() == before, "при отказе модель та же")
	expect("снять в полный рюкзак", 0, 0)
	await shot("inv_full_refusal.png")
	await park()
	# перетащить на ячейку с неподходящим предметом: в конец нельзя
	var other = probe.FindBackpackNot(T_SHIELD)
	await refused_drag(cell(EQ, SHIELD), cell(BP, other), "щит в полный рюкзак", "Отказ: рюкзак полон")
	# а обмен в полном рюкзаке работает
	var helm = probe.FindBackpack(T_HELMET)
	var hk = probe.BackpackKey(helm)
	var ek = probe.EquipKey(HELMET)
	begin()
	await drag(center(cell(EQ, HELMET)), center(cell(BP, helm)))
	ok(probe.EquipKey(HELMET) == hk and probe.BackpackKey(helm) == ek, "обмен в полном рюкзаке")
	expect("обмен в полном рюкзаке", 1, 1)
	await park()
	# и надеть в пустое место из полного рюкзака
	var boots = probe.FindBackpack(T_BOOTS)
	begin()
	await double_click(center(cell(BP, boots)))
	ok(not probe.IsFull(), "после надевания в рюкзаке есть место")
	expect("надеть из полного", 1, 1)
	await park()

func check_reset():
	begin()
	t.get_node("Layout/Footer/Box/Bar/Reset").emit_signal("pressed")
	await frames(2)
	ok(probe.Mismatch() == "", "после сброса экран совпадает с новым профилем: " + probe.Mismatch())
	ok(t.EquipmentSignals == 0 and t.BackpackSignals == 0, "счётчики сцены обнулены")
	ok(probe.Count() == 14 and probe.EquipKey(W1) != 0, "новый профиль как при запуске")
	# после сброса экран работает со новым профилем
	eq_signals = 0
	bp_signals = 0
	var boots = probe.FindBackpack(T_BOOTS)
	begin()
	await double_click(center(cell(BP, boots)))
	ok(probe.EquipKey(BOOTS) != 0, "после сброса двойной щелчок надевает")
	expect("после сброса", 1, 1)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
