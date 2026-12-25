extends SceneTree
# Проверка растяжения интерфейса (display/window/stretch: canvas_items, expand) в окне заданного размера.
# Снимки экранов и проверка координат мыши: прицел героя, точка пола под курсором, стрелки за кадром,
# наведение и перетаскивание в лагере (события мыши в координатах окна).
# Только в окне (раннер: checks/run.sh --window). Проба: app/probes/SettingsProbe.cs.
# Запуск: godot-mono --path . --fixed-fps 60 -s stretch.gd -- <ширина> <высота> [<папка снимков>]
const Mouse := preload("res://checks/common/mouse.gd")
var checks := 0
var failures := 0
var out := ""
var shots: Array = []
var keep_hero = null
var last_mouse := Vector2.ZERO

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

func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e8:
		keep_hero.Health.SetMaxHealth(1e9)
		keep_hero.Health.Restore()
	return false

var drawn := false
func _on_drawn() -> void:
	drawn = true

# Снимок после отрисовки кадра. Если окно закрыто другими окнами, macOS не даёт рисовать и кадр не приходит:
# тогда через 60 кадров снимок берётся как есть и помечается «устарел».
func shot(name: String) -> void:
	drawn = false
	if not RenderingServer.frame_post_draw.is_connected(_on_drawn):
		RenderingServer.frame_post_draw.connect(_on_drawn)
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn: print("  снимок %s устарел: окно не рисуется" % name)
	var img := root.get_texture().get_image()
	img.save_png(out + "/" + name + ".png")
	shots.append([name, img])
	print("  снимок ", name, " ", img.get_size())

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


func mouse_move(canvas_pos: Vector2, held: bool) -> void:
	var pos := Mouse.to_window(root, canvas_pos)
	var e := InputEventMouseMotion.new()
	e.relative = pos - last_mouse
	last_mouse = pos
	e.position = pos
	e.global_position = pos
	if held: e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

func mouse_button(canvas_pos: Vector2, pressed: bool) -> void:
	var pos := Mouse.to_window(root, canvas_pos)
	var e := InputEventMouseButton.new()
	e.button_index = MOUSE_BUTTON_LEFT
	e.pressed = pressed
	e.position = pos
	e.global_position = pos
	if pressed: e.button_mask = MOUSE_BUTTON_MASK_LEFT
	Input.parse_input_event(e)

# Перетаскивание мышью от центра ячейки src к центру ячейки dst в восемь шагов (события в координатах окна).
# shot_name — снимок посреди переноса, пусто — без снимка. Возвращает, началось ли перетаскивание Godot.
func drag_cell(src: Control, dst: Control, shot_name: String) -> bool:
	var a: Vector2 = src.get_global_rect().get_center()
	var b: Vector2 = dst.get_global_rect().get_center()
	mouse_move(a, false)
	await frames(2)
	mouse_button(a, true)
	await frames(2)
	var dragging := false
	for i in range(1, 9):
		mouse_move(a.lerp(b, i / 8.0), true)
		await frames(1)
		if root.gui_is_dragging(): dragging = true
	if shot_name != "": await shot(shot_name)
	mouse_button(b, false)
	await frames(4)
	return dragging

func enemies_of(scene: Node) -> Array:
	var r := []
	for e in scene.get_node("Enemies").get_children():
		if e.get("Health") != null and not e.IsDead: r.append(e)
	return r

func finish_choices(rc) -> void:
	while rc.IsChoosingAbility:
		var id: String = rc.CurrentChoice[0].Id
		for a in rc.CurrentChoice:
			if a.Id != "extra_life": id = a.Id
		rc.ChooseAbility(id)
		await frames(1)

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	var w := int(args[0]) if args.size() > 0 else 1920
	var h := int(args[1]) if args.size() > 1 else 1080
	out = args[2] if args.size() > 2 else checks_tmp("stretch_%dx%d" % [w, h])
	DirAccess.make_dir_recursive_absolute(out)
	var tmp := out + "/tmp"
	DirAccess.make_dir_recursive_absolute(tmp)
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(tmp + "/" + f): DirAccess.remove_absolute(tmp + "/" + f)
	var probe: Node = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(probe)
	probe.SetPath(tmp + "/settings.cfg")
	root.size = Vector2i(w, h)
	await frames(10)
	print("== Окно %dx%d" % [w, h])
	var vis := root.get_visible_rect()
	print("  окно ", DisplayServer.window_get_size(), ", холст ", vis.size, ", преобразование ", root.get_final_transform())
	ok(root.content_scale_mode == Window.CONTENT_SCALE_MODE_CANVAS_ITEMS and root.content_scale_aspect == Window.CONTENT_SCALE_ASPECT_EXPAND
		and root.content_scale_size == Vector2i(1152, 648), "растяжение canvas_items/expand, база 1152x648")
	var sc := root.get_final_transform().get_scale()
	ok(absf(sc.x - sc.y) < 0.001 and absf(vis.size.x * sc.x - w) < 2.0 and absf(vis.size.y * sc.y - h) < 2.0,
		"холст %s × масштаб %.3f = окно без полос" % [vis.size, sc.x])
	ok(minf(vis.size.x, vis.size.y * 1152.0 / 648.0) >= 1151.0 and vis.size.y >= 647.0, "меньшая сторона холста не меньше базы")

	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = tmp + "/save.json"
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)

	print("== Главное меню и настройки")
	router.GoToMainMenu()
	await frames(6)
	var menu := current_scene
	await shot("01_menu")
	menu.get_node("Center/Box/Buttons/Settings").pressed.emit()
	await frames(3)
	await shot("02_settings")
	await tap_key(KEY_ESCAPE)

	print("== Лагерь")
	router.GoToCamp()
	await frames(8)
	var camp := current_scene
	var tabs: TabContainer = camp.get_node("Layout/Tabs")
	tabs.current_tab = 0
	await frames(3)
	await shot("03_camp_inventory")
	var inv = camp.get_node("Layout/Tabs/InventoryScreen")
	var tip = inv.get_node("Tooltip")
	var sword = inv.CellAt(Vector2i(0, 1))
	mouse_move(sword.get_global_rect().get_center(), false)
	await frames(4)
	ok(tip.visible, "наведение в координатах окна показывает подсказку надетого меча")
	ok(vis.encloses(tip.get_global_rect()) and tip.get_global_rect().position.distance_to(sword.get_global_rect().end) < 400,
		"подсказка рядом с ячейкой и в пределах холста: %s, ячейка %s" % [tip.get_global_rect(), sword.get_global_rect()])
	await shot("04_camp_tooltip")
	# Перетаскивание надетого предмета в пустую ячейку рюкзака и обратно; снимок посреди переноса. Предмет и ячейка
	# ищутся по содержимому, а не зашитыми адресами: стартовый набор зависит от класса (у воина — меч и щит, без
	# второго оружия), а пустая ячейка перетаскивание не начинает. Меч в месте 1 не трогаем: он в руках.
	var from_addr := Vector2i(-1, -1)
	for slot in range(2, 8):  # EquipSlot: Weapon2 = 2 … Amulet = 7
		var c = inv.CellAt(Vector2i(0, slot))
		if c != null and c.HasItem:
			from_addr = Vector2i(0, slot)
			break
	var to_addr := Vector2i(-1, -1)
	for i in 100:
		var c = inv.CellAt(Vector2i(1, i))
		if c == null: break
		if not c.HasItem:
			to_addr = Vector2i(1, i)
			break
	# Число проверок постоянно: без предмета или пустой ячейки проверки переноса просто проваливаются.
	var can_drag := from_addr.x == 0 and to_addr.x == 1
	ok(can_drag, "есть что перетащить: предмет в месте снаряжения %d, пустая ячейка рюкзака %d" % [from_addr.y, to_addr.y])
	var started := false
	if can_drag: started = await drag_cell(inv.CellAt(from_addr), inv.CellAt(to_addr), "05_camp_drag")
	ok(started, "перетаскивание началось")
	ok(can_drag and inv.CellAt(to_addr).HasItem and not inv.CellAt(from_addr).HasItem,
		"отпускание в координатах окна: предмет из места %d в ячейке рюкзака %d" % [from_addr.y, to_addr.y])
	mouse_move(Vector2(vis.size.x - 20, 30), false)
	await frames(2)
	tabs.current_tab = 1
	await frames(3)
	await shot("06_camp_stats")
	tabs.current_tab = 2
	await frames(3)
	await shot("07_camp_shop")
	tabs.current_tab = 0
	await frames(2)
	# Предмет обратно: заход ниже — со стартовым набором класса, как обычно.
	started = false
	if can_drag: started = await drag_cell(inv.CellAt(to_addr), inv.CellAt(from_addr), "")
	ok(started, "обратное перетаскивание началось")
	ok(can_drag and inv.CellAt(from_addr).HasItem and not inv.CellAt(to_addr).HasItem, "предмет вернулся в место снаряжения %d" % from_addr.y)

	print("== Заход")
	ok(session.TrySelectRun("level_01", 1), "уровень выбран")
	router.GoToRun()
	await frames(8)
	var scene := current_scene
	var rc: Node = scene.get_node("Run")
	var hero: Node3D = scene.get_node("Hero")
	var hud: CanvasLayer = scene.get_node("HudRoot")
	var pm: CanvasLayer = scene.get_node("PauseMenu")
	keep_hero = hero
	hero.Health.SetMaxHealth(1e9)
	hero.Health.Restore()
	await frames(3)
	await shot("08_choice")
	await finish_choices(rc)
	rc.StartNextWave()
	await pframes(5)

	print("== Координаты мира и экрана")
	var cam := root.get_camera_3d()
	var marker := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.35
	sm.height = 0.7
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = Color(1, 0, 1)
	sm.material = mat
	marker.mesh = sm
	scene.add_child(marker)
	var P: Vector3 = hero.global_position + Vector3(3.0, 1.0, -2.0)
	marker.global_position = P
	await frames(3)
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	ok(img.get_size() == Vector2i(w, h), "снимок вьюпорта в пикселях окна: %s" % img.get_size())
	var sum := Vector2.ZERO
	var n := 0
	for y in range(0, img.get_height(), 2):
		for x in range(0, img.get_width(), 2):
			var c := img.get_pixel(x, y)
			if c.r > 0.85 and c.b > 0.85 and c.g < 0.2:
				sum += Vector2(x, y)
				n += 1
	var canvas_p: Vector2 = cam.unproject_position(P)
	var expect_px := Mouse.to_window(root, canvas_p)
	var found := sum / maxf(n, 1)
	ok(n > 20 and found.distance_to(expect_px) < 6.0 * sc.x,
		"шар нарисован там, куда указывает unproject_position: пиксель %s, ожидалось %s (холст %s), точек %d" % [found, expect_px, canvas_p, n])
	marker.queue_free()
	var Pf: Vector3 = hero.global_position + Vector3(3.0, 0.0, -2.0)
	hero.set("_aimDeadZone", 0.1)
	hero.AimAtScreenPoint(cam.unproject_position(Pf))
	ok(hero.HasAim and hero.AimFloorPoint.distance_to(Pf) < 0.05, "AimAtScreenPoint(точка холста): пол под курсором %s, ожидалось %s" % [hero.AimFloorPoint, Pf])
	var fwd: Vector3 = -hero.global_basis.z
	await pframes(2)
	# Системный курсор: GetMousePosition = обратное преобразование окна от положения курсора в окне.
	var sys_local := Vector2(DisplayServer.mouse_get_position() - DisplayServer.window_get_position())
	var expect_mouse: Vector2 = root.get_final_transform().affine_inverse() * sys_local
	var vm := root.get_mouse_position()
	ok(vm.distance_to(expect_mouse) < 2.0, "GetMousePosition в координатах холста: %s, курсор в окне %s → %s" % [vm, sys_local, expect_mouse])
	hero.set("_aimDeadZone", 100000)

	print("== Стрелки за кадром")
	var arrows: Control = hud.get_node("OffscreenArrows")
	ok(arrows.size.distance_to(vis.size) < 1.0, "слой стрелок во весь холст: %s" % arrows.size)
	var en := []
	for i in 600:
		en = enemies_of(scene)
		if en.size() >= 2: break
		await physics_frame
	ok(en.size() >= 2, "враги появились: %d" % en.size())
	for e in en:
		e.global_position = hero.global_position + Vector3(1.5, 0, 1.0)
	await pframes(2)
	await frames(2)
	ok(arrows.VisibleArrowCount == 0, "враги рядом с героем — стрелок нет (%d)" % arrows.VisibleArrowCount)
	var far = en[0]
	far.global_position = hero.global_position + Vector3(40, 0, 0)
	await pframes(1)
	await frames(2)
	var far_canvas: Vector2 = cam.unproject_position(far.global_position)
	ok(arrows.VisibleArrowCount == 1 and not vis.has_point(far_canvas), "враг в 40 м справа — одна стрелка (%d), точка холста %s" % [arrows.VisibleArrowCount, far_canvas])
	# Враг у правого края, но в кадре: стрелки нет.
	var edge_world: Vector3 = hero.global_position
	for k in range(1, 80):
		var p: Vector3 = hero.global_position + Vector3(k * 0.5, 0, 0)
		if cam.unproject_position(p + Vector3.UP).x < vis.size.x - 60: edge_world = p
	far.global_position = edge_world
	await pframes(1)
	await frames(2)
	ok(arrows.VisibleArrowCount == 0, "враг у правого края холста (x=%.0f из %.0f) — стрелки нет (%d)" % [cam.unproject_position(edge_world + Vector3.UP).x, vis.size.x, arrows.VisibleArrowCount])
	await shot("09_hud_wave1")

	print("== До босса")
	var wave := 1
	while wave < 10:
		var guard := 0
		while rc.State == 1 and guard < 60 * 90:
			for e in enemies_of(scene): e.Health.TakeDamage(1000000.0)
			await physics_frame
			guard += 1
		await pframes(5)
		await finish_choices(rc)
		rc.StartNextWave()
		wave += 1
		await pframes(1)
	var boss = null
	for i in 60 * 15:
		for e in enemies_of(scene):
			if e.Def.IsBoss: boss = e
		if boss != null: break
		for e in enemies_of(scene):
			if not e.Def.IsBoss: e.Health.TakeDamage(1000000.0)
		await physics_frame
	ok(boss != null, "босс появился")
	boss.global_position = hero.global_position + Vector3(0, 0, -6)
	await pframes(30)
	var bar: Control = hud.get_node("%BossHealthBar")
	var slots: Control = hud.get_node("%AbilitySlotsBar")
	var br := bar.get_global_rect()
	var sr := slots.get_global_rect()
	var gap := sr.position.x - br.end.x
	var overlap := br.intersects(sr)
	print("  полоска босса %s, слоты Q/E %s, зазор по горизонтали %.1f, пересекаются %s" % [br, sr, gap, overlap])
	ok(bar.visible and not overlap and gap >= 8.0, "полоска босса и слоты Q/E не пересекаются, зазор %.1f px холста (%.1f px окна)" % [gap, gap * sc.x])
	await shot("10_hud_boss")
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen, "пауза открыта")
	var tier: Label = hud.get_node("%TierLabel")
	var panel: Control = pm.get_node("Root/Center/Panel")
	print("  ступень: «%s» %s, панель паузы %s" % [tier.text, tier.get_global_rect(), panel.get_global_rect()])
	ok(tier.visible and not tier.get_global_rect().intersects(panel.get_global_rect()), "подпись «%s» не заходит на панель паузы" % tier.text)
	await shot("11_pause")
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(3)
	await shot("12_pause_settings")
	await tap_key(KEY_ESCAPE)
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen, "пауза закрыта")
	await tap_key(KEY_F3)
	await frames(3)
	await shot("13_debug_panel")
	await tap_key(KEY_F3)
	keep_hero = null
	var k2 := 0
	while rc.State != 4 and k2 < 600:
		if not hero.IsDead: hero.Health.TakeDamage(1e12)
		await physics_frame
		k2 += 1
	await frames(30)
	ok(rc.State == 4, "поражение")
	await shot("14_outcome")

	# Сводный лист: все снимки уменьшены до 640 px по ширине, по три в ряд.
	var cw := 640
	var ch := int(round(640.0 * h / w))
	var cols := 3
	var rows := int(ceil(shots.size() / float(cols)))
	var sheet := Image.create(cw * cols, ch * rows, false, Image.FORMAT_RGBA8)
	sheet.fill(Color(0.2, 0.2, 0.2))
	for i in shots.size():
		var im: Image = shots[i][1].duplicate()
		im.convert(Image.FORMAT_RGBA8)
		im.resize(cw, ch, Image.INTERPOLATE_BILINEAR)
		sheet.blit_rect(im, Rect2i(0, 0, cw, ch), Vector2i((i % cols) * cw, (i / cols) * ch))
	sheet.save_png(out + "/sheet.png")
	print("  лист: ", out + "/sheet.png", " порядок: ", shots.map(func(s): return s[0]))

	router.GoToMainMenu()
	await frames(6)
	ok(not FileAccess.file_exists(tmp + "/settings.cfg"), "файл настроек не создан")
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(tmp + "/" + f): DirAccess.remove_absolute(tmp + "/" + f)
	await drain_sound()
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	probe.queue_free()
	quit(1 if failures > 0 else 0)

# Перед выходом звук останавливается заранее и поток звука получает время убрать его со своего списка.
# В конце сценария играют музыка меню и звуки поражения. Sound._ExitTree сам останавливает плееры и ждёт 100 мс
# (docs: «Звук», «Выход из игры»), но в окне при четырёх таких запусках разом поток звука иногда не успевает,
# и при выходе остаются «8 ObjectDB instances were leaked» и «4 resources still in use» (AudioStreamWAV
# hero_death, defeat, music_menu и их AudioStreamPlaybackWAV; видно с --verbose).
func drain_sound() -> void:
	for p in root.get_node("Sound").get_children():
		if p is AudioStreamPlayer or p is AudioStreamPlayer3D: p.stop()
	for i in 10:
		OS.delay_msec(30)
		await process_frame
