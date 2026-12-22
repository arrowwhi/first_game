extends SceneTree

# Проверка экрана магазина шага 10 синтетическим вводом мышью.
# Запуск из корня репозитория: godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл>
# Проба не нужна: всё видно через ShopScreenTest и ShopScreen.
const Mouse := preload("res://checks/common/mouse.gd")

var out_dir := checks_tmp("shots") + "/"
const STOCK := 0
const BP := 1

var t        # ShopScreenTest
var scr      # ShopScreen
var tip      # ItemTooltip
var prices: Resource
var passed := 0
var failed := 0
var windowed := false
var bought := []
var sold := []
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

func shot(name: String):
	if not windowed:
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir + name)
	print("  shot ", out_dir + name)

func digits(s: String) -> int:
	var out := ""
	for ch in s:
		if ch in "0123456789":
			out += ch
	return int(out) if out != "" else -1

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

func mouse_move(pos: Vector2, held := false):
	var e := InputEventMouseMotion.new()
	e.relative = pos - last_mouse
	last_mouse = pos
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	if held:
		e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func hover(c):
	# Уходим в пустой угол и возвращаемся: так ячейка точно получит вход курсора.
	mouse_move(Vector2(5, 5))
	await frames(2)
	mouse_move(center(c))
	await frames(3)

func double_click(c):
	var p := center(c)
	mouse_move(p)
	await frames(1)
	mouse_button(p, true)
	await frames(1)
	mouse_button(p, false)
	await frames(1)
	mouse_button(p, true, true)
	await frames(1)
	mouse_button(p, false)
	await frames(3)

func drag(from_c, to_c) -> bool:
	var a := center(from_c)
	var b := center(to_c)
	mouse_move(a)
	await frames(2)
	mouse_button(a, true)
	await frames(2)
	var started := false
	for i in range(1, 9):
		mouse_move(a.lerp(b, i / 8.0), true)
		await frames(1)
		if root.gui_is_dragging():
			started = true
	mouse_button(b, false)
	await frames(3)
	return started

# «sword/3/Rare[...]» → [база, уровень, редкость]
func parse(print_str: String) -> Array:
	var head := print_str.split("[")[0]
	var p := head.split("/")
	return [p[0], int(p[1]), p[2]]

func mult(rarity: String) -> float:
	match rarity:
		"Common": return prices.CommonMultiplier
		"Uncommon": return prices.UncommonMultiplier
		"Rare": return prices.RareMultiplier
		"Epic": return prices.EpicMultiplier
	return -1.0

# Независимый пересчёт по формуле из заметки «Магазин и цены» и числам price_rules.tres.
func buy_price(print_str: String) -> int:
	var d := parse(print_str)
	var raw: float = prices.BasePrice * mult(d[2]) * (1.0 + prices.LevelGrowth * (d[1] - 1))
	return int(floor(raw + 0.5 + 1e-6))

func sell_price(print_str: String) -> int:
	return int(floor(buy_price(print_str) * prices.SellFraction + 1e-6))

func bp_prints() -> PackedStringArray:
	return t.BackpackPrint.split(";", false)

func stock_prints() -> PackedStringArray:
	return t.StockPrint.split(";", false)

func _start():
	windowed = DisplayServer.get_name() != "headless"
	root.size = Vector2i(1152, 648)
	Input.use_accumulated_input = false
	prices = load("res://data/progression/price_rules.tres")
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var save_existed := FileAccess.file_exists(user_save)
	var save_before := FileAccess.get_file_as_string(user_save) if save_existed else ""

	change_scene_to_file("res://features/dev_tools/shop_screen_test.tscn")
	await frames(6)
	t = current_scene
	scr = t.Screen
	tip = scr.Tooltip
	scr.connect("ItemBought", func(p): bought.append(p))
	scr.connect("ItemSold", func(p): sold.append(p))

	print("== Числа данных")
	ok(prices.BasePrice == 100 and is_equal_approx(prices.LevelGrowth, 0.25) and is_equal_approx(prices.SellFraction, 0.25), "price_rules: база 100, рост 0,25, продажа 0,25")
	ok(is_equal_approx(prices.CommonMultiplier, 1) and is_equal_approx(prices.UncommonMultiplier, 2) and is_equal_approx(prices.RareMultiplier, 4) and is_equal_approx(prices.EpicMultiplier, 8), "множители 1/2/4/8")
	ok(load("res://data/progression/shop_rules.tres").StockSize == 6, "shop_rules: ассортимент 6")

	await check_start()
	await check_tooltips()
	await check_buy_double_click()
	await check_not_enough_gold()
	await check_backpack_full()
	await check_sell_double_click()
	await check_sell_drag()
	await check_buy_drag()
	await check_restock()
	await check_foreign_drag()
	await check_stale_drag()

	# Одна проверка при любом состоянии настоящего сохранения: число проверок не зависит от того, есть ли файл.
	ok(FileAccess.file_exists(user_save) == save_existed and (not save_existed or FileAccess.get_file_as_string(user_save) == save_before),
		"user://save.json не создан, не удалён и не изменился (был: %s)" % save_existed)
	print("ИТОГ: проверок %d, провалов %d" % [passed + failed, failed])
	quit(0 if failed == 0 else 1)

func check_start():
	print("== Начало")
	ok(scr.StockCellCount == 6, "ячеек магазина 6")
	ok(scr.BackpackCellCount == 20, "ячеек рюкзака 20 (Backpack.Capacity)")
	ok(t.StockCount == 6, "ассортимент заполнен при входе: 6 товаров")
	var all_filled := true
	for i in 6:
		all_filled = all_filled and scr.StockCell(i).HasItem
	ok(all_filled, "все 6 ячеек магазина с предметом")
	ok(t.BackpackCount == 5 and scr.BackpackCell(4).HasItem and not scr.BackpackCell(5).HasItem, "в рюкзаке 5 предметов")
	ok(scr.Gold.Text == "300" and t.GoldAmount == 300, "золото 300: " + scr.Gold.Text)
	ok(root.get_visible_rect().encloses(scr.BackpackCell(19).get_global_rect()), "рюкзак в окне")
	ok(root.get_visible_rect().encloses(scr.StockCell(5).get_global_rect()), "магазин в окне")
	var levels_ok := true
	for p in stock_prints():
		levels_ok = levels_ok and parse(p)[1] == 1
	ok(levels_ok, "уровень товаров 1: открыта только ступень 1")
	# Без обновления ассортимент не меняется: ни от времени, ни от золота.
	var before = t.StockPrint
	await frames(30)
	t.GiveGold()
	await frames(2)
	ok(t.StockPrint == before, "ассортимент не изменился без обновления (30 кадров и «Дать золото»)")
	ok(t.GoldAmount == 800 and scr.Gold.Text == "800", "«Дать золото» +500 → 800")
	await shot("01_start.png")

func check_tooltips():
	print("== Подсказка")
	var sp: String = stock_prints()[0]
	await hover(scr.StockCell(0))
	ok(tip.visible, "наведение на товар показывает подсказку")
	var row = tip.get_node("Box/Price")
	ok(row.visible and row.Caption == "Покупка", "строка цены «Покупка»: " + str(row.Caption))
	ok(digits(row.Value) == buy_price(sp) and scr.StockPrice(0) == buy_price(sp), "цена покупки %s = %d (%s)" % [row.Value, buy_price(sp), sp])
	ok(tip.get_node("Box/Compare").visible, "у товара есть сравнение с надетым")
	await shot("02_tooltip_buy.png")

	var bpp: String = bp_prints()[0]
	await hover(scr.BackpackCell(0))
	ok(tip.visible, "наведение на предмет рюкзака показывает подсказку")
	row = tip.get_node("Box/Price")
	ok(row.Caption == "Продажа", "строка цены «Продажа»: " + str(row.Caption))
	ok(digits(row.Value) == sell_price(bpp) and scr.BackpackSellPrice(0) == sell_price(bpp), "цена продажи %s = %d (%s)" % [row.Value, sell_price(bpp), bpp])
	await shot("03_tooltip_sell.png")
	mouse_move(Vector2(5, 5))
	await frames(2)
	ok(not tip.visible, "уход курсора прячет подсказку")

func cheapest_stock() -> int:
	var best := -1
	var prints := stock_prints()
	for i in prints.size():
		if best < 0 or buy_price(prints[i]) < buy_price(prints[best]):
			best = i
	return best

func check_buy_double_click():
	print("== Покупка двойным щелчком")
	var i := cheapest_stock()
	var prints := stock_prints()
	var item: String = prints[i]
	var price := buy_price(item)
	var gold0: int = t.GoldAmount
	var bp0: int = t.BackpackCount
	ok(price <= gold0, "золота хватает: %d ≤ %d" % [price, gold0])
	await double_click(scr.StockCell(i))
	ok(t.GoldAmount == gold0 - price, "золото %d → %d (цена %d)" % [gold0, t.GoldAmount, price])
	ok(scr.Gold.Text.replace("\u00a0", "") == str(gold0 - price), "GoldLabel обновился: " + scr.Gold.Text)
	ok(t.BackpackCount == bp0 + 1 and bp_prints()[bp0] == item, "предмет в конце рюкзака")
	ok(scr.BackpackCell(bp0).HasItem, "ячейка рюкзака %d показывает предмет" % bp0)
	prints.remove_at(i)
	ok(stock_prints() == prints and t.StockCount == 5, "товар ушёл из ассортимента, остальные на месте")
	ok(not scr.StockCell(5).HasItem, "последняя ячейка магазина пуста")
	ok(bought == [price] and t.BoughtCount == 1 and t.LastBoughtPrice == price, "сигнал ItemBought(%d)" % price)
	ok(scr.LastPurchaseResult == 1 and scr.MessageText.begins_with("Куплено"), "сообщение: " + scr.MessageText)

func check_not_enough_gold():
	print("== Не хватает золота")
	var i := cheapest_stock()
	var item: String = stock_prints()[i]
	var price := buy_price(item)
	t.SpendGoldDownTo(price - 1)
	await frames(2)
	var gold0: int = t.GoldAmount
	var stock0 = t.StockPrint
	var bp0 = t.BackpackPrint
	var n0 := bought.size()
	ok(gold0 == price - 1, "золота на 1 меньше цены: %d" % gold0)
	await double_click(scr.StockCell(i))
	ok(scr.LastPurchaseResult == 3, "итог NotEnoughGold (3): %d" % scr.LastPurchaseResult)
	ok(scr.MessageText.begins_with("Не хватает золота"), "причина на экране: " + scr.MessageText)
	ok(t.GoldAmount == gold0 and t.StockPrint == stock0 and t.BackpackPrint == bp0, "ничего не изменилось")
	ok(bought.size() == n0, "сигнала покупки нет")
	ok(scr.Gold.Short, "золото красное, пока под курсором товар не по карману")
	await shot("04_not_enough_gold.png")
	mouse_move(Vector2(5, 5))
	await frames(2)
	ok(not scr.Gold.Short, "курсор ушёл — золото снова обычного цвета")

func check_backpack_full():
	print("== Полный рюкзак")
	t.GiveGold()
	t.GiveGold()
	t.FillBackpack()
	await frames(2)
	ok(t.BackpackCount == 20 and scr.BackpackCell(19).HasItem, "рюкзак полон: 20 / 20")
	var gold0: int = t.GoldAmount
	var stock0 = t.StockPrint
	var bp0 = t.BackpackPrint
	var n0 := bought.size()
	var i := cheapest_stock()
	ok(buy_price(stock_prints()[i]) <= gold0, "золота хватает, мешает только рюкзак")
	var started := await drag(scr.StockCell(i), scr.BackpackCell(10))
	ok(started, "перетаскивание товара началось")
	ok(scr.LastPurchaseResult == 4, "итог BackpackFull (4): %d" % scr.LastPurchaseResult)
	ok(scr.MessageText.begins_with("Рюкзак полон"), "причина на экране: " + scr.MessageText)
	ok(t.GoldAmount == gold0 and t.StockPrint == stock0 and t.BackpackPrint == bp0, "ничего не изменилось")
	ok(bought.size() == n0, "сигнала покупки нет")
	# Двойной щелчок даёт тот же отказ.
	await double_click(scr.StockCell(i))
	ok(scr.LastPurchaseResult == 4 and t.BackpackPrint == bp0, "двойной щелчок: тот же отказ")
	await shot("05_backpack_full.png")

func check_sell_double_click():
	print("== Продажа двойным щелчком")
	var prints := bp_prints()
	var item: String = prints[0]
	var price := sell_price(item)
	var gold0: int = t.GoldAmount
	var stock0 = t.StockPrint
	await double_click(scr.BackpackCell(0))
	ok(t.GoldAmount == gold0 + price, "золото %d → %d (+%d = четверть %d)" % [gold0, t.GoldAmount, price, buy_price(item)])
	prints.remove_at(0)
	ok(bp_prints() == prints and t.BackpackCount == 19, "предмет ушёл из рюкзака, остальные сдвинулись")
	ok(t.StockPrint == stock0, "проданное в ассортимент не попало")
	ok(sold == [price] and t.SoldCount == 1 and t.LastSoldPrice == price, "сигнал ItemSold(%d)" % price)
	ok(scr.MessageText.begins_with("Продано"), "сообщение: " + scr.MessageText)

func check_sell_drag():
	print("== Продажа перетаскиванием")
	var prints := bp_prints()
	var item: String = prints[2]
	var price := sell_price(item)
	var gold0: int = t.GoldAmount
	var started := await drag(scr.BackpackCell(2), scr.StockCell(5))
	ok(started, "перетаскивание предмета рюкзака началось")
	ok(t.GoldAmount == gold0 + price, "золото +%d" % price)
	prints.remove_at(2)
	ok(bp_prints() == prints, "предмет 2 ушёл из рюкзака")
	ok(sold.size() == 2 and sold[1] == price, "второй сигнал ItemSold(%d)" % price)
	# В рюкзак из рюкзака не бросают: фильтр ячейки, ничего не меняется.
	var bp0 = t.BackpackPrint
	var gold1: int = t.GoldAmount
	await drag(scr.BackpackCell(0), scr.BackpackCell(1))
	ok(t.BackpackPrint == bp0 and t.GoldAmount == gold1, "перенос внутри рюкзака ничего не делает")

func check_buy_drag():
	print("== Покупка перетаскиванием")
	var prints := stock_prints()
	var i := cheapest_stock()
	var item: String = prints[i]
	var price := buy_price(item)
	var gold0: int = t.GoldAmount
	var bp_n: int = t.BackpackCount
	var started := await drag(scr.StockCell(i), scr.BackpackCell(19))
	ok(started, "перетаскивание товара началось")
	ok(scr.LastPurchaseResult == 1, "итог Bought")
	ok(t.GoldAmount == gold0 - price and t.BackpackCount == bp_n + 1 and bp_prints()[bp_n] == item, "куплено за %d, предмет в конце рюкзака" % price)
	prints.remove_at(i)
	ok(stock_prints() == prints, "товар ушёл из ассортимента")
	ok(bought.size() == 2 and bought[1] == price, "второй сигнал ItemBought(%d)" % price)

func check_restock():
	print("== Обновление ассортимента")
	var before = t.StockPrint
	ok(t.StockCount == 4, "до обновления 4 товара")
	t.get_node("DevBar/Restock").emit_signal("pressed")
	await frames(2)
	ok(t.StockCount == 6, "после «Обновить ассортимент» снова 6")
	ok(t.StockPrint != before, "ассортимент сменился")
	var all_filled := true
	for i in 6:
		all_filled = all_filled and scr.StockCell(i).HasItem
	ok(all_filled, "все 6 ячеек показывают новые товары")
	var after = t.StockPrint
	await frames(20)
	ok(t.StockPrint == after, "без нового обновления ассортимент тот же")
	await hover(scr.StockCell(0))
	await shot("06_after_restock.png")
	mouse_move(Vector2(5, 5))
	await frames(2)


func snapshot() -> Array:
	return [t.GoldAmount, t.StockPrint, t.BackpackPrint, bought.size(), sold.size(), scr.MessageText, scr.LastPurchaseResult]

# Ячейка другого экрана с пересекающимся адресом: у экрана экипировки контейнер 0 — места, (0, 4) — шлем.
func check_foreign_drag():
	print("== Перетаскивание из чужой ячейки")
	t.GiveGold()
	await frames(2)
	var helmet_slot := 4
	var helmet: String = t.EquippedPrint(helmet_slot)
	ok(helmet.begins_with("iron_helmet"), "шлем надет: " + helmet)
	ok(t.StockCount == 6 and t.BackpackCount < t.BackpackCapacity, "товар (0, 4) есть, в рюкзаке есть место")
	ok(t.GoldAmount >= buy_price(t.StockItemPrint(4)), "золота на товар 4 хватает: мешать может только фильтр")
	var foreign = t.AddForeignEquipmentCell(helmet_slot)
	await frames(2)
	ok(foreign.HasItem and foreign.Address == Vector2i(0, 4), "чужая ячейка (0, 4) со шлемом")
	var before := snapshot()
	var started := await drag(foreign, scr.BackpackCell(t.BackpackCount))
	ok(started, "перетаскивание из чужой ячейки началось")
	ok(snapshot() == before, "бросок в рюкзак магазина отклонён: золото, товары, рюкзак, сигналы, сообщение те же")
	ok(t.EquippedPrint(helmet_slot) == helmet, "шлем по-прежнему надет")
	# Тот же адрес, что у предмета рюкзака: (1, 0). Без проверки источника это была бы продажа.
	foreign.Address = Vector2i(1, 0)
	before = snapshot()
	started = await drag(foreign, scr.StockCell(0))
	ok(started, "перетаскивание из чужой ячейки с адресом (1, 0) началось")
	ok(snapshot() == before, "бросок на магазин отклонён: ничего не продано")
	t.remove_child(foreign)
	foreign.queue_free()
	await frames(2)

# Своя ячейка, но модель сменилась во время перетаскивания: по адресу лежит уже другой предмет.
func check_stale_drag():
	print("== Ассортимент сменился во время перетаскивания")
	var a := center(scr.StockCell(0))
	var b := center(scr.BackpackCell(t.BackpackCount))
	var item_before: String = t.StockItemPrint(0)
	mouse_move(a)
	await frames(2)
	mouse_button(a, true)
	await frames(2)
	var started := false
	for i in range(1, 5):
		mouse_move(a.lerp(b, i / 8.0), true)
		await frames(1)
		started = started or root.gui_is_dragging()
	ok(started, "перетаскивание товара 0 началось")
	t.Restock()
	await frames(2)
	ok(t.StockItemPrint(0) != item_before, "товар 0 сменился: " + t.StockItemPrint(0))
	var before := snapshot()
	for i in range(5, 9):
		mouse_move(a.lerp(b, i / 8.0), true)
		await frames(1)
	mouse_button(b, false)
	await frames(3)
	ok(snapshot() == before, "бросок отклонён: новый товар не куплен вместо старого")

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
