extends SceneTree
# Новый класс героя без кода: вкладка «Классы» админки данных и игра за этот класс. Файлы данных пишутся, поэтому
# сценарий работает на копии проекта (checks/common/project_copy.gd), каждая фаза — отдельный процесс Godot:
#   --phase=edit — копия воина «berserker»: файл, строка в Classes, стартовые предметы пусты, пометка, снимок;
#                  игра до перезапуска нового класса не видит; своё оружие — копия топора с этим классом, выбранная
#                  стартовой из списка; неверные правки (чужое и неизвестное оружие, щит без слота, неизвестный
#                  класс базы, занятый и неверный Id) не пишутся;
#   --phase=play — новый запуск: четвёртый класс в выборе новой игры и в списке лагеря, стартовый набор, свои базы
#                  характеристик, сохранение и загрузка, смена класса туда и обратно, заход начинается;
#   item_data_check.tscn и export_balance_data.gd --check в копии проекта.
# Рабочая копия репозитория не меняется. Проба: app/probes/ClassProbe.cs.

const ProjectCopy := preload("res://checks/common/project_copy.gd")
const ClassList := preload("res://checks/common/class_list.gd")
const ITEMS := 0
const CLASSES := 3
const NEW_CLASS := "berserker"
const NEW_WEAPON := "berserker_axe"
const CLASS_PATH := "res://data/classes/berserker.tres"
const RULES_PATH := "res://data/progression/profile_rules.tres"
const SNAPSHOT_PATH := "res://tests/Balance/balance_data.json"

var checks := 0
var fails := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		fails += 1
		print("FAIL ", msg)

func checks_tmp() -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks").path_join("admin_classes")
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func frames(n: int) -> void:
	for i in n:
		await process_frame

func text_of(path: String) -> String:
	return FileAccess.get_file_as_string(ProjectSettings.globalize_path(path))

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var phase := ""
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--phase="):
			phase = a.substr(8)
	match phase:
		"":
			outer()
		"edit":
			await phase_edit()
		"play":
			await phase_play()
		_:
			ok(false, "неизвестная фаза " + phase)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)

# ---------- Внешний запуск ----------

func inner(copy: RefCounted, title: String, args: String) -> void:
	var r: Array = copy.run_inside(title, args)
	checks += r[1]
	fails += r[2]
	ok(r[0] == 0, "%s: код выхода %d (внутри PASS %d, FAIL %d)" % [title, r[0], r[1], r[2]])

func outer() -> void:
	var copy := ProjectCopy.new(checks_tmp())
	var status_before: String = copy.data_status()
	var problem: String = copy.make()
	ok(problem == "", "копия проекта в CHECKS_TMP: " + problem)
	if problem != "":
		return
	var script := "res://checks/admin/admin_classes.gd"
	inner(copy, "фаза edit", "-s %s -- --phase=edit" % script)
	inner(copy, "фаза play", "-s %s -- --phase=play" % script)
	inner(copy, "item_data_check.tscn в копии", "res://features/items/item_data_check.tscn")
	inner(copy, "снимок баланса в копии (--check)", "-s res://checks/balance/export_balance_data.gd -- --check")
	ok(copy.data_status() == status_before, "данные и снимок рабочей копии не изменились (git status)")

# ---------- Фаза edit ----------

# Пункты выбора строки карточки (Id из метаданных); null — строки нет.
func choice(a: Control, property: String) -> OptionButton:
	var rows: Array = a.FieldDescriptions()
	for i in rows.size():
		if rows[i].begins_with(property + "|"):
			return a.Card.find_child("Field%d" % i, true, false)
	return null

func choice_ids(select: OptionButton) -> Array:
	var ids := []
	for i in select.item_count: ids.append(select.get_item_metadata(i))
	return ids

# Выбор в списке, как игрок: select сигнала не шлёт.
func pick(select: OptionButton, id: String) -> void:
	var index := ClassList.index_of(select, id)
	select.select(index)
	select.item_selected.emit(index)

# Правка, которую админка обязана отклонить: файлы целы, причина названа. Правка затем отменяется.
func rejected(a: Control, tab: int, id: String, property: String, value: Variant, reason: String, what: String) -> void:
	var path: String = a.ResourceOf(tab, id).resource_path
	var before := text_of(path)
	a.Select(tab, id)
	a.EditField(property, value)
	ok(not a.SaveAll() and text_of(path) == before, what + ": не записано")
	ok(a.StatusText.contains(reason), "%s: причина видна: %s" % [what, a.StatusText.left(200)])
	a.RevertButton.pressed.emit()

func phase_edit() -> void:
	ok(ProjectSettings.globalize_path("res://").begins_with(checks_tmp()), "фаза edit идёт в копии проекта")
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = checks_tmp() + "/edit_save.json"
	session.NewGame("warrior")
	router.GoToMainMenu()
	await frames(5)
	router.GoToDataAdmin()
	await frames(5)
	var a: Control = current_scene
	ok(a.name == "DataAdminScreen" and a.CanWrite, "админка открыта, запись разрешена")

	print("== Копия класса")
	a.Select(CLASSES, "warrior")
	await frames(2)
	ok(a.RequestCopy("mage") != "" and a.RequestCopy("Bad-Id") != "", "занятый и неверный Id отклонены")
	a.CopyDialog.Close()
	var rules_before := text_of(RULES_PATH)
	var error: String = a.RequestCopy(NEW_CLASS)
	ok(error == "", "копия воина создана " + error)
	ok(a.SelectedId == NEW_CLASS and a.EntryIds(CLASSES).has(NEW_CLASS), "копия выбрана и стоит в списке")
	var text := text_of(CLASS_PATH)
	ok(text.contains("Id = \"berserker\"") and text.contains("moves/shield_block.tres") and text.contains("models/knight_model.tscn"),
		"файл копии: свой Id, приём и модель воина")
	ok(not text.contains("\"sword\"") and not text.contains("\"wooden_shield\""), "стартовые оружие и щит воина в копию не попали")
	var rules_text := text_of(RULES_PATH)
	ok(rules_text.contains("data/classes/berserker.tres") and not rules_before.contains("berserker"), "копия записана в Classes правил профиля")
	# Дифф списка: одна новая ссылка и строка Classes; поля, равные умолчаниям кода (BackpackCapacity), остаются.
	var left := Array(rules_text.split("\n")).filter(func(l): return not l.begins_with("Classes = ") and not l.contains("berserker"))
	var was := Array(rules_before.split("\n")).filter(func(l): return not l.begins_with("Classes = "))
	ok(left == was and rules_text.count("berserker.tres") == 1, "остальные строки profile_rules.tres не изменились")
	ok(a.NotesOf(CLASSES, NEW_CLASS).to_lower().contains("у класса нет стартового оружия"), "пометка: " + a.NotesOf(CLASSES, NEW_CLASS))
	ok(a.ApplyNoticeText.contains("классов вступят в силу после перезапуска"), "видно, когда подействует: " + a.ApplyNoticeText)
	ok(snapshot_class() != null, "снимок баланса перезаписан: новый класс в нём есть")

	print("== Правка класса без оружия")
	ok(a.EditField("DisplayName", "Берсерк") and a.EditField("BaseStrength", 12.0) and a.EditField("BaseEndurance", 3.0), "название и базы правятся")
	ok(a.SaveAll(), "класс без стартового оружия записан: " + a.StatusText.left(200))
	ok(is_equal_approx(find_stat(snapshot_class(), 12.0), 12.0), "новая база характеристики в снимке")
	ok(load(RULES_PATH).Classes.size() == 3, "до перезапуска игра держит прежний список классов")

	print("== Своё оружие")
	a.Select(ITEMS, "axe")
	await frames(1)
	ok(a.RequestCopy(NEW_WEAPON) == "", "копия топора создана " + a.CopyDialog.ErrorText)
	await frames(1)
	var class_choice := choice(a, "HeroClass")
	ok(choice_ids(class_choice) == ["", "warrior", "archer", "mage", NEW_CLASS], "класс базы — из списка классов: %s" % [choice_ids(class_choice)])
	pick(class_choice, NEW_CLASS)
	ok(a.ResourceOf(ITEMS, NEW_WEAPON).HeroClass == NEW_CLASS, "база переведена на новый класс")
	ok(not a.NotesOf(CLASSES, NEW_CLASS).contains("Нет ни одной базы"), "пометка «нет базы оружия» снята: " + a.NotesOf(CLASSES, NEW_CLASS))
	a.Select(CLASSES, NEW_CLASS)
	await frames(1)
	var weapon_choice := choice(a, "StartingWeapon1")
	ok(choice_ids(weapon_choice) == ["", NEW_WEAPON], "стартовое оружие — только базы этого класса: %s" % [choice_ids(weapon_choice)])
	pick(weapon_choice, NEW_WEAPON)
	ok(a.SaveAll(), "база и класс записаны вместе: " + a.StatusText.left(200))
	ok(a.NotesOf(CLASSES, NEW_CLASS) == "", "пометок у класса больше нет")
	ok(text_of(CLASS_PATH).contains("StartingWeapon1 = \"berserker_axe\""), "стартовое оружие в файле класса")
	var snap = snapshot_class()
	ok(JSON.stringify(snap).contains(NEW_WEAPON), "стартовое оружие в снимке: %s" % JSON.stringify(snap))

	print("== Неверные правки")
	rejected(a, CLASSES, NEW_CLASS, "StartingWeapon2", "sword", "принадлежит классу «warrior»", "чужое стартовое оружие")
	rejected(a, CLASSES, NEW_CLASS, "StartingWeapon2", "no_such", "нет в списке предметов", "неизвестное стартовое оружие")
	rejected(a, CLASSES, NEW_CLASS, "StartingShield", NEW_WEAPON, "другой слот", "оружие в слоте щита")
	rejected(a, CLASSES, "warrior", "HasShieldSlot", false, "слота щита у класса нет", "щит без слота щита")
	rejected(a, CLASSES, NEW_CLASS, "BaseStrength", -1.0, "не меньше нуля", "отрицательная база")
	rejected(a, ITEMS, NEW_WEAPON, "HeroClass", "no_such_class", "принадлежит классу «no_such_class»", "неизвестный класс стартовой базы")
	rejected(a, ITEMS, "crossbow", "HeroClass", "no_such_class", "нет в списке классов", "неизвестный класс базы")
	rejected(a, ITEMS, "sword", "HeroClass", "mage", "принадлежит классу «mage»", "стартовый меч воина отдан магу")
	ok(not a.IsDirty(CLASSES, "warrior") and not a.IsDirty(CLASSES, NEW_CLASS) and not a.IsDirty(ITEMS, "sword"), "неверные правки отменены")

	a.BackButton.pressed.emit()
	await frames(10)
	current_scene.get_node("Center/Box/Buttons/NewGame").pressed.emit()
	await frames(10)
	ok(current_scene.name == "MainMenu" and current_scene.ClassButton(NEW_CLASS) == null, "до перезапуска нового класса в выборе нет")

func snapshot_class() -> Variant:
	var snap: Dictionary = JSON.parse_string(text_of(SNAPSHOT_PATH))
	return find_class(snap)

# Запись класса где-то внутри снимка: словарь с "class" == новый класс.
func find_class(node: Variant) -> Variant:
	if node is Dictionary:
		if node.get("class") == NEW_CLASS: return node
		for key in node:
			var found = find_class(node[key])
			if found != null: return found
	elif node is Array:
		for item in node:
			var found = find_class(item)
			if found != null: return found
	return null

func find_stat(node: Variant, value: float) -> float:
	if node is Dictionary:
		for key in node:
			if find_stat(node[key], value) == value: return value
	elif node is float and is_equal_approx(node, value):
		return value
	return -1.0

# ---------- Фаза play: новый процесс ----------

func phase_play() -> void:
	root.size = Vector2i(1152, 648)
	await process_frame
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	var probe = load("res://app/probes/ClassProbe.cs").new()
	session.SavePath = checks_tmp() + "/play_save.json"

	print("== Новая игра четвёртым классом")
	router.GoToMainMenu()
	await frames(5)
	var menu: Node = current_scene
	menu.get_node("Center/Box/Buttons/NewGame").pressed.emit()
	await frames(3)
	var button: Button = menu.ClassButton(NEW_CLASS)
	ok(menu.IsClassChoiceVisible and button != null and button.text == "Берсерк", "в выборе класса есть «Берсерк»")
	var fits := true
	for id in ["warrior", "archer", "mage", NEW_CLASS]:
		var b: Button = menu.ClassButton(id)
		if b == null or not root.get_visible_rect().encloses(b.get_global_rect()): fits = false
	ok(fits, "все четыре кнопки классов внутри окна 1152×648")
	button.pressed.emit()
	await frames(6)
	var camp: Node = current_scene
	ok(camp.name == "CampScreen" and probe.Class(session) == NEW_CLASS, "лагерь открыт, класс героя «%s»" % probe.Class(session))
	ok(probe.Kit(session) == "Weapon1=berserker_axe", "стартовый набор: " + probe.Kit(session))
	ok(is_equal_approx(probe.Strength(session), 12.0), "Сила — база нового класса: %s" % probe.Strength(session))
	ok(camp.ClassSelect.item_count == 4 and ClassList.selected(camp.ClassSelect) == NEW_CLASS
		and camp.ClassSelect.get_item_text(camp.ClassSelect.selected) == "Берсерк", "в списке лагеря четыре класса, выбран «Берсерк»")

	print("== Сохранение")
	var saved = JSON.parse_string(FileAccess.get_file_as_string(session.SavePath))
	ok(saved != null and saved["version"] == 3 and saved["hero"]["class"] == NEW_CLASS, "класс в файле сохранения — строковый Id")
	session.NewGame("archer")
	var loaded: String = probe.DoLoad(session)
	ok(loaded == "ok=True error= warnings=" and probe.Class(session) == NEW_CLASS, "сохранение загружено: " + loaded)

	print("== Смена класса в лагере")
	router.GoToCamp()
	await frames(5)
	camp = current_scene
	for id in ["mage", NEW_CLASS]:
		pick(camp.ClassSelect, id)
		await frames(1)
		ok(camp.IsClassConfirmVisible, "%s: вопрос о смене класса" % id)
		camp.ClassConfirmButton.pressed.emit()
		await frames(2)
		ok(probe.Class(session) == id and ClassList.selected(camp.ClassSelect) == id, "класс героя стал «%s»" % probe.Class(session))
	ok(probe.EquipNew(session, NEW_WEAPON, 1) == "None" and probe.EquipNew(session, "axe", 2) == "WrongClass",
		"своё оружие надевается, топор воина — нет")

	print("== Заход")
	router.GoToRun()
	await frames(8)
	var main: Node = current_scene
	ok(main.name == "Main", "заход начат")
	var rc: Node = main.get_node("Run")
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	rc.StartNextWave()
	await frames(5)
	var hero: Node3D = main.get_node("Hero")
	ok(rc.CurrentWave == 1, "волна 1 идёт")
	ok(hero.Weapon != null and hero.Weapon.Def.Id == "axe", "в руках героя топор (WeaponDef axe общий с базой воина)")
	ok(main.get_node("LootController").HeroClass == NEW_CLASS, "добыча знает новый класс")
	# Приём воина (блок щитом) у класса есть, а щита в стартовом наборе нет.
	ok(not hero.Shield.IsEquipped and not hero.DodgeRoll.Available and not hero.Barrier.Available, "без щита в наборе щит не надет, чужих приёмов нет")
	router.GoToCamp()
	await frames(8)
	ok(current_scene.name == "CampScreen", "возврат в лагерь")
