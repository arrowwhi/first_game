extends SceneTree
# Админка данных в настоящем окне: снимки трёх вкладок (карточка и превью) и окна копии, всё помещается в холст.
# Только в окне (раннер: checks/run.sh --window, там же --audio-driver Dummy). Файлов данных не пишет.
# Запуск: godot-mono --path . --audio-driver Dummy --fixed-fps 60 -s admin_window.gd -- <ширина> <высота> [<папка снимков>]

const ITEMS := 0
const ABILITIES := 1
const ENEMIES := 2
const CLASSES := 3

var checks := 0
var fails := 0
var out := ""

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		fails += 1
		print("FAIL ", msg)

func checks_tmp(sub: String) -> String:
	var d := OS.get_environment("CHECKS_TMP")
	if d == "":
		d = OS.get_cache_dir().path_join("game_checks")
	d = d.path_join(sub)
	DirAccess.make_dir_recursive_absolute(d)
	return d

func frames(n: int) -> void:
	for i in n:
		await process_frame

# Снимок вьюпорта; на снимке все видимые узлы Control экрана лежат внутри холста.
func shot(name: String, screen: Control) -> void:
	await frames(3)
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	img.save_png(out + "/" + name + ".png")
	print("  снимок ", out + "/" + name + ".png", " ", img.get_size())
	var vis := root.get_visible_rect()
	var outside := []
	for node in screen.find_children("*", "Control", true, false):
		var c := node as Control
		if not c.is_visible_in_tree() or _in_scroll(c):
			continue
		var r := c.get_global_rect()
		if r.position.x < vis.position.x - 1 or r.position.y < vis.position.y - 1 or r.end.x > vis.end.x + 1 or r.end.y > vis.end.y + 1:
			outside.append("%s %s" % [c.name, r])
	ok(outside.is_empty(), "%s: всё внутри холста %s (за краем: %s)" % [name, vis.size, outside.slice(0, 4)])

# Узел внутри прокрутки может уходить за край — он прокручивается.
func _in_scroll(c: Node) -> bool:
	var p := c.get_parent()
	while p != null:
		if p is ScrollContainer:
			return true
		p = p.get_parent()
	return false

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	var w := int(args[0]) if args.size() > 0 else 1152
	var h := int(args[1]) if args.size() > 1 else 648
	out = args[2] if args.size() > 2 else checks_tmp("admin_window_%dx%d" % [w, h])
	DirAccess.make_dir_recursive_absolute(out)
	var session: Node = root.get_node("Session")
	session.SavePath = checks_tmp("admin_window_save") + "/save.json"
	session.NewGame("warrior")
	root.size = Vector2i(w, h)
	await frames(10)
	print("== Окно %dx%d, холст %s" % [w, h, root.get_visible_rect().size])
	root.get_node("SceneRouter").GoToDataAdmin()
	await frames(10)
	var a: Control = current_scene
	ok(a.name == "DataAdminScreen", "админка открыта")
	a.Select(ITEMS, "dawn_blade")
	await shot("admin_items_%dx%d" % [w, h], a)
	ok(a.ItemPreview.Cell.get_node("IconBox/Icon").texture == load("res://data/items/named/dawn_blade.tres").Icon, "в превью именного его значок")
	a.Select(ITEMS, "sword")
	await shot("admin_item_icon_%dx%d" % [w, h], a)
	ok(a.ItemPreview.Cell.get_node("IconBox/Icon").texture == load("res://data/items/bases/sword.tres").Icon, "в превью меча значок базы")
	a.Select(ABILITIES, "fireball")
	await shot("admin_abilities_%dx%d" % [w, h], a)
	a.Select(ENEMIES, "skeleton_boss")
	await frames(30)
	await shot("admin_enemies_%dx%d" % [w, h], a)
	a.Select(CLASSES, "warrior")
	await frames(30)
	await shot("admin_classes_%dx%d" % [w, h], a)
	a.CopyButton.pressed.emit()
	await shot("admin_copy_%dx%d" % [w, h], a)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
