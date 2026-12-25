extends SceneTree
# Значки предметов (assets/own/ui/item_icons/, набор game-icons.net):
#   данные    — у каждой базы и каждого именного из item_database.tres есть значок, он грузится и непустого размера,
#               у именного он свой, не базы; ItemDataCheck (шаг «Значки») проверяет то же внутри C#;
#   ячейка    — предмет любой базы показывает значок своей базы, а не букву; именной — свой значок; предмет базы,
#               которой нет в данных, — букву; уровень виден поверх значка; рамка — цвет редкости;
#   лагерь    — в экипировке, рюкзаке и магазине у каждого предмета значок, тот же, что даёт ItemDatabaseDef.IconFor;
#               подсказка показывает значок предмета; образ при перетаскивании несёт значок предмета;
#   HUD       — в заходе строка слотов оружия показывает значок базы оружия, сообщение о подборе — значок предмета;
#   снимки    — с ключом window: экипировка с рюкзаком (все редкости и именные), магазин и HUD захода в окне 1152×648
#               и в крупном окне (около 3456×2168 или сколько даёт экран), в CHECKS_TMP/item_icons/shots.
# Проба: app/probes/ItemIconProbe.cs. Сохранение — в CHECKS_TMP (путь Session подменён).
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s checks/items/item_icons.gd -- [window]
const Mouse := preload("res://checks/common/mouse.gd")
const CELL_SCRIPT := "res://shared/ui/ItemCell.cs"
const DB_PATH := "res://data/items/item_database.tres"
const BIG := Vector2i(3456, 2168)

var checks := 0
var failures := 0
var window := false
var shots_dir := ""
var last_mouse := Vector2.ZERO
var db: Resource
var probe: RefCounted

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond: print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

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
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("  снимок ", path)

func set_canvas(size: Vector2i) -> void:
	if window:
		DisplayServer.window_set_size(size)
	else:
		root.size = size
	await frames(4)

func mouse_button(pos: Vector2, pressed: bool) -> void:
	var e := InputEventMouseButton.new()
	e.button_index = MOUSE_BUTTON_LEFT
	e.pressed = pressed
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	if pressed:
		e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func mouse_move(pos: Vector2, held: bool) -> void:
	var e := InputEventMouseMotion.new()
	e.relative = pos - last_mouse
	last_mouse = pos
	e.position = Mouse.to_window(root, pos)
	e.global_position = e.position
	if held:
		e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func is_cell(n: Node) -> bool:
	return n.get_script() != null and n.get_script().resource_path == CELL_SCRIPT

# Все ячейки предметов под узлом, в порядке дерева.
func cells_under(n: Node, out: Array = []) -> Array:
	for c in n.get_children(true):
		if is_cell(c): out.append(c)
		cells_under(c, out)
	return out

func icon_of(c: Control) -> TextureRect:
	return c.get_node("IconBox/Icon")

func letter_of(c: Control) -> Label:
	return c.get_node("Letter")

func shows_icon(c: Control, tex: Texture2D) -> bool:
	return icon_of(c).visible and icon_of(c).texture == tex and tex != null and not letter_of(c).visible

func rarity_key(r: int) -> String:
	return ["", "common", "uncommon", "rare", "epic"][r]

# --- Данные ---

func check_data() -> void:
	print("== Данные")
	var bases: Array = db.Bases
	ok(bases.size() == 11, "баз в базе данных 11, есть %d" % bases.size())
	for b in bases:
		var tex: Texture2D = b.Icon
		ok(tex != null and tex.get_width() > 0 and tex.get_height() > 0,
			"база %s: значок %s, %s" % [b.Id, tex.resource_path if tex else "—", tex.get_size() if tex else Vector2.ZERO])
	var named: Array = db.NamedItems
	ok(named.size() == 6, "именных 6, есть %d" % named.size())
	for n in named:
		var tex: Texture2D = n.Icon
		ok(tex != null and tex.get_width() > 0 and tex != n.Base.Icon,
			"именной %s: свой значок %s, у базы %s — %s" % [n.Id, tex.resource_path if tex else "—", n.Base.Id, n.Base.Icon.resource_path])
	# Все значки разные: один рисунок на две вещи читался бы как одна вещь.
	var seen := {}
	for d in bases + named:
		seen[d.Icon] = true
	ok(seen.size() == bases.size() + named.size(), "все %d значков разные" % seen.size())

# --- Одна ячейка ---

func check_cell() -> void:
	print("== Ячейка")
	var theme: Theme = load("res://shared/ui/ui_theme.tres")
	var c: Control = load("res://shared/ui/item_cell.tscn").instantiate()
	root.add_child(c)
	await frames(2)
	var r := 1
	for b in db.Bases:
		probe.ShowBase(c, db, b.Id, r, 7)
		ok(shows_icon(c, b.Icon), "база %s: значок базы, буквы нет" % b.Id)
		ok(c.get_node("Level").visible and c.get_node("Level").text == "7", "база %s: уровень 7 поверх значка" % b.Id)
		ok(c.BorderColor == theme.get_color(rarity_key(r), "ItemColors"), "база %s: рамка цвета %s" % [b.Id, rarity_key(r)])
		r = r % 4 + 1
	for n in db.NamedItems:
		probe.ShowNamed(c, db, n.Id, 2)
		ok(shows_icon(c, n.Icon) and icon_of(c).texture != n.Base.Icon, "именной %s: свой значок, не базы" % n.Id)
		ok(c.BorderColor == theme.get_color("named", "ItemColors"), "именной %s: рамка цвета «именной»" % n.Id)
	var none = probe.ShowWithoutIcon(c, db)
	ok(none == null, "IconFor у базы не из данных — null")
	ok(not icon_of(c).visible and letter_of(c).visible and letter_of(c).text != "", "предмет без значка: буква «%s»" % letter_of(c).text)
	probe.Clear(c)
	ok(not icon_of(c).visible and not letter_of(c).visible and not c.get_node("Level").visible, "пустая ячейка: ни значка, ни буквы")
	c.queue_free()
	await frames(1)

# --- Лагерь ---

func check_screen_cells(screen: Node, label: String) -> int:
	var n := 0
	for c in cells_under(screen):
		if not c.HasItem:
			ok(not icon_of(c).visible and not letter_of(c).visible, "%s, %s: пустая без значка и буквы" % [label, c.Address])
			continue
		n += 1
		var want: Texture2D = probe.ExpectedIcon(c, db)
		ok(shows_icon(c, want), "%s, %s: значок %s" % [label, c.Address, want.resource_path.get_file() if want else "—"])
	return n

# Образ под курсором — копия ячейки. Godot добавляет его к самому верхнему Control-предку ячейки-источника, то есть
# к корню лагеря, мимо раскладки вкладок: ищется ячейка лагеря не под Layout.
func drag_preview_cell() -> Control:
	var layout: Node = current_scene.get_node("Layout")
	for c in cells_under(current_scene):
		if not layout.is_ancestor_of(c):
			return c
	return null

func check_drag(screen: Node, source: Control, target: Control) -> void:
	var from_pos: Vector2 = source.get_global_rect().get_center()
	var to_pos: Vector2 = target.get_global_rect().get_center()
	mouse_move(from_pos, false)
	await frames(2)
	mouse_button(from_pos, true)
	await frames(2)
	var preview: Control = null
	for i in range(1, 9):
		mouse_move(from_pos.lerp(to_pos, i / 8.0), true)
		await frames(1)
		if root.gui_is_dragging() and preview == null:
			preview = drag_preview_cell()
	ok(preview != null, "перетаскивание началось, образ найден")
	if preview != null:
		ok(shows_icon(preview, icon_of(source).texture), "образ при перетаскивании несёт значок %s"
			% icon_of(source).texture.resource_path.get_file())
	await shot("drag")
	# Отпускание над той же ячейкой-источником: ячейка себе не принимает, предметы не двигаются.
	mouse_move(from_pos, true)
	await frames(1)
	mouse_button(from_pos, false)
	await frames(3)

func check_tooltip(screen: Node, c: Control, tag: String) -> void:
	mouse_move(Vector2(5, 5), false)
	await frames(2)
	mouse_move(c.get_global_rect().get_center(), false)
	await frames(3)
	var tip: Control = screen.get_node("Tooltip")
	var tip_icon: TextureRect = tip.get_node("Icon")
	# В окне Godot после синтетического движения сверяет наведение с системным курсором и может сразу спрятать
	# подсказку (как в checks/camp/inventory_screen.gd): видимость проверяется только без окна, в окне — содержимое.
	ok((window or tip.visible) and tip_icon.visible and tip_icon.texture == icon_of(c).texture,
		"подсказка показывает значок предмета %s" % (icon_of(c).texture.resource_path.get_file() if icon_of(c).texture else "—"))
	await shot("tooltip_" + tag)
	mouse_move(Vector2(5, 5), false)
	await frames(2)

# HUD захода: значок оружия в строке слотов (значок базы по WeaponDef) и значок в сообщении о подборе.
func check_run_hud() -> void:
	print("== HUD захода")
	var router: Node = root.get_node("SceneRouter")
	router.GoToRun()
	await frames(30)
	var main: Node = current_scene
	var hud: Node = main.get_node("HudRoot")
	var bar: Control = hud.get_node("%WeaponSlotsBar")
	var sword_icon: Texture2D = load("res://data/items/bases/sword.tres").Icon
	ok(bar.visible and bar.GetSlotIcon(0) == sword_icon and bar.GetSlotIcon(1) == null,
		"строка слотов: у меча значок базы sword, пустой слот 2 без значка")
	var toast: Control = hud.get_node("%LootToast")
	var named_icon: Texture2D = load("res://data/items/named/north_wind_bow.tres").Icon
	toast.ShowItem("Лук северного ветра", 4, true, named_icon)
	await frames(2)
	ok(toast.IsShown and toast.ShownIcon == named_icon, "сообщение о подборе со значком именного")
	await shot("hud_1152x648")
	if window:
		var screen := DisplayServer.screen_get_usable_rect(DisplayServer.window_get_current_screen()).size
		await set_canvas(Vector2i(mini(BIG.x, screen.x), mini(BIG.y, screen.y)))
		await frames(6)
		toast.ShowItem("Лук северного ветра", 4, true, named_icon)
		await frames(2)
		var real := DisplayServer.window_get_size()
		await shot("hud_%dx%d" % [real.x, real.y])
		await set_canvas(Vector2i(1152, 648))

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	var dir := checks_tmp("item_icons")
	shots_dir = dir.path_join("shots")
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir.path_join(f)): DirAccess.remove_absolute(dir.path_join(f))
	await set_canvas(Vector2i(1152, 648))
	db = load(DB_PATH)
	probe = load("res://app/probes/ItemIconProbe.cs").new()

	check_data()
	await check_cell()

	print("== Лагерь")
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = dir.path_join("save.json")
	session.NewGame("warrior")  # воин
	probe.Fill(session, db)
	ok(probe.BagCount(session) == 17, "в рюкзаке 11 баз и 6 именных, есть %d" % probe.BagCount(session))
	router.GoToMainMenu()
	await frames(10)
	router.GoToCamp()
	await frames(20)
	var camp: Control = current_scene
	ok(camp.name == "CampScreen", "лагерь открыт")
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	var shop: Node = camp.get_node("Layout/Tabs/ShopScreen")

	tabs.current_tab = 0
	await frames(3)
	var shown := check_screen_cells(inv, "экипировка и рюкзак")
	ok(shown == 17 + 4, "в экипировке и рюкзаке %d предметов со значками, ожидалось 21" % shown)
	var named_cells := 0
	var rarities := {}
	for c in cells_under(inv):
		if c.HasItem:
			rarities[probe.RarityOf(c)] = true
			if probe.IsNamed(c): named_cells += 1
	ok(named_cells == 7 and rarities.size() == 4, "видны все 4 редкости и 7 именных: 6 в рюкзаке и щит (%d)" % named_cells)
	await shot("inventory_1152x648")
	var src: Control = inv.CellAt(Vector2i(1, 0))
	var dst: Control = inv.CellAt(Vector2i(1, 19))
	await check_drag(inv, src, dst)
	await check_tooltip(inv, inv.CellAt(Vector2i(1, 12)), "1152x648")

	tabs.current_tab = 3  # «Магазин»
	await frames(3)
	var stock := 0
	for c in cells_under(shop):
		if c.HasItem and c.Address.x == 0: stock += 1
	ok(stock > 0, "в магазине %d товаров" % stock)
	check_screen_cells(shop, "магазин")
	await shot("shop_1152x648")

	if window:
		var screen := DisplayServer.screen_get_usable_rect(DisplayServer.window_get_current_screen()).size
		var big := Vector2i(mini(BIG.x, screen.x), mini(BIG.y, screen.y))
		await set_canvas(big)
		await frames(6)
		var real := DisplayServer.window_get_size()
		print("  крупное окно: запрошено %s, экран %s, окно %s, масштаб %s" % [big, screen, real, root.get_final_transform().get_scale()])
		var tag := "%dx%d" % [real.x, real.y]
		tabs.current_tab = 3  # «Магазин»
		await frames(3)
		await shot("shop_" + tag)
		tabs.current_tab = 0
		await frames(3)
		await shot("inventory_" + tag)
		await check_tooltip(inv, inv.CellAt(Vector2i(1, 12)), tag)
		await set_canvas(Vector2i(1152, 648))

	await check_run_hud()

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(0 if failures == 0 else 1)

func _initialize() -> void:
	run.call_deferred()
