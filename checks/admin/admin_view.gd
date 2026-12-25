extends SceneTree
# Админка данных (features/dev_tools/admin/): вход, списки, числа, превью, клавиатура, размеры. Только читает:
# файлов данных не пишет (запись и копии — admin_edit.gd на копии проекта).
#   - кнопка «Админка» в главном меню есть в отладочной сборке, открывает экран, Esc и «Назад» возвращают в меню;
#   - списки вкладок содержат всё из item_database.tres, ability_pool.tres и папки data/enemies/;
#   - числа карточек совпадают со снимком баланса, который строит BalanceDataProbe (тот же код, что у админки);
#   - превью: предмет в ячейке и подсказке, карточка выбора способности, модель врага с клипом покоя;
#   - поиск и фильтр вида; Id не правится, ссылки только читаются; без правок «Сохранить» выключена;
#   - экран помещается в 1152×648 и 1152×864 (растяжение canvas_items + expand).
# Настоящий user://save.json не трогается: путь файла подменяется до первого экрана (папка CHECKS_TMP).

const ITEMS := 0
const ABILITIES := 1
const ENEMIES := 2
const CLASSES := 3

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
		dir = OS.get_cache_dir().path_join("game_checks").path_join("admin_view")
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func frames(n: int) -> void:
	for i in n:
		await process_frame

func near(a: float, b: float) -> bool:
	return absf(a - b) <= 1e-4 * maxf(1.0, absf(b))

func press_cancel() -> void:
	var ev := InputEventAction.new()
	ev.action = "ui_cancel"
	ev.pressed = true
	Input.parse_input_event(ev)
	await frames(1)
	var up := InputEventAction.new()
	up.action = "ui_cancel"
	up.pressed = false
	Input.parse_input_event(up)

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = checks_tmp() + "/save.json"
	session.NewGame("warrior")

	# ---------- Вход из меню и выход ----------
	router.GoToMainMenu()
	await frames(10)
	var button: Button = current_scene.find_child("Admin", true, false)
	ok(OS.is_debug_build(), "сборка отладочная (запуск из проекта)")
	ok(button != null and button.visible, "в меню есть кнопка «Админка»")
	button.pressed.emit()
	await frames(10)
	ok(current_scene.name == "DataAdminScreen", "кнопка открыла админку: " + current_scene.name)
	await press_cancel()
	await frames(10)
	ok(current_scene.name == "MainMenu", "Esc вернул в меню: " + current_scene.name)
	ok(router.GoToDataAdmin(), "роутер принимает переход в админку")
	await frames(10)
	var a: Control = current_scene
	ok(a.name == "DataAdminScreen", "админка открыта роутером")
	ok(a.CanWrite, "запуск из проекта: запись разрешена")
	ok(a.SaveButton.disabled, "без правок «Сохранить» выключена")
	ok(a.get_viewport().gui_get_focus_owner() == a.ListOf(ITEMS).Search, "фокус на поиске первой вкладки")

	# ---------- Списки ----------
	var db: Resource = load("res://data/items/item_database.tres")
	var pool: Resource = load("res://data/abilities/ability_pool.tres")
	var items: Array = a.EntryIds(ITEMS)
	var want_items := []
	for b in db.Bases: want_items.append(b.Id)
	for p in ["MeleeWeaponAffixes", "RangedWeaponAffixes", "MagicWeaponAffixes", "ShieldAffixes", "HelmetAffixes",
			"ChestAffixes", "BootsAffixes", "AmuletAffixes"]:
		for af in db.get(p):
			if not want_items.has(af.Id): want_items.append(af.Id)
	for n in db.NamedItems:
		want_items.append(n.Id)
		for na in n.Affixes:
			if not want_items.has(na.Affix.Id): want_items.append(na.Affix.Id)
	var missing := want_items.filter(func(id): return not items.has(id))
	ok(missing.is_empty(), "предметы: все базы, бонусы и именные из item_database (%d, нет: %s)" % [items.size(), missing])
	ok(items.size() == want_items.size(), "предметы: лишних строк нет (%d из %d)" % [items.size(), want_items.size()])

	var abilities: Array = a.EntryIds(ABILITIES)
	var want_ab := []
	for d in pool.Abilities: want_ab.append(d.Id)
	ok(abilities == want_ab, "способности: весь ability_pool по порядку (%d)" % abilities.size())

	var enemies: Array = a.EntryIds(ENEMIES)
	var want_en := []
	for f in DirAccess.get_files_at("res://data/enemies"):
		if f.get_extension() == "tres": want_en.append(f.get_basename())
	want_en.sort()
	var got_en := enemies.duplicate()
	got_en.sort()
	ok(got_en == want_en, "враги: все файлы data/enemies (%s)" % ", ".join(enemies))

	# ---------- Числа: снимок баланса из того же кода (BalanceDataProbe) ----------
	var probe = load("res://features/dev_tools/probes/BalanceDataProbe.cs").new()
	var snap: Dictionary = JSON.parse_string(probe.BuildJson())
	var bad := []
	for af in snap["affixes"]:
		var r: Resource = a.ResourceOf(ITEMS, af["id"])
		if r == null or not near(r.Min, af["min"]) or not near(r.Max, af["max"]): bad.append(af["id"])
	ok(bad.is_empty() and snap["affixes"].size() > 0, "бонусы: минимум и максимум совпадают со снимком (%d, расхождения: %s)" % [snap["affixes"].size(), bad])
	bad = []
	for b in snap["bases"]:
		var r: Resource = a.ResourceOf(ITEMS, b["id"])
		if r == null or not near(r.LevelGrowth, b["levelGrowth"]) or not near(r.Armor, b["armor"]):
			bad.append(b["id"])
		elif r.Weapon != null and (not near(r.Weapon.Damage, b["damage"]) or not near(r.Weapon.Range, b["range"])):
			bad.append(b["id"] + ":оружие")
	ok(bad.is_empty(), "базы: рост, броня, урон и дальность оружия совпадают со снимком (%d, расхождения: %s)" % [snap["bases"].size(), bad])
	bad = []
	for e in snap["enemies"]:
		var r: Resource = a.ResourceOf(ENEMIES, e["id"])
		for pair in [["Armor", "armor"], ["MoveSpeed", "moveSpeed"], ["AttackRange", "attackRange"],
				["AttackDamage", "attackDamage"], ["AttackWindup", "attackWindup"], ["AttackCooldown", "attackCooldown"]]:
			if r == null or not near(r.get(pair[0]), e[pair[1]]): bad.append("%s.%s" % [e["id"], pair[0]])
	ok(bad.is_empty(), "враги: броня, скорость, атака совпадают со снимком (%d, расхождения: %s)" % [snap["enemies"].size(), bad])
	bad = []
	for d in pool.Abilities:
		var r: Resource = a.ResourceOf(ABILITIES, d.Id)
		for prop in r.get_property_list():
			if prop["usage"] & PROPERTY_USAGE_STORAGE and (prop["type"] == TYPE_FLOAT or prop["type"] == TYPE_INT):
				if not near(float(r.get(prop["name"])), float(d.get(prop["name"]))): bad.append("%s.%s" % [d.Id, prop["name"]])
	ok(bad.is_empty(), "способности: все числа совпадают с файлами (расхождения: %s)" % [bad])

	# ---------- Карточка ----------
	ok(a.Select(ITEMS, "sword"), "выбран меч")
	await frames(2)
	var rows: Array = a.FieldDescriptions()
	var by_prop := {}
	for r in rows:
		var p: PackedStringArray = r.split("|")
		if not by_prop.has(p[0]): by_prop[p[0]] = p
	ok(by_prop.has("Id") and by_prop["Id"][3] == "False", "Id не правится")
	ok(by_prop.has("LevelGrowth") and by_prop["LevelGrowth"][3] == "True", "рост за уровень правится")
	ok(by_prop.has("Damage") and by_prop["Damage"][3] == "False" and by_prop["Damage"][4] == "1",
		"урон оружия виден под базой и только читается")
	ok(by_prop.has("Slot") and by_prop["Slot"][2] == "4", "слот — перечисление списком")
	ok(a.Card.FieldCount == rows.size(), "карточка показывает все строки (%d)" % rows.size())
	ok(a.ItemPreview.visible and a.ItemPreview.ItemName != "", "превью предмета: " + a.ItemPreview.ItemName)
	ok(a.ItemPreview.Cell.HasItem, "ячейка превью показывает предмет")
	var sword_icon: Texture2D = load("res://data/items/bases/sword.tres").Icon
	ok(by_prop.has("Icon") and by_prop["Icon"][3] == "False", "значок базы в карточке — строка только для чтения: " + str(by_prop.get("Icon", [])))
	ok(sword_icon != null and a.ItemPreview.Cell.get_node("IconBox/Icon").texture == sword_icon, "ячейка превью показывает значок базы меча")
	ok(not a.EditField("Id", "x"), "правка Id отклонена")
	ok(not a.IsDirty(ITEMS, "sword"), "меч не изменён")

	a.Select(ITEMS, "dawn_blade")
	await frames(2)
	ok(a.ItemPreview.ItemName != "", "превью именного: " + a.ItemPreview.ItemName)
	ok(a.ItemPreview.Cell.get_node("IconBox/Icon").texture == load("res://data/items/named/dawn_blade.tres").Icon, "ячейка превью именного — его собственный значок")
	a.Select(ITEMS, "mana_regen")
	await frames(2)
	ok(a.NotesOf(ITEMS, "mana_regen").contains("только у именных"), "бонус только у именных помечен: " + a.NotesOf(ITEMS, "mana_regen"))
	a.Select(ITEMS, "crit_chance")
	await frames(2)
	ok(a.ItemPreview.ItemName != "", "превью бонуса — предмет с этим бонусом: " + a.ItemPreview.ItemName)

	a.Select(ABILITIES, "fireball")
	await frames(2)
	ok(a.AbilityPreview.visible and not a.ItemPreview.visible, "превью способности — карточка выбора")
	a.Select(ABILITIES, "fireball_damage")
	await frames(2)
	var upg_rows: Array = a.FieldDescriptions()
	var upg := upg_rows.filter(func(r): return r.begins_with("Upgrades|"))
	ok(upg.size() == 1 and upg[0].split("|")[3] == "False", "у усиления «Улучшает» только читается")
	ok(upg_rows.any(func(r): return r.begins_with("MaxTakes|")), "у способности виден предел взятия")

	for id in snap["enemies"].map(func(e): return e["id"]):
		a.Select(ENEMIES, id)
		await frames(2)
		ok(a.EnemyPreview.visible and a.EnemyPreview.ModelName == "Model_" + id and a.EnemyPreview.PlayingClip != "",
			"превью врага %s: модель %s, клип %s" % [id, a.EnemyPreview.ModelName, a.EnemyPreview.PlayingClip])
	a.Select(ENEMIES, "skeleton_minion")
	await frames(2)
	var en_rows: Array = a.FieldDescriptions()
	ok(en_rows.any(func(r): return r.begins_with("Experience|")), "у врага видны опыт и таблица добычи")
	ok(en_rows.any(func(r): return r.begins_with("StatRules|") and r.split("|")[2] == "7"),
		"правила характеристик врага — одна строка ссылки")
	var elite_rows := en_rows.filter(func(r): return r.begins_with("IsElite|"))
	ok(elite_rows.size() == 1 and elite_rows[0].split("|")[1].begins_with("Элита") and elite_rows[0].split("|")[2] == "1"
		and elite_rows[0].split("|")[3] == "True", "флаг элиты виден с подписью и правится как флаг: %s" % [elite_rows])
	a.Select(ENEMIES, "elite_warrior")
	await frames(2)
	ok(a.ResourceOf(ENEMIES, "elite_warrior").IsElite, "у elite_warrior флаг элиты включён")

	# ---------- Классы героя ----------
	var profile_rules: Resource = load("res://data/progression/profile_rules.tres")
	var want_classes := []
	for c in profile_rules.Classes: want_classes.append(c.Id)
	ok(Array(a.EntryIds(CLASSES)) == want_classes and want_classes.size() > 0, "классы: весь список Classes по порядку (%s)" % [want_classes])
	for c in profile_rules.Classes:
		a.Select(CLASSES, c.Id)
		await frames(2)
		ok(a.EnemyPreview.visible and a.EnemyPreview.ModelName == "Model_" + c.Id and a.EnemyPreview.PlayingClip != "",
			"превью класса %s: модель %s, клип %s" % [c.Id, a.EnemyPreview.ModelName, a.EnemyPreview.PlayingClip])
		ok(a.NotesOf(CLASSES, c.Id) == "", "у класса %s пометок нет: %s" % [c.Id, a.NotesOf(CLASSES, c.Id)])
	a.Select(CLASSES, "warrior")
	await frames(2)
	var class_rows := {}
	for r in a.FieldDescriptions():
		var p: PackedStringArray = r.split("|")
		if not class_rows.has(p[0]): class_rows[p[0]] = p
	for prop in ["DisplayName", "HasShieldSlot", "BaseStrength", "BaseAgility", "BaseIntelligence", "BaseEndurance"]:
		ok(class_rows.has(prop) and class_rows[prop][3] == "True" and class_rows[prop][1] != prop, "класс: поле %s правится и подписано" % prop)
	for prop in ["StartingWeapon1", "StartingWeapon2", "StartingShield"]:
		ok(class_rows.has(prop) and class_rows[prop][2] == "8" and class_rows[prop][3] == "True", "класс: %s — выбор из списка" % prop)
	ok(class_rows["Id"][3] == "False" and class_rows["SecondaryMove"][3] == "False" and class_rows["Model"][3] == "False",
		"класс: Id, приём и модель только читаются")
	a.Select(ITEMS, "sword")
	await frames(1)
	ok(Array(a.FieldDescriptions()).any(func(r): return r.begins_with("HeroClass|") and r.split("|")[2] == "8" and r.split("|")[3] == "True"),
		"класс базы предмета — выбор из списка")

	# ---------- Поиск и фильтр ----------
	a.Select(ITEMS, "sword")
	await frames(1)
	var list = a.ListOf(ITEMS)
	list.Search.text = "dawn"
	list.Search.text_changed.emit("dawn")
	await frames(1)
	ok(list.ShownKeys.size() == 1 and list.ShownKeys[0].ends_with("dawn_blade.tres"), "поиск по Id: " + str(list.ShownKeys))
	list.Search.text = "Меч"
	list.Search.text_changed.emit("Меч")
	await frames(1)
	ok(list.ShownKeys.size() >= 1, "поиск по названию «Меч»: %d" % list.ShownKeys.size())
	list.Search.text = ""
	list.Search.text_changed.emit("")
	list.KindFilter.select(3)
	list.KindFilter.item_selected.emit(3)
	await frames(1)
	ok(list.ShownKeys.size() == db.NamedItems.size(), "фильтр «Именные»: %d" % list.ShownKeys.size())
	list.KindFilter.select(0)
	list.KindFilter.item_selected.emit(0)

	# ---------- Размеры ----------
	for tab in [ITEMS, ABILITIES, ENEMIES, CLASSES]:
		a.Select(tab, a.EntryIds(tab)[0])
		await frames(2)
		var need: Vector2 = a.get_node("Margin").get_combined_minimum_size()
		ok(need.x <= 1152 and need.y <= 648, "вкладка %d помещается в 1152×648: нужно %s" % [tab, need])
	a.CopyButton.pressed.emit()
	await frames(2)
	ok(a.CopyDialog.IsOpen, "«Создать копию» открывает окно")
	var dialog_need: Vector2 = a.CopyDialog.get_node("Center/Panel").get_combined_minimum_size()
	ok(dialog_need.x <= 1152 and dialog_need.y <= 648, "окно копии помещается: " + str(dialog_need))
	await press_cancel()
	await frames(2)
	ok(not a.CopyDialog.IsOpen and current_scene == a, "Esc закрыл окно копии, админка осталась")

	# ---------- «Назад» ----------
	a.BackButton.pressed.emit()
	await frames(10)
	ok(current_scene.name == "MainMenu", "«Назад» вернул в меню: " + current_scene.name)

	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
