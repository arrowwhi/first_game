extends SceneTree

# Проверка автозагрузки Session шага 10: новая игра, запись, загрузка, повреждённые файлы, сбой записи.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s <этот файл>
# Проба: app/probes/SessionProbe.cs. Временные файлы — в папке прогона (CHECKS_TMP).

var base_dir := checks_tmp("session")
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

func fresh_dir(name: String) -> String:
	var dir := base_dir + "/" + name
	if DirAccess.dir_exists_absolute(dir):
		OS.execute("chmod", ["-R", "755", dir])
		OS.execute("rm", ["-rf", dir])
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func write(path: String, text: String) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(text)
	f.close()

func read(path: String) -> String:
	return FileAccess.get_file_as_string(path)

func make_session(path: String) -> Node:
	var s = load("res://app/Session.cs").new()
	s.SavePath = path
	s.Setup(rules, db)
	root.add_child(s)
	return s

func list_dir(dir: String) -> PackedStringArray:
	return DirAccess.get_files_at(dir)

func run() -> void:
	await process_frame
	rules = load("res://data/progression/profile_rules.tres")
	db = load("res://data/items/item_database.tres")
	probe = load("res://app/probes/SessionProbe.cs").new()
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)

	print("== Автозагрузка")
	var auto = root.get_node_or_null("Session")
	ok(auto != null, "автозагрузка Session есть в дереве")
	if auto != null:
		ok(auto.SavePath == "user://save.json", "путь по умолчанию user://save.json")
		ok(probe.Describe(auto).begins_with("lvl=1 exp=0 free=0"), "у автозагрузки новый профиль: " + probe.Describe(auto))
		ok(auto.SelectedTier == 1 and auto.SelectedLevelId == "", "ступень по умолчанию 1, уровень не выбран")

	print("== A. Новая игра → изменения → Save → новый экземпляр → Load")
	var a := fresh_dir("a")
	var a_path := a + "/save.json"
	var s1 := make_session(a_path)
	ok(not s1.HasSave, "файла нет, HasSave = false")
	ok(not FileAccess.file_exists(a_path), "при запуске файл не создан")
	ok(probe.Describe(s1).begins_with("lvl=1 exp=0 free=0"), "новый профиль: " + probe.Describe(s1))
	probe.Mutate(s1, db)
	var desc_a: String = probe.Describe(s1)
	print("    профиль: ", desc_a)
	ok(desc_a.contains("lvl=3") and desc_a.contains("gold=137") and desc_a.contains("level_01=2") and desc_a.contains("bag=sword/L2/Rare"), "изменения применены")
	var saved := [0]
	s1.connect("Saved", func(): saved[0] += 1)
	ok(s1.Save(), "Save() = true")
	ok(saved[0] == 1, "сигнал Saved пришёл один раз")
	ok(FileAccess.file_exists(a_path), "файл записан")
	ok(not FileAccess.file_exists(a_path + ".tmp"), "временного файла не осталось")
	ok(probe.LastSaveError(s1) == "", "LastSaveError пуст")
	var json_a := read(a_path)
	ok(JSON.parse_string(json_a) != null and JSON.parse_string(json_a)["version"] == 2, "файл — JSON с version 2 (шаг 13: класс героя)")

	var s2 := make_session(a_path)
	ok(probe.LastLoadInfo(s2) == "error= warnings= copy=", "при запуске загружено без ошибок: " + probe.LastLoadInfo(s2))
	ok(probe.Describe(s2) == desc_a, "второй экземпляр дал тот же профиль: " + probe.Describe(s2))
	var replaced := [0]
	s2.connect("ProfileReplaced", func(): replaced[0] += 1)
	var r: String = probe.DoLoad(s2)
	ok(r.begins_with("ok=True missing=False error= warnings= copy="), "явный Load(): " + r)
	ok(replaced[0] == 1, "ProfileReplaced после Load")
	ok(probe.Describe(s2) == desc_a, "после явного Load тот же профиль")
	ok(read(a_path) == json_a, "загрузка файл не меняет")

	print("== A2. Выбор ступени и NewGame")
	ok(s2.TrySelectRun("level_01", 2), "ступень 2 level_01 открыта и выбрана")
	ok(s2.SelectedTier == 2 and s2.SelectedLevelId == "level_01", "SelectedTier = 2, SelectedLevelId = level_01")
	ok(not s2.TrySelectRun("level_01", 3), "ступень 3 не открыта")
	ok(not s2.TrySelectRun("", 1), "пустой Id уровня отвергнут")
	ok(not s2.TrySelectRun("level_01", 0), "ступень 0 отвергнута")
	ok(s2.SelectedTier == 2, "после отказа выбор прежний")
	var mtime := FileAccess.get_modified_time(a_path)
	s2.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	ok(replaced[0] == 2, "ProfileReplaced после NewGame")
	ok(probe.Describe(s2).begins_with("lvl=1 exp=0 free=0") and probe.Describe(s2).contains("gold=0"), "NewGame дал новый профиль")
	ok(s2.SelectedTier == 1 and s2.SelectedLevelId == "", "NewGame сбросил выбор захода")
	ok(read(a_path) == json_a and FileAccess.get_modified_time(a_path) == mtime, "NewGame на диск не пишет")

	print("== B. Повреждённый JSON")
	var b := fresh_dir("b")
	var b_path := b + "/save.json"
	write(b_path, "{ это не json")
	var s3 := make_session(b_path)
	var info_b: String = probe.LastLoadInfo(s3)
	ok(info_b.begins_with("error=Corrupted warnings= copy=" + b + "/save.corrupt-"), "ошибка Corrupted, файл отложен: " + info_b)
	ok(not FileAccess.file_exists(b_path), "исходного save.json больше нет")
	var files_b := list_dir(b)
	ok(files_b.size() == 1 and files_b[0].begins_with("save.corrupt-") and files_b[0].ends_with(".json"), "рядом лежит копия: " + str(files_b))
	ok(read(b + "/" + files_b[0]) == "{ это не json", "содержимое копии не тронуто")
	ok(probe.Describe(s3).begins_with("lvl=1 exp=0 free=0"), "начат новый профиль")
	ok(not s3.HasSave, "HasSave = false после откладывания")
	# Второй повреждённый файл в ту же секунду: имя с номером, первая копия цела.
	write(b_path, "[1, 2")
	var failed := []
	s3.connect("LoadFailed", func(code, msg): failed.append([code, msg]))
	var r_b: String = probe.DoLoad(s3)
	ok(r_b.begins_with("ok=False missing=False error=Corrupted"), "повторный Load: " + r_b)
	ok(failed.size() == 1 and failed[0][0] == 1 and str(failed[0][1]).length() > 0, "LoadFailed(1, текст): " + str(failed))
	files_b = list_dir(b)
	ok(files_b.size() == 2, "две копии рядом: " + str(files_b))
	ok(s3.Save() and FileAccess.file_exists(b_path), "после ошибки новый профиль сохраняется")
	ok(list_dir(b).size() == 3, "копии не затёрты сохранением")

	print("== C. Версия новее текущей")
	var c := fresh_dir("c")
	var c_path := c + "/save.json"
	var newer := '{ "version": 99, "hero": { "level": 1, "experience": 0, "unspentPoints": 0 }, "gold": 5 }'
	write(c_path, newer)
	var c_mtime := FileAccess.get_modified_time(c_path)
	var s4 := make_session(c_path)
	ok(probe.LastLoadInfo(s4) == "error=UnsupportedVersion warnings= copy=", "ошибка UnsupportedVersion, копии нет: " + probe.LastLoadInfo(s4))
	ok(read(c_path) == newer and list_dir(c).size() == 1, "файл на месте байт в байт, рядом ничего: " + str(list_dir(c)))
	ok(probe.Describe(s4).contains("gold=0"), "новый профиль в памяти")
	ok(s4.IsSaveBlocked, "IsSaveBlocked = true")
	ok(s4.HasSave, "HasSave = true: файл не отложен")
	var c_failed := []
	s4.connect("SaveFailed", func(msg): c_failed.append(msg))
	ok(not s4.Save(), "Save() = false")
	ok(c_failed.size() == 1 and str(c_failed[0]).contains("более новой версией"), "SaveFailed с понятным текстом: " + str(c_failed))
	ok(probe.LastSaveError(s4).contains("более новой версией"), "LastSaveError: " + probe.LastSaveError(s4))
	ok(read(c_path) == newer and FileAccess.get_modified_time(c_path) == c_mtime and list_dir(c).size() == 1, "после Save файл не изменён, временного нет")
	var r_c: String = probe.DoLoad(s4)
	ok(r_c.begins_with("ok=False missing=False error=UnsupportedVersion warnings= copy= ") and s4.IsSaveBlocked, "повторный Load: запрет остаётся: " + r_c)
	ok(read(c_path) == newer, "повторный Load файл не тронул")
	s4.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	ok(not s4.IsSaveBlocked, "NewGame снял запрет")
	var files_c := list_dir(c)
	ok(files_c.size() == 1 and files_c[0].begins_with("save.corrupt-") and read(c + "/" + files_c[0]) == newer, "NewGame отложил файл рядом как есть: " + str(files_c))
	ok(s4.Save(), "после NewGame Save() = true")
	files_c = list_dir(c)
	ok(files_c.size() == 2 and FileAccess.file_exists(c_path), "рядом новое сохранение и отложенная копия: " + str(files_c))
	var kept := false
	for name in files_c:
		if name.begins_with("save.corrupt-") and read(c + "/" + name) == newer:
			kept = true
	ok(kept, "файл новой версии не потерян")
	# Файл новой версии заменили на годный: Load снимает запрет.
	var c2 := fresh_dir("c2")
	var c2_path := c2 + "/save.json"
	write(c2_path, newer)
	var s4b := make_session(c2_path)
	ok(s4b.IsSaveBlocked, "c2: запись запрещена")
	write(c2_path, json_a)
	var r_c2: String = probe.DoLoad(s4b)
	ok(r_c2.begins_with("ok=True") and not s4b.IsSaveBlocked and probe.Describe(s4b) == desc_a, "удачный Load снял запрет: " + r_c2)
	# Битый файл после запрета: откладывается, запрет снят.
	write(c2_path, newer)
	probe.DoLoad(s4b)
	write(c2_path, "{ broken")
	var r_c3: String = probe.DoLoad(s4b)
	ok(r_c3.contains("error=Corrupted") and not s4b.IsSaveBlocked and not FileAccess.file_exists(c2_path), "Corrupted после запрета: файл отложен, запрет снят: " + r_c3)

	# Запрет стоит, а повторный Load падает на чтении (нет прав на файл) и отложить файл нельзя (папка только
	# для чтения): запрет должен остаться, иначе следующий Save затрёт файл новой версии.
	var c3 := fresh_dir("c3")
	var c3_path := c3 + "/save.json"
	write(c3_path, newer)
	var s4c := make_session(c3_path)
	ok(s4c.IsSaveBlocked, "c3: запись запрещена")
	OS.execute("chmod", ["000", c3_path])
	OS.execute("chmod", ["555", c3])
	var r_c4: String = probe.DoLoad(s4c)
	ok(r_c4.begins_with("ok=False missing=False error=Corrupted warnings= copy= "), "Load: файл не читается и не откладывается: " + r_c4)
	ok(s4c.IsSaveBlocked, "запрет остался")
	ok(not s4c.Save(), "Save() = false")
	OS.execute("chmod", ["755", c3])
	OS.execute("chmod", ["644", c3_path])
	ok(read(c3_path) == newer and list_dir(c3).size() == 1, "файл новой версии цел, рядом ничего: " + str(list_dir(c3)))
	# Файл новой версии удалили снаружи: запрет держится до NewGame.
	DirAccess.remove_absolute(c3_path)
	ok(s4c.IsSaveBlocked and not s4c.Save(), "файл удалён снаружи: запрет держится")
	s4c.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	ok(not s4c.IsSaveBlocked and s4c.Save() and list_dir(c3).size() == 1, "после NewGame запись разрешена: " + str(list_dir(c3)))

	print("== D. Неизвестный предмет")
	var d := fresh_dir("d")
	var d_path := d + "/save.json"
	ok(json_a.contains('"baseId": "sword"'), "в сохранении A есть меч")
	write(d_path, json_a.replace('"baseId": "sword"', '"baseId": "ghost_blade"'))
	var s5 := make_session(d_path)
	var info_d: String = probe.LastLoadInfo(s5)
	ok(info_d == "error= warnings=ItemBaseMissing copy=", "профиль загружен с предупреждением: " + info_d)
	var desc_d: String = probe.Describe(s5)
	ok(desc_d.contains("lvl=3") and desc_d.contains("gold=137") and desc_d.contains("bag= ") and desc_d.contains("eq=Helmet:iron_helmet"), "остальное на месте, меча нет: " + desc_d)
	ok(FileAccess.file_exists(d_path) and list_dir(d).size() == 1, "файл не отложен")

	print("== E. Нет поля и неверные значения")
	var e := fresh_dir("e")
	var e_path := e + "/save.json"
	write(e_path, '{ "version": 1 }')
	var s6 := make_session(e_path)
	ok(probe.LastLoadInfo(s6).begins_with("error=MissingField"), "нет hero: MissingField: " + probe.LastLoadInfo(s6))
	ok(list_dir(e).size() == 1 and not FileAccess.file_exists(e_path), "файл отложен")
	write(e_path, '{ "version": 1, "hero": { "level": 0, "experience": 0, "unspentPoints": 0 }, "gold": 0 }')
	var r_e: String = probe.DoLoad(s6)
	ok(r_e.begins_with("ok=False missing=False error=Corrupted"), "уровень 0 из Restore: Corrupted: " + r_e)
	ok(list_dir(e).size() == 2, "второй файл тоже отложен")
	var r_missing: String = probe.DoLoad(s6)
	ok(r_missing.begins_with("ok=False missing=True error= "), "Load без файла: FileMissing, профиль не меняется: " + r_missing)

	print("== F. Сбой записи")
	var f := fresh_dir("f")
	var s7 := make_session(f + "/nope/save.json")
	var save_failed := []
	s7.connect("SaveFailed", func(msg): save_failed.append(msg))
	ok(not s7.Save(), "папки нет: Save() = false")
	ok(save_failed.size() == 1 and probe.LastSaveError(s7) != "", "SaveFailed и LastSaveError: " + probe.LastSaveError(s7))
	ok(not DirAccess.dir_exists_absolute(f + "/nope"), "папку Session не создал")

	var g := fresh_dir("g")
	var g_path := g + "/save.json"
	write(g_path, json_a)
	var s8 := make_session(g_path)
	ok(probe.Describe(s8) == desc_a, "загружено перед сбоем")
	s8.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	OS.execute("chmod", ["555", g])
	var g_failed := []
	s8.connect("SaveFailed", func(msg): g_failed.append(msg))
	ok(not s8.Save(), "папка только для чтения: Save() = false")
	ok(g_failed.size() == 1, "SaveFailed пришёл: " + probe.LastSaveError(s8))
	ok(read(g_path) == json_a, "старое сохранение цело")
	ok(list_dir(g).size() == 1, "временного файла нет")
	OS.execute("chmod", ["755", g])

	# Замена не удалась после записи временного: на месте save.json папка, rename поверх неё невозможен.
	var h := fresh_dir("h")
	var h_path := h + "/save.json"
	var s9 := make_session(h_path)
	DirAccess.make_dir_absolute(h_path)
	write(h_path + "/keep.txt", "keep")
	var h_failed := []
	s9.connect("SaveFailed", func(msg): h_failed.append(msg))
	ok(not s9.Save(), "замена не удалась: Save() = false")
	ok(h_failed.size() == 1, "SaveFailed: " + probe.LastSaveError(s9))
	ok(not FileAccess.file_exists(h_path + ".tmp"), "временный файл убран")
	ok(read(h_path + "/keep.txt") == "keep", "то, что лежало на месте, не тронуто")
	ok(s9.Save() == false and probe.LastSaveError(s9) != "", "LastSaveError держит текст")
	s8.Save()
	ok(s8.Save() and probe.LastSaveError(s8) == "", "после восстановления прав запись проходит, LastSaveError сброшен")

	print("== F2. Путь без имени файла")
	var s10 := make_session("user://")
	ok(not s10.HasSave, "HasSave = false для папки")
	var s10_failed := []
	s10.connect("SaveFailed", func(msg): s10_failed.append(msg))
	ok(s10.Save() == false, "SavePath = user://: Save() = false без исключения")
	ok(s10_failed.size() == 1 and probe.LastSaveError(s10) != "", "SaveFailed: " + probe.LastSaveError(s10))
	var s11 := make_session(f + "/")
	ok(s11.Save() == false and probe.LastSaveError(s11) != "", "путь с / на конце: Save() = false: " + probe.LastSaveError(s11))
	ok(list_dir(f).size() == 0, "в папке ничего не появилось")

	print("== user://")
	ok(FileAccess.file_exists(user_save) == user_save_existed, "user://save.json не появился: " + str(FileAccess.file_exists(user_save)))

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
