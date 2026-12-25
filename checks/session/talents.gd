extends SceneTree

# Дерево талантов (DESIGN.md, 6.7), первый шаг: настоящие деревья всех классов и цикл «купить → сохранить → загрузить».
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
# Проба: app/probes/TalentProbe.cs. Временные файлы — в папке прогона (CHECKS_TMP).

# Id веток и узлов. На них ссылается сохранение: если проверка упала из-за переименования, раскладки игроков потеряются.
const TREES := {
	"warrior": {
		"warrior_blood": ["bloodthirst", "feast", "thick_blood", "blood_shield"],
		"warrior_rage": ["anger", "thick_skin", "second_wind", "on_the_edge"],
		"warrior_sweep": ["circular_strike", "long_arm", "knock_down", "hurricane"],
	},
	"archer": {
		"archer_marksmanship": ["sharp_eye", "heavy_tip", "rolling_shot", "piercing_crit"],
		"archer_ricochet": ["bouncing_arrow", "bounce_chain", "springy_string", "fork"],
		"archer_hunt": ["leech", "prey", "finishing_off", "second_skin"],
	},
	"mage": {
		"mage_fire": ["flame", "heat", "wide_flame", "wildfire"],
		"mage_ice": ["frost", "brittleness", "ice_barrier", "deep_freeze"],
		"mage_lightning": ["discharge", "arc_chain", "conductor", "thunderstorm"],
		"mage_sorcerer": ["recoil", "deep_reserve", "quick_mind", "second_charge"],
		"mage_overload": ["sturdy_barrier", "barrier_blast", "refund", "fifth_spell"],
	},
}
const ELEMENTS := ["mage_fire", "mage_ice", "mage_lightning"]

var base_dir := checks_tmp("talents")
var failures := 0
var checks := 0
var rules: Resource
var db: Resource
var probe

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

func make_session(path: String) -> Node:
	var s = load("res://app/Session.cs").new()
	s.SavePath = path
	s.Setup(rules, db)
	root.add_child(s)
	return s

func write_json(path: String, data: Dictionary) -> void:
	# JSON.parse_string делает числа дробными, а «3.0» игра целым не считает: хвосты «.0» срезаются.
	var text := RegEx.create_from_string("(\\d)\\.0(?=[,\\s\\]}])").sub(JSON.stringify(data), "$1", true)
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(text)
	f.close()

func read_json(path: String) -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(path))

func run() -> void:
	await process_frame
	rules = load("res://data/progression/profile_rules.tres")
	db = load("res://data/items/item_database.tres")
	probe = load("res://app/probes/TalentProbe.cs").new()
	DirAccess.make_dir_recursive_absolute(base_dir)
	var path := base_dir + "/save.json"
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	var s := make_session(path)

	check_data(s)
	check_cycle(s, path)
	check_old_and_broken(path)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

func check_data(s: Node) -> void:
	print("== Данные деревьев")
	same(Array(probe.Classes(s)), TREES.keys(), "классы")
	for c: String in TREES:
		ok(probe.HasTree(s, c), c + ": дерево есть")
		same(Array(probe.Branches(s, c)), TREES[c].keys(), c + ": ветки")
		same(probe.KeystonePoints(s, c), 5, c + ": порог ключевого узла")
		same(probe.RunExperience(s, c), 350, c + ": опыта на очко захода")
		same(probe.TextProblems(s, c), "", c + ": имена, описания и подстановки чисел")
		for b: String in TREES[c]:
			same(probe.BranchCost(s, c, b), 10, b + ": очков в ветке")
			same(Array(probe.Nodes(s, c, b)), TREES[c][b], b + ": узлы")
			same(probe.Group(s, c, b), "element" if b in ELEMENTS else "", b + ": группа выбора")
	same(probe.VisibleCost(s, "warrior", ""), 30, "воин: видимых очков")
	same(probe.VisibleCost(s, "archer", ""), 30, "лучник: видимых очков")
	for e: String in ELEMENTS:
		same(probe.VisibleCost(s, "mage", e), 30, "маг, %s: видимых очков" % e)
	same(probe.VisibleCost(s, "mage", ""), 20, "маг без стихии: видимых очков")
	# Выборочно числа таблиц DESIGN.md: по узлу каждого вида.
	same(probe.Node(s, "warrior", "bloodthirst"), "1 3x1 heal=0.02/0.04/0.06", "Жажда крови")
	same(probe.Node(s, "warrior", "second_wind"), "2 1x2 health=0.3 attack_speed=0.25 duration=5 cooldown=30", "Второе дыхание")
	same(probe.Node(s, "archer", "springy_string"), "2 3x1 damage=0.7/0.8/0.9", "Упругая тетива")
	same(probe.Node(s, "mage", "flame"), "1 1x2 radius=1.2 damage=0.5 burn_time=3", "Пламя")
	same(probe.Node(s, "mage", "fifth_spell"), "3 1x3 every_spell=5 power=0.5", "Пятое заклинание")
	same(probe.Description(s, "archer", "leech", 0),
		"Попадания дальнобойного оружия лечат на 1,5 / 3 / 4,5% нанесённого урона.", "описание со всеми рангами")
	same(probe.Description(s, "archer", "leech", 2),
		"Попадания дальнобойного оружия лечат на 3% нанесённого урона.", "описание одного ранга")

func check_cycle(s: Node, path: String) -> void:
	print("== Купить → сохранить → загрузить")
	same(probe.DescribeCurrent(s), "free=0 branch=", "новый герой")
	same(probe.Buy(s, "warrior", "bloodthirst"), "NotEnoughPoints", "без очков")
	probe.LevelUp(s, 9)
	same(probe.DescribeCurrent(s), "free=9 branch=", "уровень 10")
	same(probe.Buy(s, "warrior", "feast"), "RootRequired", "второй ярус без корня")
	for node in ["bloodthirst", "bloodthirst", "bloodthirst", "feast", "blood_shield"]:
		same(probe.Buy(s, "warrior", node), "None", "куплен " + node)
	var warrior := "free=1 branch= blood_shield=1 bloodthirst=3 feast=1"
	same(probe.DescribeCurrent(s), warrior, "раскладка воина")

	same(probe.ChangeClass(s, "mage"), "Changed", "смена класса на мага")
	same(probe.DescribeCurrent(s), "free=9 branch=", "у мага свои девять очков")
	same(probe.Buy(s, "mage", "flame"), "BranchNotChosen", "стихия не выбрана")
	same(probe.Choose(s, "mage", "mage_fire"), 0, "выбран огонь, возвращать нечего")
	same(probe.Buy(s, "mage", "frost"), "OtherBranchChosen", "чужая стихия")
	for node in ["flame", "heat", "recoil"]:
		same(probe.Buy(s, "mage", node), "None", "куплен " + node)
	same(probe.Choose(s, "mage", "mage_ice"), 3, "смена стихии вернула очки огня")
	same(probe.Buy(s, "mage", "frost"), "None", "куплен frost")
	var mage := "free=6 branch=mage_ice frost=1 recoil=1"
	same(probe.DescribeCurrent(s), mage, "раскладка мага")

	ok(s.Save(), "сохранено")
	var saved: Dictionary = read_json(path)["hero"]["talents"]
	same(saved.keys(), ["mage", "warrior"], "в файле раскладки двух классов, пустой лучник не пишется")
	var s2 := make_session(path)
	same(probe.LoadWarnings(s2), "", "загрузка без предупреждений")
	same(probe.Describe(s2, "mage"), mage, "маг после загрузки")
	same(probe.Describe(s2, "warrior"), warrior, "воин после загрузки")
	same(probe.Describe(s2, "archer"), "free=9 branch=", "лучник после загрузки")
	same(probe.ChangeClass(s2, "warrior"), "Changed", "назад к воину")
	same(probe.DescribeCurrent(s2), warrior, "раскладка воина цела")
	same(probe.Reset(s2, "warrior"), 8, "сброс вернул очки")
	same(probe.DescribeCurrent(s2), "free=9 branch=", "после сброса")

func check_old_and_broken(path: String) -> void:
	print("== Старый и испорченный файл")
	var data := read_json(path)
	data["hero"].erase("talents")
	var old_path := base_dir + "/old.json"
	write_json(old_path, data)
	var s := make_session(old_path)
	same(probe.LoadWarnings(s), "", "файл без талантов: предупреждений нет")
	same(probe.DescribeCurrent(s), "free=9 branch=", "файл без талантов: раскладка пустая")

	# Удалённый узел, удалённая стихия, ранг выше предела, ключевой узел без пяти очков и удалённый класс.
	data["hero"]["talents"] = {
		"mage": {"branch": "mage_void", "ranks": {"recoil": 7, "removed_node": 2, "second_charge": 1}},
		"removed_class": {"ranks": {"flame": 1}},
	}
	var broken_path := base_dir + "/broken.json"
	write_json(broken_path, data)
	var b := make_session(broken_path)
	var kinds: Array = Array(String(probe.LoadWarnings(b)).split(","))
	kinds.sort()
	same(kinds, ["TalentClassUnknown", "TalentInvalid", "TalentInvalid", "TalentMissing", "TalentMissing"], "испорченный файл: предупреждения")
	same(probe.Describe(b, "mage"), "free=6 branch= recoil=3", "испорченный файл: раскладка приведена к допустимой")

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
