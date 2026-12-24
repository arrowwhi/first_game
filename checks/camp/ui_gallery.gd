extends SceneTree

# Проверка галереи общих виджетов. Запуск:
# godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл>
const Mouse := preload("res://checks/common/mouse.gd")

const EQ := 0
const BP := 1
const DEMO := 2
var out_dir := checks_tmp("shots") + "/"

var g
var probe
var theme: Theme
var passed := 0
var failed := 0
var clicks := []
var drops := []
var windowed := false

func _initialize():
	call_deferred("_start")

func ok(cond: bool, msg: String):
	if cond:
		passed += 1
		print("PASS ", msg)
	else:
		failed += 1
		print("FAIL ", msg)

func num(s: String) -> float:
	s = s.replace("\u2212", "-").replace(",", ".")
	var out := ""
	for ch in s:
		if ch in "-0123456789.":
			out += ch
	return float(out)

func near(a: float, b: float, eps := 0.051) -> bool:
	return abs(a - b) <= eps

func frames(n := 2):
	for i in n:
		await process_frame

func cell(x: int, y: int):
	return g.CellAt(Vector2i(x, y))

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

var last_mouse := Vector2.ZERO

func mouse_move(pos: Vector2, held: bool):
	var e := InputEventMouseMotion.new()
	# Godot копит relative движений с зажатой кнопкой и начинает перетаскивание после 10 px.
	e.relative = pos - last_mouse
	last_mouse = pos
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	if held:
		e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func drag(from_pos: Vector2, to_pos: Vector2, shot := "") -> bool:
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
	if shot != "" and windowed:
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(out_dir + shot)
	mouse_button(to_pos, false)
	await frames(3)
	return started

func click(pos: Vector2):
	mouse_move(pos, false)
	await frames(1)
	mouse_button(pos, true)
	await frames(1)
	mouse_button(pos, false)
	await frames(2)

func rarity_color(key: String) -> Color:
	return theme.get_color(key, "ItemColors")

func find_bp(slot: int, skip := -1) -> int:
	for i in g.BackpackCount:
		if i == skip:
			continue
		var d = probe.Describe(cell(BP, i))
		if d.get("slot", 0) == slot:
			return i
	return -1

func prices(c) -> int:
	return probe.SellPrice(c, g.get("_basePrice"), g.get("_priceLevelGrowth"), g.get("_commonPrice"),
		g.get("_uncommonPrice"), g.get("_rarePrice"), g.get("_epicPrice"), g.get("_sellFraction"))

func _start():
	windowed = DisplayServer.get_name() != "headless"
	root.size = Vector2i(1152, 648)
	Input.use_accumulated_input = false
	theme = load("res://shared/ui/ui_theme.tres")
	change_scene_to_file("res://features/dev_tools/ui_gallery_test.tscn")
	await frames(5)
	g = current_scene
	probe = load("res://features/dev_tools/probes/GalleryProbe.cs").new()
	root.add_child(probe)
	ok(root.get_visible_rect().encloses(cell(BP, 19).get_global_rect()), "рюкзак в окне")

	for x in [EQ, BP, DEMO]:
		var count = 7 if x == EQ else (20 if x == BP else 4)
		for i in count:
			var y = i + 1 if x == EQ else i
			var c = cell(x, y)
			c.connect("Clicked", func(a): clicks.append(a))
			c.connect("Dropped", func(f, t): drops.append([f, t]))

	await check_cells()
	await check_tooltip()
	await check_click()
	await check_drags()
	print("ИТОГ: проверок %d, провалов %d" % [passed + failed, failed])
	quit(0 if failed == 0 else 1)

func check_cells():
	# 16 предметов в рюкзаке, все редкости; рамка цвета редкости, уровень.
	ok(g.BackpackCount == 16, "в рюкзаке 16 предметов, есть %d" % g.BackpackCount)
	var seen := {}
	for i in 20:
		var c = cell(BP, i)
		var d = probe.Describe(c)
		if i < g.BackpackCount:
			ok(c.HasItem, "ячейка %d с предметом" % i)
			seen[d["rarity"]] = true
			ok(c.BorderColor == rarity_color(d["rarity_key"]), "ячейка %d: рамка цвета %s" % [i, d["rarity_key"]])
			ok(c.get_node("Level").text == str(d["level"]) and c.get_node("Level").visible, "ячейка %d: уровень %s" % [i, d["level"]])
			var icon: TextureRect = c.get_node("IconBox/Icon")
			ok(icon.visible and icon.texture != null and not c.get_node("Letter").visible, "ячейка %d: значок вместо буквы" % i)
		else:
			ok(not c.HasItem, "ячейка %d пуста" % i)
			ok(c.BorderColor == theme.get_color("empty_border", "ItemColors"), "ячейка %d: рамка пустой" % i)
			ok(not c.get_node("Level").visible and not c.get_node("Letter").visible and not c.get_node("IconBox/Icon").visible, "ячейка %d: без уровня, буквы и значка" % i)
	ok(seen.size() == 4, "в рюкзаке все четыре редкости: %s" % [seen.keys()])
	# пустое место снаряжения с подписью
	var chest = cell(EQ, 5)
	ok(not chest.HasItem and chest.get_node("EmptyHint").visible and chest.get_node("EmptyHint").text == "Нагрудник", "пустой нагрудник с подписью")
	# показательные ячейки
	ok(cell(DEMO, 1).Selected and cell(DEMO, 1).get_node("Selection").visible, "выделенная ячейка")
	ok(cell(DEMO, 2).Disabled and cell(DEMO, 2).get_node("Shade").visible, "недоступная ячейка затемнена")
	ok(not cell(DEMO, 0).HasItem and cell(DEMO, 0).get_node("EmptyHint").text == "Пусто", "пустая показательная ячейка")

# Есть ли в сравнении и прибавка, и убыль (с тем же округлением до 0,1 и процентами, что у строк подсказки).
func compare_has_both(cmp) -> bool:
	var values := []
	for p in cmp["props"]:
		values.append(p[1])
	for s in cmp["stats"]:
		values.append(s[2] * 100.0 if (s[1] == 2 or s[0] in [16, 17, 18, 19, 20]) else s[2])
	var better := false
	var worse := false
	for v in values:
		var r = snappedf(v, 0.1)
		better = better or r > 0
		worse = worse or r < 0
	return better and worse

func check_tooltip():
	var tip = g.get_node("Tooltip")
	# предмет с бонусами и надетым того же типа: шлем (надет редкий шлем) или щит (надет необычный щит).
	# Берётся первый, у которого в сравнении есть и «лучше», и «хуже»; нет такого — первый шлем с бонусами.
	# Что лежит в рюкзаке, зависит от числа баз в справочнике (база по кругу), поэтому шлем не единственный кандидат.
	var idx := -1
	var eq_of := {3: 4, 2: 3}
	var eq_cell = cell(EQ, 4)
	for i in g.BackpackCount:
		var d = probe.Describe(cell(BP, i))
		if eq_of.has(d.get("slot", 0)) and d["affixes"].size() > 0:
			if idx < 0 and d["slot"] == 3:
				idx = i
			if compare_has_both(probe.Compare(cell(BP, i), cell(EQ, eq_of[d["slot"]]))):
				idx = i
				break
	if idx < 0:
		idx = find_bp(3)
	ok(idx >= 0, "в рюкзаке есть шлем или щит")
	eq_cell = cell(EQ, eq_of[probe.Describe(cell(BP, idx))["slot"]])
	var c = cell(BP, idx)
	var d = probe.Describe(c)
	g.ShowTooltipFor(Vector2i(BP, idx))
	await frames(2)
	ok(tip.visible, "подсказка видна")
	var base_name = load("res://data/items/bases/%s.tres" % d["base"]).DisplayName
	ok(tip.get_node("Box/Name").text == base_name, "название %s" % base_name)
	ok(tip.get_node("Box/Name").get_theme_color("font_color") == rarity_color(d["rarity_key"]), "название цветом редкости")
	ok(tip.get_node("Box/Info").text.contains("ур.\u00A0%d" % d["level"]), "уровень в подписи: " + tip.get_node("Box/Info").text)
	var props = tip.get_node("Box/Properties").get_children()
	ok(props.size() == d["props"].size(), "строк свойств %d" % props.size())
	for k in min(props.size(), d["props"].size()):
		ok(near(num(props[k].Value), d["props"][k][1]), "свойство %s: %s против %f" % [props[k].Caption, props[k].Value, d["props"][k][1]])
	var affs = tip.get_node("Box/Affixes").get_children()
	ok(affs.size() == d["affixes"].size(), "строк бонусов %d" % affs.size())
	for k in min(affs.size(), d["affixes"].size()):
		var a = d["affixes"][k]
		var shown = a[3] * 100.0 if (a[2] == 2 or a[1] in [16, 17, 18, 19, 20]) else a[3]
		var aname = load("res://data/items/affixes/%s.tres" % a[0]).DisplayName
		ok(affs[k].Caption == aname, "бонус %s назван %s" % [a[0], affs[k].Caption])
		ok(near(num(affs[k].Value), shown), "бонус %s: %s против %f" % [a[0], affs[k].Value, shown])
	var price_row = tip.get_node("Box/Price")
	ok(price_row.visible and int(num(price_row.Value)) == prices(c), "цена %s против PriceRules %d" % [price_row.Value, prices(c)])
	# сравнение с надетым того же типа
	var cmp = probe.Compare(c, eq_cell)
	ok(cmp["has_equipped"], "надет предмет того же типа")
	var rows = tip.get_node("Box/Compare/CompareRows").get_children() + tip.get_node("Box/Compare/CompareStats").get_children()
	ok(tip.get_node("Box/AffixesTitle").visible == (d["affixes"].size() > 0) and tip.get_node("Box/AffixesTitle").text == "Бонусы", "подзаголовок «Бонусы» у бонусов")
	ok(tip.get_node("Box/Compare/CompareStatsTitle").visible, "подзаголовок «Бонусы» в сравнении")
	ok(tip.get_node("Box/Compare/CompareRows").get_child_count() == cmp["props"].size() and tip.get_node("Box/Compare/CompareStats").get_child_count() == cmp["stats"].size(), "в сравнении свойства и бонусы раздельно")
	ok(tip.get_node("Box/Compare").visible, "блок сравнения виден")
	ok(rows.size() == cmp["props"].size() + cmp["stats"].size(), "строк сравнения %d" % rows.size())
	var expected := []
	for p in cmp["props"]:
		expected.append(p[1])
	for s in cmp["stats"]:
		expected.append(s[2] * 100.0 if (s[1] == 2 or s[0] in [16, 17, 18, 19, 20]) else s[2])
	var signs := {}
	for k in min(rows.size(), expected.size()):
		var v = num(rows[k].Value)
		ok(near(v, expected[k]), "сравнение %s: %s против %f" % [rows[k].Caption, rows[k].Value, expected[k]])
		var col = rows[k].get_node("Value").get_theme_color("font_color")
		var r = snappedf(expected[k], 0.1)
		var want = "better" if r > 0 else ("worse" if r < 0 else "same")
		signs[want] = true
		ok(col == theme.get_color(want, "ItemColors"), "цвет %s у %s" % [want, rows[k].Value])
		if r > 0:
			ok(rows[k].Value.begins_with("+"), "плюс у %s" % rows[k].Value)
		elif r < 0:
			ok(rows[k].Value.begins_with("\u2212"), "минус у %s" % rows[k].Value)
	print("знаки сравнения: ", signs.keys())
	ok(signs.has("better") and signs.has("worse"), "в сравнении есть и лучше, и хуже")
	ok(root.get_visible_rect().encloses(tip.get_global_rect()), "подсказка внутри окна")
	if windowed:
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(out_dir + "check_tooltip.png")
	# надетый предмет: без сравнения
	g.ShowTooltipFor(Vector2i(EQ, 1))
	await frames(1)
	ok(tip.visible and not tip.get_node("Box/Compare").visible, "у надетого нет сравнения")
	g.ShowTooltipFor(Vector2i(BP, 19))
	await frames(1)
	ok(not tip.visible, "пустая ячейка прячет подсказку")
	# наведение мышью
	mouse_move(center(cell(BP, 0)), false)
	await frames(3)
	ok(tip.visible, "наведение показывает подсказку")
	mouse_move(Vector2(1100, 620), false)
	await frames(3)
	ok(not tip.visible, "уход курсора прячет подсказку")

func check_click():
	clicks.clear()
	await click(center(cell(BP, 2)))
	ok(clicks.size() == 1 and clicks[0] == Vector2i(BP, 2), "Clicked с адресом (1, 2): %s" % [clicks])
	ok(cell(BP, 2).Selected, "щелчок выделил ячейку")
	ok(not g.get("_sellButton").disabled, "кнопка «Продать» доступна")
	clicks.clear()
	await click(center(cell(DEMO, 2)))
	ok(clicks.size() == 0, "недоступная ячейка не шлёт Clicked")
	await click(center(cell(BP, 2)))
	ok(not cell(BP, 2).Selected, "повторный щелчок снял выделение")

	# нажатие без отпускания щелчком не считается
	clicks.clear()
	var p3 = center(cell(BP, 3))
	mouse_move(p3, false)
	await frames(1)
	mouse_button(p3, true)
	await frames(2)
	ok(clicks.size() == 0, "нажатие ещё не Clicked")
	mouse_button(p3, false)
	await frames(2)
	ok(clicks.size() == 1, "отпускание дало ровно один Clicked: %s" % [clicks])
	ok(cell(BP, 3).Selected, "щелчок выделил ячейку 3")

	# двойной щелчок: один Clicked от первого, DoubleClicked от второго, выделение не снимается
	var dbl := []
	cell(BP, 3).connect("DoubleClicked", func(a): dbl.append(a))
	await click(p3) # снять выделение
	ok(not cell(BP, 3).Selected, "выделение снято перед двойным щелчком")
	clicks.clear()
	mouse_button(p3, true)
	await frames(1)
	mouse_button(p3, false)
	await frames(1)
	mouse_button(p3, true, true)
	await frames(1)
	mouse_button(p3, false)
	await frames(2)
	ok(clicks.size() == 1, "двойной щелчок дал один Clicked: %s" % [clicks])
	ok(dbl.size() == 1 and dbl[0] == Vector2i(BP, 3), "DoubleClicked с адресом: %s" % [dbl])
	ok(cell(BP, 3).Selected, "двойной щелчок не снял выделение")
	ok(g.LastResult.begins_with("Двойной щелчок"), "статус: " + g.LastResult)

	# отпускание вне ячейки — не щелчок
	clicks.clear()
	mouse_button(center(cell(BP, 4)), true)
	await frames(1)
	mouse_button(Vector2(1100, 620), false)
	await frames(2)
	ok(clicks.size() == 0, "отпускание вне ячейки не Clicked")

	# перетаскивание выделенной ячейки с отменой над неподходящей ячейкой: ни одного Clicked, выделение то же
	var wrong := -1
	if probe.Describe(cell(BP, 3))["slot"] != 3:
		clicks.clear()
		drops.clear()
		var n = g.BackpackCount
		var started = await drag(p3, center(cell(EQ, 4)))
		ok(started, "перетаскивание выделенной ячейки началось")
		ok(clicks.size() == 0 and drops.size() == 0, "отменённое перетаскивание: Clicked %d, Dropped %d" % [clicks.size(), drops.size()])
		ok(cell(BP, 3).Selected and g.BackpackCount == n, "выделение не изменилось после перетаскивания")
	else:
		print("  в ячейке 3 шлем: проверка отмены на шлеме пропущена")
	# перетаскивание невыделенной ячейки тоже не меняет выделение
	clicks.clear()
	await drag(center(cell(BP, 5)), Vector2(1100, 620))
	ok(clicks.size() == 0 and cell(BP, 3).Selected and not cell(BP, 5).Selected, "перетаскивание другой ячейки в пустоту: без Clicked, выделение то же")
	await click(p3) # снять выделение

func check_drags():
	# 1) рюкзак → пустой нагрудник
	var chest_idx = find_bp(4)
	var key = probe.ItemKey(cell(BP, chest_idx))
	var n = g.BackpackCount
	drops.clear()
	var started = await drag(center(cell(BP, chest_idx)), center(cell(EQ, 5)), "drag_in_progress.png")
	ok(started, "перетаскивание началось")
	ok(drops.size() == 1 and drops[0] == [Vector2i(BP, chest_idx), Vector2i(EQ, 5)], "Dropped (рюкзак %d → нагрудник): %s" % [chest_idx, drops])
	ok(probe.ItemKey(cell(EQ, 5)) == key, "нагрудник надет")
	ok(g.BackpackCount == n - 1, "в рюкзаке на один меньше")
	print("  ", g.LastResult)

	# 2) рюкзак → занятый шлем: обмен, прежний шлем встаёт в ту же ячейку
	var helm_idx = find_bp(3)
	var new_helm = probe.ItemKey(cell(BP, helm_idx))
	var old_helm = probe.ItemKey(cell(EQ, 4))
	n = g.BackpackCount
	drops.clear()
	await drag(center(cell(BP, helm_idx)), center(cell(EQ, 4)))
	ok(drops.size() == 1, "Dropped на занятый шлем")
	ok(probe.ItemKey(cell(EQ, 4)) == new_helm and probe.ItemKey(cell(BP, helm_idx)) == old_helm, "обмен шлемов")
	ok(g.BackpackCount == n, "число предметов не изменилось")
	ok(g.LastResult.begins_with("Обмен"), "статус: " + g.LastResult)

	# 3) снаряжение → пустая ячейка рюкзака: в конец рюкзака
	var sword = probe.ItemKey(cell(EQ, 1))
	n = g.BackpackCount
	await drag(center(cell(EQ, 1)), center(cell(BP, 19)))
	ok(not cell(EQ, 1).HasItem and probe.ItemKey(cell(BP, n)) == sword, "оружие снято в конец рюкзака")
	ok(g.BackpackCount == n + 1, "в рюкзаке на один больше")
	print("  ", g.LastResult)

	# 4) снаряжение → занятая ячейка рюкзака с подходящим предметом: обмен (шлемы обратно)
	var helm_cell = find_bp(3)
	var bp_helm = probe.ItemKey(cell(BP, helm_cell))
	var eq_helm = probe.ItemKey(cell(EQ, 4))
	n = g.BackpackCount
	await drag(center(cell(EQ, 4)), center(cell(BP, helm_cell)))
	ok(probe.ItemKey(cell(EQ, 4)) == bp_helm and probe.ItemKey(cell(BP, helm_cell)) == eq_helm and g.BackpackCount == n, "обмен шлема из снаряжения на ячейку рюкзака")
	print("  ", g.LastResult)

	# 5) несовместимое место: не шлем из рюкзака на шлем — ячейка не принимает
	var wrong := -1
	for i in g.BackpackCount:
		if probe.Describe(cell(BP, i))["slot"] != 3:
			wrong = i
			break
	var helm_now = probe.ItemKey(cell(EQ, 4))
	n = g.BackpackCount
	drops.clear()
	var st = await drag(center(cell(BP, wrong)), center(cell(EQ, 4)))
	ok(st, "перетаскивание неподходящего предмета началось")
	ok(drops.size() == 0, "шлем не принял чужой тип (нет Dropped)")
	ok(probe.ItemKey(cell(EQ, 4)) == helm_now and g.BackpackCount == n, "ничего не изменилось")

	# 6) недоступная ячейка не принимает и не отдаёт
	drops.clear()
	await drag(center(cell(BP, 0)), center(cell(DEMO, 2)))
	ok(drops.size() == 0 and g.BackpackCount == n, "недоступная ячейка не приняла")
	var st2 = await drag(center(cell(DEMO, 2)), center(cell(BP, 19)))
	ok(not st2, "из недоступной ячейки не тащится")
	# пустая ячейка не отдаёт
	var st3 = await drag(center(cell(BP, 19)), center(cell(EQ, 5)))
	ok(not st3 or g.BackpackCount == 20, "из пустой ячейки не тащится")

	# 7) переполнение: рюкзак полон, снимаем шлем на ячейку с неподходящим предметом
	while g.AddRandomItem():
		pass
	ok(g.BackpackCount == 20, "рюкзак полон")
	ok(g.LastResult == "Отказ: рюкзак полон.", "статус при добавлении: " + g.LastResult)
	var non_helm := -1
	for i in 20:
		if probe.Describe(cell(BP, i))["slot"] != 3:
			non_helm = i
			break
	helm_now = probe.ItemKey(cell(EQ, 4))
	var target_key = probe.ItemKey(cell(BP, non_helm))
	drops.clear()
	await drag(center(cell(EQ, 4)), center(cell(BP, non_helm)))
	ok(drops.size() == 1, "Dropped пришёл")
	ok(g.LastResult == "Отказ: рюкзак полон.", "отказ при переполнении: " + g.LastResult)
	ok(probe.ItemKey(cell(EQ, 4)) == helm_now and probe.ItemKey(cell(BP, non_helm)) == target_key and g.BackpackCount == 20, "при отказе ничего не изменилось")
	# а обмен при полном рюкзаке работает
	var helm_bp = find_bp(3)
	if helm_bp >= 0:
		var k2 = probe.ItemKey(cell(BP, helm_bp))
		await drag(center(cell(EQ, 4)), center(cell(BP, helm_bp)))
		ok(probe.ItemKey(cell(EQ, 4)) == k2 and probe.ItemKey(cell(BP, helm_bp)) == helm_now, "обмен при полном рюкзаке")

	# 8) продажа выделенного
	var gold = g.GoldAmount
	await click(center(cell(BP, 0)))
	var price = prices(cell(BP, 0))
	g.get("_sellButton").emit_signal("pressed")
	await frames(2)
	ok(g.GoldAmount == gold + price and g.BackpackCount == 19, "продажа: золото +%d" % price)
	ok(g.get("_gold").Text.replace("\u00A0", "") == str(gold + price), "GoldLabel: " + g.get("_gold").Text)
	if windowed:
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(out_dir + "check_end.png")

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
