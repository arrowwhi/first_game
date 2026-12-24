extends SceneTree
# Админка данных: правка, запись, отмена, проверка перед записью, копии. Файлы данных пишутся, поэтому сценарий
# работает на копии проекта: внешний запуск (без --phase) копирует репозиторий в CHECKS_TMP/proj (клон APFS,
# без .git и build) и запускает в ней этот же сценарий по фазам, каждую отдельным процессом Godot:
#   --phase=edit   — правка числа врага и запись: файл, кеш, снимок баланса; повторная запись без диффа;
#                    «Отменить»; невалидное не пишется; копии врага, базы, бонуса, именного и способности
#                    регистрируются; неверные Id отклоняются; новый заход берёт новое число врага; лагерь и магазин
#                    с открытым профилем живут после правки базы предмета;
#   --phase=verify — новый запуск: правки и копии пережили перезапуск, предмет — с новым числом;
#   item_data_check.tscn и export_balance_data.gd --check в копии проекта — данные и снимок согласованы.
# Рабочая копия репозитория не меняется. Настоящий user://save.json не трогается: путь файла профиля подменяется.

const ITEMS := 0
const ABILITIES := 1
const ENEMIES := 2
const PHASE_LIMIT := 400  # секунд на один процесс внутри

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
		dir = OS.get_cache_dir().path_join("game_checks").path_join("admin_edit")
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func frames(n: int) -> void:
	for i in n:
		await process_frame

func text_of(path: String) -> String:
	return FileAccess.get_file_as_string(ProjectSettings.globalize_path(path))

func phase_arg() -> String:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--phase="):
			return a.substr(8)
	return ""

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	match phase_arg():
		"":
			await outer()
		"edit":
			await phase_edit()
		"verify":
			await phase_verify()
		var other:
			ok(false, "неизвестная фаза " + other)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)

# ---------- Внешний запуск: копия проекта и фазы ----------

# Команда идёт через файл скрипта: строку из аргумента «bash -c» Godot на macOS передаёт дальше так, что кавычки
# и переменные в ней теряются.
func sh(cmd: String) -> Array:
	var path := checks_tmp().path_join("cmd.sh")
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(cmd + "\n")
	f.close()
	var out := []
	var code := OS.execute("bash", [path], out, true)
	return [code, "".join(out)]

# Запуск Godot в копии проекта с пределом времени (perl alarm: в macOS нет timeout). Вывод — в журнал раннера,
# строки PASS/FAIL засчитываются здесь же, строку ИТОГ внутреннего процесса раннер не видит.
func inner(proj: String, title: String, args: String) -> int:
	var godot := OS.get_executable_path()
	var cmd := "cd '%s' && perl -e 'alarm shift; exec @ARGV' %d '%s' --headless --path . --fixed-fps 60 %s 2>&1" % [
		proj, PHASE_LIMIT, godot, args]
	print("--- ", title)
	var r := sh(cmd)
	var passed := 0
	var failed := 0
	for line in String(r[1]).split("\n"):
		if line.begins_with("ИТОГ:"):
			print("  (внутри) ", line)
			continue
		print(line)
		if line.begins_with("PASS "): passed += 1
		elif line.begins_with("FAIL "): failed += 1
	checks += passed
	fails += failed
	ok(r[0] == 0, "%s: код выхода %d (внутри PASS %d, FAIL %d)" % [title, r[0], passed, failed])
	return r[0]

func outer() -> void:
	var root_dir := ProjectSettings.globalize_path("res://").trim_suffix("/")
	var proj := checks_tmp().path_join("proj")
	var status_before: String = sh("cd '%s' && git status --porcelain -- data tests" % root_dir)[1]
	var r := sh("rm -rf '%s' && mkdir -p '%s' && cd '%s' && shopt -s dotglob && for f in *; do case \"$f\" in .git|build|.claude) continue;; esac; cp -cR \"$f\" '%s/' || exit 1; done" % [proj, proj, root_dir, proj])
	ok(r[0] == 0 and FileAccess.file_exists(proj + "/project.godot"), "копия проекта в CHECKS_TMP: " + str(r[1]).strip_edges())
	if r[0] != 0:
		return
	var script := "res://checks/admin/admin_edit.gd"
	inner(proj, "фаза edit", "-s %s -- --phase=edit" % script)
	inner(proj, "фаза verify", "-s %s -- --phase=verify" % script)
	inner(proj, "item_data_check.tscn в копии", "res://features/items/item_data_check.tscn")
	inner(proj, "снимок баланса в копии (--check)", "-s res://checks/balance/export_balance_data.gd -- --check")
	var status_after: String = sh("cd '%s' && git status --porcelain -- data tests" % root_dir)[1]
	ok(status_after == status_before, "данные и снимок рабочей копии не изменились (git status)")

# ---------- Фаза edit ----------

func open_admin() -> Control:
	var router: Node = root.get_node("SceneRouter")
	router.GoToMainMenu()
	await frames(5)
	router.GoToDataAdmin()
	await frames(5)
	return current_scene

func phase_edit() -> void:
	ok(ProjectSettings.globalize_path("res://").begins_with(checks_tmp()), "фаза edit идёт в копии проекта: " + ProjectSettings.globalize_path("res://"))
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = checks_tmp() + "/edit_save.json"
	session.NewGame(1)  # воин: в экипировке меч и щит

	# Кешированные экземпляры — как у игры, которая уже загрузила врага и базу.
	var minion_path := "res://data/enemies/skeleton_minion.tres"
	var cached_minion: Resource = load(minion_path)
	var cached_sword: Resource = load("res://data/items/bases/sword.tres")
	var old_speed: float = cached_minion.MoveSpeed
	var old_growth: float = cached_sword.LevelGrowth
	var new_speed := snappedf(old_speed + 0.75, 0.01)

	var a: Control = await open_admin()
	ok(a.name == "DataAdminScreen" and a.CanWrite, "админка открыта, запись разрешена")
	ok(a.ApplyNoticeText == "", "до первой записи строки «когда подействует» нет")

	# Правка числа и запись.
	var before := text_of(minion_path)
	a.Select(ENEMIES, "skeleton_minion")
	ok(a.EditField("MoveSpeed", new_speed), "правка скорости врага")
	ok(a.IsDirty(ENEMIES, "skeleton_minion") and not a.SaveButton.disabled, "враг отмечен изменённым, «Сохранить» включена")
	ok(a.EntryTitleText != "" and a.ListOf(ENEMIES).ShownKeys.size() > 0, "заголовок и список на месте")
	ok(text_of(minion_path) == before, "до «Сохранить» файл не изменён")
	ok(a.SaveAll(), "«Сохранить» прошла: " + a.StatusText)
	var after := text_of(minion_path)
	ok(after != before and after.contains("MoveSpeed = %s" % str(new_speed)), "файл врага записан с новой скоростью")
	ok(diff_lines(before, after) == 1, "дифф файла — одна строка (%d)" % diff_lines(before, after))
	ok(not a.IsDirty(ENEMIES, "skeleton_minion"), "после записи враг не изменён")
	ok(is_equal_approx(cached_minion.MoveSpeed, new_speed), "закешированный враг получил новое число: %s" % cached_minion.MoveSpeed)
	var snap: Dictionary = JSON.parse_string(text_of("res://tests/Balance/balance_data.json"))
	var snap_speed := -1.0
	for e in snap["enemies"]:
		if e["id"] == "skeleton_minion": snap_speed = e["moveSpeed"]
	ok(is_equal_approx(snap_speed, new_speed), "снимок баланса перезаписан: moveSpeed %s" % snap_speed)
	var notice: String = a.ApplyNoticeText
	ok(notice.contains("со следующего захода") and not notice.contains("перезапуска"),
		"после записи врага видно: действует со следующего захода (%s)" % notice)

	# Повторная запись без правок — без диффа: все файлы всех вкладок разом и ещё раз изменённый враг.
	var sums := data_sums()
	ok(a.ResaveAll(), "запись всех ресурсов без правок прошла: " + a.StatusText.left(80))
	var changed := []
	var sums_after := data_sums()
	for f in sums_after:
		if sums.get(f, "") != sums_after[f]: changed.append(f)
	ok(changed.is_empty() and sums.size() == sums_after.size(), "запись без правок не изменила ни одного файла data/ и снимка (%d файлов, изменены: %s)" % [sums.size(), changed])
	var t0 := text_of(minion_path)
	ok(a.Resave(ENEMIES, "skeleton_minion") and text_of(minion_path) == t0, "повторная запись изменённого врага без диффа")

	# «Отменить» — значения с диска.
	var armor_text := text_of(minion_path)
	a.Select(ENEMIES, "skeleton_minion")
	var armor: float = a.ResourceOf(ENEMIES, "skeleton_minion").Armor
	a.EditField("Armor", armor + 7.0)
	ok(a.IsDirty(ENEMIES, "skeleton_minion") and not a.RevertButton.disabled, "правка брони, «Отменить» включена")
	a.RevertButton.pressed.emit()
	ok(is_equal_approx(a.ResourceOf(ENEMIES, "skeleton_minion").Armor, armor) and not a.IsDirty(ENEMIES, "skeleton_minion"),
		"«Отменить» вернула броню из файла")
	ok(text_of(minion_path) == armor_text, "после «Отменить» файл не изменён")

	# Невалидное не пишется.
	var affix_path := "res://data/items/affixes/crit_chance.tres"
	var affix_text := text_of(affix_path)
	a.Select(ITEMS, "crit_chance")
	var amax: float = a.ResourceOf(ITEMS, "crit_chance").Max
	a.EditField("Min", amax + 1.0)
	ok(not a.SaveAll(), "бонус с минимумом больше максимума не записан")
	ok(a.StatusText.contains("Не записано") and a.StatusText.contains("больше"), "причина видна: " + a.StatusText.left(160))
	ok(text_of(affix_path) == affix_text, "файл бонуса не изменён")
	a.RevertButton.pressed.emit()
	var fb_path := "res://data/abilities/active/fireball.tres"
	var fb_text := text_of(fb_path)
	a.Select(ABILITIES, "fireball")
	a.EditField("MaxTakes", 2)
	ok(not a.SaveAll() and text_of(fb_path) == fb_text, "применяемая с пределом взятия 2 не записана: " + a.StatusText.left(160))
	a.RevertButton.pressed.emit()
	ok(not a.IsDirty(ABILITIES, "fireball") and not a.IsDirty(ITEMS, "crit_chance"), "невалидные правки отменены")

	# Числа врага: у EnemyDef нет ToSpec(), правила — в админке (AdminEnemyRules).
	var minion_text := text_of(minion_path)
	a.Select(ENEMIES, "skeleton_minion")
	a.EditField("AttackCooldown", 0.0)
	ok(not a.SaveAll() and text_of(minion_path) == minion_text, "враг с перезарядкой 0 не записан: " + a.StatusText.left(160))
	ok(a.StatusText.contains("больше нуля"), "причина видна: перезарядка должна быть больше нуля")
	a.RevertButton.pressed.emit()
	a.EditField("MoveSpeed", -5.0)
	ok(not a.SaveAll() and text_of(minion_path) == minion_text, "враг с отрицательной скоростью не записан: " + a.StatusText.left(160))
	a.RevertButton.pressed.emit()
	ok(is_equal_approx(cached_minion.MoveSpeed, new_speed), "закешированный враг не получил невалидных чисел")
	var archer_path := "res://data/enemies/skeleton_archer.tres"
	var archer_text := text_of(archer_path)
	a.Select(ENEMIES, "skeleton_archer")
	var preferred: float = a.ResourceOf(ENEMIES, "skeleton_archer").PreferredRange
	a.EditField("MinRange", preferred + 1.0)
	ok(not a.SaveAll() and text_of(archer_path) == archer_text, "стрелок с MinRange больше PreferredRange не записан: " + a.StatusText.left(160))
	a.RevertButton.pressed.emit()
	ok(not a.IsDirty(ENEMIES, "skeleton_minion") and not a.IsDirty(ENEMIES, "skeleton_archer"), "невалидные правки врагов отменены")

	# Флаг элиты (bool) правится и проходит правила врага без ложных отказов; запись — одна строка.
	a.Select(ENEMIES, "skeleton_minion")
	ok(a.EditField("IsElite", true) and a.SaveAll(), "флаг элиты у скелета записан: " + a.StatusText.left(160))
	var elite_text := text_of(minion_path)
	ok(elite_text.contains("IsElite = true") and elite_text.split("\n").size() == minion_text.split("\n").size() + 1
		and elite_text.replace("IsElite = true\n", "") == minion_text, "в файле врага добавлена только строка IsElite")
	ok(a.EditField("IsElite", false) and a.SaveAll(), "флаг элиты снят: " + a.StatusText.left(160))
	minion_text = text_of(minion_path)

	# Копия при несохранённых правках: кнопка выключена, запрос отклонён с подсказкой.
	a.Select(ENEMIES, "skeleton_minion")
	ok(not a.CopyButton.disabled, "без правок «Создать копию» включена")
	a.EditField("Armor", a.ResourceOf(ENEMIES, "skeleton_minion").Armor + 1.0)
	a.Select(ITEMS, "sword")
	ok(a.CopyButton.disabled and a.CopyButton.tooltip_text.contains("сначала сохраните или отмените правки"),
		"с несохранёнными правками другого ресурса «Создать копию» выключена: " + a.CopyButton.tooltip_text)
	ok(a.RequestCopy("sword_unsaved") != "" and not FileAccess.file_exists("res://data/items/bases/sword_unsaved.tres"),
		"копия при несохранённых правках не создана")
	a.CopyDialog.Close()
	a.Select(ENEMIES, "skeleton_minion")
	a.RevertButton.pressed.emit()
	ok(not a.CopyButton.disabled and text_of(minion_path) == minion_text, "после «Отменить» копия снова доступна, файл врага не изменён")

	# Копии.
	a.Select(ENEMIES, "skeleton_minion")
	ok(a.RequestCopy("Bad-Id") != "", "Id не в snake_case отклонён")
	ok(a.RequestCopy("sword") != "", "занятый Id отклонён (sword)")
	ok(a.RequestCopy("") != "", "пустой Id отклонён")
	ok(not FileAccess.file_exists("res://data/enemies/sword.tres"), "файл с отклонённым Id не создан")
	a.CopyDialog.Close()
	var copy_err: String = a.RequestCopy("skeleton_minion_admin")
	ok(copy_err == "", "копия врага создана " + copy_err)
	ok(FileAccess.file_exists("res://data/enemies/skeleton_minion_admin.tres"), "файл копии врага рядом с исходным")
	ok(a.EntryIds(ENEMIES).has("skeleton_minion_admin"), "копия врага в списке")
	ok(a.NotesOf(ENEMIES, "skeleton_minion_admin").contains("ни в одной волне"), "копия врага помечена: не стоит в волнах")
	ok(text_of("res://data/loot/loot_map.tres").contains("\"skeleton_minion_admin\""), "копия врага записана в карту добычи")
	var copy_text := text_of("res://data/enemies/skeleton_minion_admin.tres")
	ok(copy_text.contains("Id = \"skeleton_minion_admin\"") and copy_text.contains("MoveSpeed = %s" % str(new_speed)),
		"в копии новый Id и числа исходного")

	a.Select(ITEMS, "sword")
	ok(a.RequestCopy("sword_admin") == "", "копия базы создана")
	ok(text_of("res://data/items/item_database.tres").contains("sword_admin.tres"), "копия базы в item_database")
	a.Select(ITEMS, "crit_chance")
	ok(a.RequestCopy("crit_chance_admin") == "", "копия бонуса создана")
	var db_text := text_of("res://data/items/item_database.tres")
	ok(db_text.contains("crit_chance_admin.tres"), "копия бонуса в наборах исходного")
	a.Select(ITEMS, "dawn_blade")
	ok(a.RequestCopy("dawn_blade_admin") == "", "копия именного создана")
	var named_text := text_of("res://data/items/named/dawn_blade_admin.tres")
	ok(named_text.contains("sword.tres") and named_text.contains("NamedAffixDef"), "у копии именного ссылка на базу и свои бонусы")
	a.Select(ITEMS, "mana_regen")
	ok(a.RequestCopy("mana_regen_admin") != "", "бонус только у именных не копируется")
	a.CopyDialog.Close()
	a.Select(ABILITIES, "heal_power")
	ok(a.RequestCopy("heal_power_admin") == "", "копия усиления создана")
	ok(text_of("res://data/abilities/ability_pool.tres").contains("heal_power_admin.tres"), "копия усиления в ability_pool")
	ok(a.EntryIds(ABILITIES).has("heal_power_admin"), "копия усиления в списке")

	# Правка базы предмета при открытом профиле: в нём меч этой базы.
	a.Select(ITEMS, "sword")
	var sword_before := text_of("res://data/items/bases/sword.tres")
	var new_growth := snappedf(old_growth + 0.05, 0.001)
	a.EditField("LevelGrowth", new_growth)
	var expected := FileAccess.open(checks_tmp() + "/expected.json", FileAccess.WRITE)
	expected.store_string(JSON.stringify({"growth": new_growth, "speed": new_speed}))
	expected.close()
	# Кнопка «Сохранить» — как нажатие игрока.
	var save_start := Time.get_ticks_msec()
	a.SaveButton.pressed.emit()
	print("ADMIN: запись меча кнопкой — %d мс" % (Time.get_ticks_msec() - save_start))
	ok(not a.IsDirty(ITEMS, "sword") and a.StatusText.begins_with("Записано"), "правка роста меча записана: " + a.StatusText.left(120))
	notice = a.ApplyNoticeText
	ok(notice.contains("Изменения предметов и добычи вступят в силу после перезапуска игры"),
		"после записи предмета видно: предметы — после перезапуска (%s)" % notice)
	a.Select(ENEMIES, "skeleton_warrior")
	a.Select(ABILITIES, "heal")
	ok(a.ApplyNoticeText == notice and notice.contains("со следующего захода"),
		"обе строки остаются при переходе по вкладкам")
	ok(is_equal_approx(cached_sword.LevelGrowth, old_growth), "закешированная база меча до перезапуска прежняя")
	# Значок — ссылка на файл текстуры: запись базы и копии её не теряет.
	var sword_text := text_of("res://data/items/bases/sword.tres")
	ok(sword_text.contains("path=\"res://assets/own/ui/item_icons/broadsword.svg\"") and sword_text.contains("Icon = ExtResource("),
		"после записи меча ссылка на значок в файле осталась")
	ok(diff_lines(sword_before, sword_text) == 1, "дифф файла меча со значком — одна строка (%d)" % diff_lines(sword_before, sword_text))
	var sword_copy_text := text_of("res://data/items/bases/sword_admin.tres")
	ok(sword_copy_text.contains("item_icons/broadsword.svg") and sword_copy_text.contains("Icon = ExtResource("),
		"у копии базы ссылка на тот же значок")
	ok(named_text.contains("item_icons/") and named_text.contains("Icon = ExtResource("), "у копии именного ссылка на его значок")

	# Новый заход после возврата в меню.
	a.BackButton.pressed.emit()
	await frames(10)
	ok(current_scene.name == "MainMenu", "из админки в меню")
	router.GoToCamp()
	await frames(20)
	var camp: Control = current_scene
	ok(camp.name == "CampScreen", "лагерь открыт с профилем: " + camp.name)
	var shop: Control = camp.find_child("ShopScreen", true, false)
	ok(shop != null and shop.StockCellCount > 0, "магазин заполнен (%s ячеек)" % (shop.StockCellCount if shop else -1))
	router.GoToRun()
	await frames(10)
	var rc: Node = current_scene.get_node("Run")
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	rc.StartNextWave()
	var minion: Node = null
	for i in 600:
		await physics_frame
		for e in get_nodes_in_group("enemies"):
			if e.Def != null and e.Def.Id == "skeleton_minion":
				minion = e
		if minion != null:
			break
	ok(minion != null, "в заходе появился скелет")
	if minion != null:
		ok(is_equal_approx(minion.Def.MoveSpeed, new_speed), "скелет нового захода бежит с новой скоростью: %s" % minion.Def.MoveSpeed)
	current_scene.get_node("HudRoot").CampRequested.emit()
	await frames(20)
	ok(current_scene.name == "CampScreen", "заход → лагерь: " + current_scene.name)

# Контрольные суммы всех .tres под data/ и снимка баланса.
func data_sums() -> Dictionary:
	var sums := {"res://tests/Balance/balance_data.json": FileAccess.get_md5("res://tests/Balance/balance_data.json")}
	var dirs := ["res://data"]
	while not dirs.is_empty():
		var d: String = dirs.pop_back()
		for f in DirAccess.get_files_at(d):
			if f.get_extension() == "tres": sums[d.path_join(f)] = FileAccess.get_md5(d.path_join(f))
		for sub in DirAccess.get_directories_at(d):
			dirs.append(d.path_join(sub))
	return sums

func diff_lines(a: String, b: String) -> int:
	var la := a.split("\n")
	var lb := b.split("\n")
	if la.size() != lb.size():
		return absi(la.size() - lb.size()) + 1000
	var n := 0
	for i in la.size():
		if la[i] != lb[i]: n += 1
	return n

# ---------- Фаза verify: новый процесс ----------

func phase_verify() -> void:
	var session: Node = root.get_node("Session")
	session.SavePath = checks_tmp() + "/verify_save.json"
	session.NewGame(1)
	var a: Control = await open_admin()
	ok(a.name == "DataAdminScreen", "админка открыта после перезапуска")
	ok(a.EntryIds(ENEMIES).has("skeleton_minion_admin"), "копия врага пережила перезапуск")
	for id in ["sword_admin", "crit_chance_admin", "dawn_blade_admin"]:
		ok(a.EntryIds(ITEMS).has(id), "копия %s пережила перезапуск" % id)
	ok(a.EntryIds(ABILITIES).has("heal_power_admin"), "копия усиления пережила перезапуск")
	var db: Resource = load("res://data/items/item_database.tres")
	var found := false
	for b in db.Bases:
		if b.Id == "sword_admin": found = true
	ok(found, "игра видит копию базы в item_database")
	var minion: Resource = load("res://data/enemies/skeleton_minion.tres")
	var copy: Resource = load("res://data/enemies/skeleton_minion_admin.tres")
	ok(copy != null and is_equal_approx(copy.MoveSpeed, minion.MoveSpeed) and copy.StatRules == minion.StatRules,
		"копия врага: те же числа и та же ссылка на правила характеристик")
	var expected: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(checks_tmp() + "/expected.json"))
	ok(is_equal_approx(load("res://data/items/bases/sword.tres").LevelGrowth, expected["growth"]),
		"после перезапуска у меча новый рост за уровень")
	ok(is_equal_approx(minion.MoveSpeed, expected["speed"]), "после перезапуска у скелета новая скорость")
	var sword_def: Resource = load("res://data/items/bases/sword.tres")
	var sword_admin_def: Resource = load("res://data/items/bases/sword_admin.tres")
	ok(sword_def.Icon != null and sword_def.Icon.resource_path.ends_with("item_icons/broadsword.svg"), "после перезапуска у меча прежний значок")
	ok(sword_admin_def != null and sword_admin_def.Icon == sword_def.Icon, "у копии базы тот же значок, что у меча")
	a.BackButton.pressed.emit()
	await frames(10)
	root.get_node("SceneRouter").GoToCamp()
	await frames(20)
	ok(current_scene.name == "CampScreen", "лагерь открывается на изменённых данных")
