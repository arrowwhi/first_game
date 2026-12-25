extends SceneTree
# Проверка шага 13 «классы героя» (DESIGN.md, 6.6) на живой игре: меню, лагерь, инвентарь, сохранение, заход.
# Запуск из корня репозитория: godot-mono --headless --path . --fixed-fps 60 -s checks/camp/hero_classes.gd [-- --shots=<папка>]
#   1. Новая игра каждым классом через меню: выбор класса, стартовый набор, слот щита, файл версии 3 с классом.
#   2. Смена класса в лагере: вопрос, «Отмена», смена с возвратом очков, стартовое оружие выдаётся один раз,
#      отказ при полном рюкзаке с текстом.
#   3. Инвентарь: чужое оружие не надевается (текст причины), подсказка с классом и цветом, у лучника слот щита
#      выключен и щит не надевается.
#   4. Сохранение версии 1 (до классов): класс по оружию в руках. Меч в руках → воин, лук снят в рюкзак; с полным
#      рюкзаком — сверх вместимости, видно в инвентаре и магазине; лагерь переписывает файл версией 3, перезагрузка
#      без потерь. Посох в руках и лук → маг: лук и щит в рюкзаке, очки не сброшены, меню называет мага, в заходе посох.
#      Версия 2 (класс номером): 3 → маг без предупреждений; номер 42 и неизвестный Id версии 3 → маг по посоху,
#      меню: «Класс в сохранении не распознан…».
#   5. Заход каждым классом: оружие в руке, X при пустом втором месте, ПКМ поднимает щит только у воина,
#      добыча знает класс; доля своего класса среди классовых предметов добычи около шанса из profile_rules.tres.
# Проба: app/probes/ClassProbe.cs. Настоящий user://save.json не трогается: путь Session подменён.

const ClassList := preload("res://checks/common/class_list.gd")
var base_dir := checks_tmp("classes")
const BACKPACK := 1
const EQUIPMENT := 0
const W1 := 1
const W2 := 2
const SHIELD := 3
const WARRIOR := "warrior"
const ARCHER := "archer"
const MAGE := "mage"
const LOOT_SEED := 13
var loot_seed := LOOT_SEED
const DROPS_PER_CLASS := 400
var failures := 0
var checks := 0
var shots_dir := ""
var session
var router
var probe
var rules: Resource

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
			DirAccess.make_dir_recursive_absolute(shots_dir)
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func frames(n: int) -> void:
	for i in n:
		await process_frame

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await process_frame
	await RenderingServer.frame_post_draw
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("  SHOT ", path)

func fresh_save(name: String) -> String:
	var path := base_dir + "/" + name + ".json"
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	session.SavePath = path
	return path

func read(path: String) -> String:
	return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

# Выбор класса в списке лагеря, как это делает игрок: Select не шлёт item_selected, поэтому сигнал шлём сами.
func select_class(camp: Node, heroClass: String) -> void:
	var index: int = ClassList.index_of(camp.ClassSelect, heroClass)
	camp.ClassSelect.select(index)
	camp.ClassSelect.item_selected.emit(index)
	await frames(1)

func class_title(heroClass: String) -> String:
	for def in rules.Classes:
		if def.Id == heroClass:
			return def.DisplayName
	return ""

# Зерно добычи главной сцены: node_added приходит раньше _Ready, поэтому зерно попадает в настройку добычи.
func seed_main(n: Node) -> void:
	if n.name == "Main" and "_lootSeed" in n:
		n.set("_lootSeed", loot_seed)

func run() -> void:
	root.size = Vector2i(1152, 648)
	await process_frame
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	probe = load("res://app/probes/ClassProbe.cs").new()
	rules = load("res://data/progression/profile_rules.tres")
	node_added.connect(seed_main)
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var user_save_existed := FileAccess.file_exists(user_save)
	ok(rules.Classes.size() == 3 and rules.DefaultClass == WARRIOR, "в profile_rules.tres три класса, по умолчанию воин")

	await new_game_each_class()
	await class_change_in_camp()
	await inventory_refusals()
	await old_save_version1(false)
	await old_save_version1(true)
	await old_save_version1_mage()
	await numbered_and_unknown_class()
	for cls in [WARRIOR, ARCHER, MAGE]:
		await run_as_class(cls)

	print("== Итог")
	ok(FileAccess.file_exists(user_save) == user_save_existed, "настоящий user://save.json не создан и не удалён")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	await frames(5)
	quit(1 if failures > 0 else 0)

# ---------- 1. Новая игра каждым классом ----------

func new_game_each_class() -> void:
	var expected := {
		WARRIOR: ["warrior", "Weapon1=sword,Shield=wooden_shield", true],
		ARCHER: ["archer", "Weapon1=bow", false],
		MAGE: ["mage", "Weapon1=staff", false],
	}
	for cls in [WARRIOR, ARCHER, MAGE]:
		var id: String = expected[cls][0]
		print("== 1. Новая игра: ", id)
		var path := fresh_save("new_" + id)
		var menu: Node = await go(router.GoToMainMenu)
		menu.get_node("Center/Box/Buttons/NewGame").pressed.emit()
		await frames(1)
		ok(menu.IsClassChoiceVisible and current_scene == menu, "%s: «Новая игра» открыла выбор класса" % id)
		ok(menu.ClassButton("warrior") != null and menu.ClassButton("archer") != null and menu.ClassButton("mage") != null,
			"%s: кнопки трёх классов" % id)
		if cls == ARCHER:
			await shot("01_menu_class_choice")
		var camp: Node = await go(menu.ClassButton(id).pressed.emit)
		ok(camp.name == "CampScreen", "%s: открыт лагерь" % id)
		ok(probe.Class(session) == cls, "%s: класс профиля %s" % [id, probe.Class(session)])
		ok(probe.Kit(session) == expected[cls][1] and probe.BagCount(session) == 0, "%s: стартовый набор «%s», рюкзак пуст" % [id, probe.Kit(session)])
		ok(probe.HasShieldSlot(session) == expected[cls][2], "%s: слот щита %s" % [id, probe.HasShieldSlot(session)])
		ok(ClassList.selected(camp.ClassSelect) == cls and camp.ClassSelect.get_item_text(camp.ClassSelect.selected) == class_title(cls),
			"%s: в лагере выбран класс «%s»" % [id, camp.ClassSelect.get_item_text(camp.ClassSelect.selected)])
		var json := read(path)
		var parsed = JSON.parse_string(json)
		ok(parsed != null and parsed["version"] == 3 and parsed["hero"]["class"] == cls, "%s: файл версии 3 с классом %s" % [id, cls])

# ---------- 2. Смена класса в лагере ----------

func class_change_in_camp() -> void:
	print("== 2. Смена класса в лагере")
	var path := fresh_save("change")
	session.NewGame(WARRIOR)
	var points: int = probe.LevelUpAndAllocate(session)
	var str_allocated: float = probe.Strength(session)
	ok(points > 0 and probe.Unspent(session) == points - 1, "новый уровень: очков %d, одно разложено в Силу" % points)
	var camp: Node = await go(router.GoToCamp)
	var stats: Node = camp.get_node("Layout/Tabs/StatsScreen")
	ok(stats.Remaining == points - 1, "экран характеристик: свободных очков %d" % stats.Remaining)

	await select_class(camp, ARCHER)
	ok(camp.IsClassConfirmVisible, "выбор лучника — вопрос о смене")
	ok(camp.ClassConfirmText == "Сменить класс на «Лучник»? Оружие и щит уйдут в рюкзак, очки характеристик вернутся.",
		"текст вопроса: " + camp.ClassConfirmText)
	await shot("02_camp_class_confirm")
	camp.ClassCancelButton.pressed.emit()
	await frames(1)
	ok(probe.Class(session) == WARRIOR and not camp.IsClassConfirmVisible, "«Отмена»: класс прежний, вопрос закрыт")
	ok(ClassList.selected(camp.ClassSelect) == WARRIOR, "«Отмена»: список вернулся к воину")

	await select_class(camp, ARCHER)
	var mtime_before := FileAccess.get_modified_time(path)
	camp.ClassConfirmButton.pressed.emit()
	await frames(3)
	ok(probe.Class(session) == ARCHER and ClassList.selected(camp.ClassSelect) == ARCHER, "«Сменить»: класс лучник, в списке лучник")
	ok(probe.Kit(session) == "Weapon1=bow", "надет стартовый лук: «%s»" % probe.Kit(session))
	var bag: String = probe.Bag(session)
	ok(bag.split(",").has("sword") and bag.split(",").has("wooden_shield"), "меч и щит ушли в рюкзак: %s" % bag)
	ok(probe.Unspent(session) == points and probe.Strength(session) < str_allocated, "очки вернулись: свободно %d, Сила %s → %s" % [probe.Unspent(session), str_allocated, probe.Strength(session)])
	ok(stats.Remaining == points, "экран характеристик видит возврат: %d" % stats.Remaining)
	var parsed = JSON.parse_string(read(path))
	ok(parsed != null and parsed["hero"]["class"] == ARCHER and FileAccess.get_modified_time(path) >= mtime_before, "смена сохранена в файл: класс 2")

	print("== 2b. Обратно в воина: стартовое оружие второй раз не выдаётся")
	var count_before: int = probe.BagCount(session)
	await select_class(camp, WARRIOR)
	camp.ClassConfirmButton.pressed.emit()
	await frames(2)
	ok(probe.Class(session) == WARRIOR and probe.Kit(session) == "", "воин без нового набора: надето «%s»" % probe.Kit(session))
	ok(probe.BagCount(session) == count_before + 1 and probe.Bag(session).count("sword") == 1 and probe.Bag(session).count("bow") == 1,
		"в рюкзаке один меч, один щит, один лук: %s" % probe.Bag(session))

	print("== 2c. Отказ: рюкзак полон")
	ok(probe.EquipFromBag(session, "sword", W1), "меч надет из рюкзака")
	probe.FillBag(session)
	var needed: int = probe.SpaceNeeded(session, MAGE)
	var kit_before: String = probe.Kit(session)
	ok(probe.BagFull(session) and needed == 1, "рюкзак полон, для смены нужно ячеек: %d" % needed)
	await select_class(camp, MAGE)
	camp.ClassConfirmButton.pressed.emit()
	await frames(2)
	ok(probe.Class(session) == WARRIOR and probe.Kit(session) == kit_before, "класс и снаряжение не изменились")
	ok(camp.StatusText == "Класс не сменён: нет места в рюкзаке. Нужно свободных ячеек: 1.", "строка состояния: " + camp.StatusText)
	ok(ClassList.selected(camp.ClassSelect) == WARRIOR and not camp.IsClassConfirmVisible, "после отказа в списке воин, вопрос закрыт")
	await shot("03_camp_class_refused")

# ---------- 3. Инвентарь: чужие предметы ----------

func inventory_refusals() -> void:
	print("== 3. Инвентарь: лук у воина")
	fresh_save("inventory")
	session.NewGame(WARRIOR)
	probe.AddToBag(session, "bow")
	var camp: Node = await go(router.GoToCamp)
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	var bow_from := Vector2i(BACKPACK, probe.BagIndexOf(session, "bow"))
	var w2 := Vector2i(EQUIPMENT, W2)
	inv.CellAt(w2).Dropped.emit(bow_from, w2)
	await frames(1)
	ok(inv.StatusText.begins_with("Не тот класс:") and inv.StatusText.contains("для класса Лучник"), "перетаскивание: отказ с причиной: " + inv.StatusText)
	ok(probe.Kit(session) == "Weapon1=sword,Shield=wooden_shield", "второе место пусто: %s" % probe.Kit(session))
	inv.CellAt(bow_from).DoubleClicked.emit(bow_from)
	await frames(1)
	ok(inv.StatusText.begins_with("Не тот класс:") and probe.Kit(session) == "Weapon1=sword,Shield=wooden_shield", "двойной щелчок: лук не надет: " + inv.StatusText)
	# Надетый меч на лук в рюкзаке — это обмен, то есть «надеть лук»: тоже отказ по классу, ничего не меняется.
	var bag_before: String = probe.Bag(session)
	inv.CellAt(bow_from).Dropped.emit(Vector2i(EQUIPMENT, W1), bow_from)
	await frames(1)
	ok(inv.StatusText.begins_with("Не тот класс:") and inv.StatusText.contains("для класса Лучник"), "меч на лук в рюкзаке: отказ с причиной: " + inv.StatusText)
	ok(probe.Kit(session) == "Weapon1=sword,Shield=wooden_shield" and probe.Bag(session) == bag_before, "меч на лук: снаряжение и рюкзак не изменились")
	await shot("04_inventory_wrong_class")

	inv.ShowTooltipFor(bow_from)
	await frames(1)
	var tip: Node = inv.get_node("Tooltip")
	var class_label: Label = tip.get_node("Box/HeroClass")
	ok(tip.HeroClassText == "Класс: Лучник" and class_label.visible, "подсказка лука: «%s»" % tip.HeroClassText)
	ok(class_label.has_theme_color_override("font_color"), "чужой класс в подсказке выделен цветом")
	await shot("05_tooltip_foreign_class")
	inv.ShowTooltipFor(Vector2i(EQUIPMENT, W1))
	await frames(1)
	ok(tip.HeroClassText == "Класс: Воин" and not class_label.has_theme_color_override("font_color"), "подсказка своего меча обычным цветом")
	tip.hide()

	print("== 3b. Лучник: слот щита выключен")
	await select_class(camp, ARCHER)
	camp.ClassConfirmButton.pressed.emit()
	await frames(2)
	ok(probe.Class(session) == ARCHER, "класс сменён на лучника")
	ok(inv.CellAt(Vector2i(EQUIPMENT, SHIELD)).Disabled, "ячейка щита выключена")
	var shield_from := Vector2i(BACKPACK, probe.BagIndexOf(session, "wooden_shield"))
	inv.CellAt(shield_from).DoubleClicked.emit(shield_from)
	await frames(1)
	ok(inv.StatusText == "У класса Лучник нет щита." and not probe.Kit(session).contains("Shield"), "щит не надет: " + inv.StatusText)
	bow_from = Vector2i(BACKPACK, probe.BagIndexOf(session, "bow"))
	inv.CellAt(w2).Dropped.emit(bow_from, w2)
	await frames(1)
	ok(probe.Kit(session) == "Weapon1=bow,Weapon2=bow", "второй лук лучнику надевается: %s (%s)" % [probe.Kit(session), inv.StatusText])
	await shot("06_inventory_archer")

# ---------- 4. Сохранение версии 1 ----------

func old_save_version1(full: bool) -> void:
	var tag := "полный рюкзак" if full else "рюкзак не полон"
	print("== 4. Сохранение версии 1 → воин (%s)" % tag)
	var path := fresh_save("v1_full" if full else "v1")
	session.NewGame(WARRIOR)
	if full:
		probe.FillBag(session)
	var bag_before: int = probe.BagCount(session)
	# До классов герой начинал с мечом и луком; в руках меч — класс по нему: воин, лук снимается в рюкзак.
	var json: String = probe.WriteVersion1(session, path, "sword", "bow", W1)
	var parsed = JSON.parse_string(json)
	ok(parsed != null and parsed["version"] == 1 and not parsed["hero"].has("class"), "%s: файл версии 1 без класса, меч в руках, лук во втором месте" % tag)
	session.NewGame(MAGE)
	var load_result: String = probe.DoLoad(session)
	print("  загрузка: ", load_result)
	ok(load_result.begins_with("ok=True"), "%s: загружено: %s" % [tag, load_result])
	ok(load_result.contains("ClassMissing") and load_result.contains("ForeignItemUnequipped"), "%s: предупреждения о классе и снятом луке" % tag)
	ok(load_result.contains("BackpackOverflow") == full, "%s: переполнение рюкзака %s" % [tag, "есть" if full else "нет"])
	ok(probe.Class(session) == WARRIOR and probe.Kit(session) == "Weapon1=sword,Shield=wooden_shield" and probe.ActiveWeapon(session) == W1,
		"%s: воин, меч и щит на месте, активно первое место: %s" % [tag, probe.Kit(session)])
	ok(probe.BagCount(session) == bag_before + 1 and probe.Bag(session).ends_with("bow") and probe.Bag(session).count("sword") == 0,
		"%s: лук в конце рюкзака, стартовый набор не выдан заново (%d/%d)" % [tag, probe.BagCount(session), probe.BagCapacity(session)])
	ok((probe.BagCount(session) > probe.BagCapacity(session)) == full, "%s: сверх вместимости только при полном рюкзаке" % tag)

	# Меню говорит о переводе своими словами: ничего не пропало, рюкзак переполнен — только при полном.
	var menu: Node = await go(router.GoToMainMenu)
	var expected_message := "Сохранение переведено на классы героя: герой продолжает с классом «%s». Оружие и щит, которые классу не подходят, перенесены в рюкзак." % class_title(WARRIOR)
	if full:
		expected_message += " Рюкзак переполнен: освободите место в лагере."
	ok(menu.MessageText == expected_message, "%s: сообщение меню: %s" % [tag, menu.MessageText])
	var camp: Node = await go(router.GoToCamp)
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	var last: int = probe.BagCount(session) - 1
	ok(inv.CellAt(Vector2i(BACKPACK, last)) != null and inv.CellAt(Vector2i(BACKPACK, last)).HasItem, "%s: ячейка с луком видна в инвентаре" % tag)
	var shop: Node = camp.get_node("Layout/Tabs/ShopScreen")
	ok(shop.BackpackCellCount >= probe.BagCount(session), "%s: в магазине ячеек рюкзака %d" % [tag, shop.BackpackCellCount])
	if full:
		await shot("07_inventory_overflow")
	var saved = JSON.parse_string(read(path))
	ok(saved != null and saved["version"] == 3 and saved["hero"]["class"] == WARRIOR, "%s: лагерь переписал файл версией 3 с классом воина" % tag)
	var count: int = probe.BagCount(session)
	var again: String = probe.DoLoad(session)
	ok(again == "ok=True error= warnings=" + ("BackpackOverflow" if full else "") and probe.BagCount(session) == count,
		"%s: перезагрузка без потерь: %s" % [tag, again])

# Сохранение версии 1 героя, который бегал с посохом (в руках) и луком: класс берётся по оружию в руках — маг.
func old_save_version1_mage() -> void:
	print("== 4b. Сохранение версии 1 с посохом в руках → маг")
	var path := fresh_save("v1_mage")
	session.NewGame(WARRIOR)
	probe.LevelUpAndAllocate(session)
	var unspent: int = probe.Unspent(session)
	var allocated_str: int = probe.Allocated(session, 1)
	var json: String = probe.WriteVersion1(session, path, "staff", "bow", W1)
	var parsed = JSON.parse_string(json)
	ok(parsed != null and parsed["version"] == 1 and parsed["equipment"]["activeWeapon"] == W1, "файл версии 1: посох в первом месте (в руках), лук во втором, щит")
	session.NewGame(ARCHER)
	var load_result: String = probe.DoLoad(session)
	print("  загрузка: ", load_result)
	ok(load_result.begins_with("ok=True") and load_result.contains("ClassMissing") and load_result.contains("ForeignItemUnequipped"), "загружено с переводом на классы: " + load_result)
	ok(probe.Class(session) == MAGE and probe.Kit(session) == "Weapon1=staff" and probe.ActiveWeapon(session) == W1,
		"маг, в руках посох: %s" % probe.Kit(session))
	var bag: Array = Array(probe.Bag(session).split(","))
	ok(bag.has("bow") and bag.has("wooden_shield") and not bag.has("staff"), "лук и щит в рюкзаке: %s" % probe.Bag(session))
	# Очки остаются; база Силы — мага (0, mage.tres), поэтому Сила равна разложенным в неё очкам.
	ok(probe.Unspent(session) == unspent and probe.Allocated(session, 1) == allocated_str and is_equal_approx(probe.Strength(session), allocated_str),
		"очки при переводе не сброшены, Сила = база мага 0 + %d очков: %s" % [allocated_str, probe.Strength(session)])
	var menu: Node = await go(router.GoToMainMenu)
	ok(menu.MessageText.begins_with("Сохранение переведено на классы героя: герой продолжает с классом «%s»." % class_title(MAGE)),
		"сообщение меню называет мага: " + menu.MessageText)
	var main: Node = await go(router.GoToRun)
	var rc: Node = main.get_node("Run")
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	var hero: Node3D = main.get_node("Hero")
	ok(hero.Weapon != null and hero.Weapon == hero.GetWeapon(0) and hero.GetWeapon(0).Def.Id == "staff" and hero.GetWeapon(1) == null,
		"в заходе в руках посох, второй слот пуст")
	ok(not hero.Shield.IsEquipped, "щита у мага нет")

# Версия 2 хранила класс номером: известный номер читается молча, неизвестный — как неизвестный Id версии 3:
# класс по оружию в руках, меню говорит своими словами.
func numbered_and_unknown_class() -> void:
	print("== 4c. Сохранение версии 2 с номером класса и неизвестный класс")
	var path := fresh_save("v2_mage")
	session.NewGame(MAGE)
	probe.WriteWithClass(session, path, MAGE)
	write_version2(path, 3)
	session.NewGame(WARRIOR)
	var load_result: String = probe.DoLoad(session)
	ok(load_result == "ok=True error= warnings=", "версия 2 с номером 3 загружена без предупреждений: " + load_result)
	ok(probe.Class(session) == MAGE and probe.Kit(session) == "Weapon1=staff", "номер 3 — маг: %s" % probe.Kit(session))

	for tag in ["v2_unknown", "v3_unknown"]:
		path = fresh_save(tag)
		session.NewGame(MAGE)
		probe.WriteWithClass(session, path, "removed_class")
		if tag == "v2_unknown":
			write_version2(path, 42)
		session.NewGame(WARRIOR)
		load_result = probe.DoLoad(session)
		ok(load_result == "ok=True error= warnings=UnknownClass", "%s: загружено с предупреждением о классе: %s" % [tag, load_result])
		ok(probe.Class(session) == MAGE and probe.Kit(session) == "Weapon1=staff", "%s: маг по посоху в руках: %s" % [tag, probe.Kit(session)])
		var menu: Node = await go(router.GoToMainMenu)
		ok(menu.MessageText == "Класс в сохранении не распознан: герой продолжает с классом «%s»." % class_title(MAGE),
			"%s: сообщение меню без «пропущено»: %s" % [tag, menu.MessageText])

# Переписывает файл текущей версии так, как его писала версия 2: класс и выданные наборы номерами.
func write_version2(path: String, number: int) -> void:
	var data: Dictionary = JSON.parse_string(read(path))
	data["version"] = 2
	data["hero"]["class"] = number
	data["hero"]["startingKitsGiven"] = [3]
	# JSON.parse_string делает все числа дробными: «3.0» игра целым не считает, поэтому хвосты «.0» срезаются.
	var text := RegEx.create_from_string("(\\d)\\.0(?=[,\\s\\]}])").sub(JSON.stringify(data, "  "), "$1", true)
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()

# ---------- 5. Заход классом ----------

func run_as_class(cls: String) -> void:
	print("== 5. Заход классом ", cls)
	fresh_save("run_%s" % cls)
	session.NewGame(cls)
	loot_seed = LOOT_SEED + 1 + [WARRIOR, ARCHER, MAGE].find(cls)  # своё зерно у каждого класса: доли независимы
	var main: Node = await go(router.GoToRun)
	ok(main.name == "Main", "класс %s: заход начат" % cls)
	var rc: Node = main.get_node("Run")
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	rc.StartNextWave()
	await frames(2)
	main.get_node("Enemies").process_mode = Node.PROCESS_MODE_DISABLED
	var hero: Node3D = main.get_node("Hero")
	var loot: Node = main.get_node("LootController")
	var weapon_id := {WARRIOR: "sword", ARCHER: "bow", MAGE: "staff"}
	ok(hero.Weapon != null and hero.GetWeapon(0).Def.Id == weapon_id[cls] and hero.GetWeapon(1) == null,
		"класс %s: в руке стартовое оружие %s, второй слот пуст" % [cls, weapon_id[cls]])
	ok(loot.HeroClass == cls and is_equal_approx(loot.OwnClassChance, rules.OwnClassItemChance), "класс %s: добыча знает класс и шанс %s" % [cls, loot.OwnClassChance])
	ok(hero.Shield.IsEquipped == (cls == WARRIOR), "класс %s: щит надет только у воина" % cls)
	var slot: int = hero.ActiveSlot
	press("swap_weapon", true)
	await frames(2)
	press("swap_weapon", false)
	ok(hero.ActiveSlot == slot and hero.Weapon != null, "класс %s: X при пустом втором месте оружие не меняет" % cls)
	press("block", true)
	await frames(10)
	ok(hero.Shield.IsRaised == (cls == WARRIOR), "класс %s: ПКМ поднимает щит только у воина (%s)" % [cls, hero.Shield.IsRaised])
	press("block", false)
	await frames(2)

	# Доля своего класса: усиленный воин роняет предмет всегда (elite_enemy.tres ItemChance 1). Предметы ложатся далеко
	# от героя, считаются и убираются пачками.
	var far := Vector3(hero.global_position.x + 40.0, 0.0, hero.global_position.z + 40.0)
	var total := 0
	var classed := 0
	var own := 0
	for i in DROPS_PER_CLASS:
		loot.DropFor("elite_warrior", far)
		if i % 50 == 49 or i == DROPS_PER_CLASS - 1:
			await frames(2)  # подборы появляются в сцене не сразу
			var c: PackedInt32Array = probe.PickupClasses(loot, cls)
			total += c[0]
			classed += c[1]
			own += c[2]
			loot.ClearArena()
			await frames(1)
	var share: float = float(own) / maxi(classed, 1)
	print("  INFO класс %s: предметов %d, классовых %d, своих %d (%.1f%%)" % [cls, total, classed, own, share * 100.0])
	ok(total == DROPS_PER_CLASS and absf(share - rules.OwnClassItemChance) <= 0.08,
		"класс %s: %d предметов, своих среди классовых %.1f%% (шанс %s ± 8%%)" % [cls, total, share * 100.0, rules.OwnClassItemChance])

func press(action: String, pressed: bool) -> void:
	var e := InputEventAction.new()
	e.action = action
	e.pressed = pressed
	Input.parse_input_event(e)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
