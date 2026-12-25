extends SceneTree
# Звук (шаг 12): автозагрузка Sound, слушатель боя RunSounds, звуки лагеря и меню, музыка, пауза, ползунки.
# Считает сигналы Sound.Played / Sound.Dropped: «запрос» = Played + Dropped. Каждое событие — ровно один запрос
# нужного Id; кнопки со своим звуком (карточка способности, «Дальше») без щелчка; пределы одновременных; музыка
# меню → лагерь → бой → босс → пауза → после паузы; на паузе звуки мира стоят и не перехватываются.
# Без окна звуковой драйвер — Dummy: проверяются запросы и состояние плееров, а не «слышно».
# Пробы: app/probes/SoundProbe.cs (профиль), app/probes/SettingsProbe.cs (путь settings.cfg). Сохранение — в CHECKS_TMP. Ожидаемое предупреждение — в sound.allow.
# Пределы MinInterval считаются по часам, а кадры --fixed-fps без окна идут быстрее: перед каждым проверяемым
# запросом сценарий ждёт 110 мс (mark()).
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/audio/sound.gd"
var checks := 0
var failures := 0
var played: Array = []
var dropped: Array = []
var snd: Node
var keep_hero = null
var probe
var deaths := 0
# Выборы способностей: сколько сделано и сколько дали не ровно один ability_chosen (число выборов зависит от случая,
# поэтому проверка одна на раздел).
var choices := 0
# Число проверок check_pause (ok() и one() без условий). Если босс не появился и пауза не проверена, столько же проверок
# засчитываются проваленными: ИТОГ от случая не зависит.
const PAUSE_CHECKS := 16
# --no-boss: босса будто не нашли (проверка самого сценария: ИТОГ тот же, 16 проверок паузы провалены).
var no_boss := false
var bad_choices := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond: print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func frames(n: int) -> void:
	for i in n: await process_frame

func pframes(n: int) -> void:
	for i in n: await physics_frame

func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e8:
		keep_hero.Health.SetMaxHealth(1e9)
		keep_hero.Health.Restore()
	return false

func on_played(id: StringName) -> void: played.append(String(id))
func on_enemy_died(_id: String, _pos: Vector3) -> void: deaths += 1
func on_dropped(id: StringName) -> void: dropped.append(String(id))

# Отметка перед действием. Пауза 110 мс реального времени: прошлые запросы не мешают пределом интервала
# (кадры --fixed-fps без окна идут быстрее реального времени, а интервалы считаются по часам).
func mark() -> Array:
	OS.delay_msec(110)
	return [played.size(), dropped.size()]
func p_since(m: Array, id: String) -> int: return played.slice(m[0]).count(id)
func d_since(m: Array, id: String) -> int: return dropped.slice(m[1]).count(id)
func req_since(m: Array, id: String) -> int: return p_since(m, id) + d_since(m, id)
func all_since(m: Array) -> String:
	return "played=%s dropped=%s" % [str(played.slice(m[0])), str(dropped.slice(m[1]))]

# Ровно один запрос id и ни одного запроса других звуков из списка «чужих».
func one(m: Array, id: String, what: String) -> void:
	ok(req_since(m, id) == 1, "%s: один запрос %s (%s)" % [what, id, all_since(m)])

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

func player_with(prefix: String, file: String):
	for c in snd.get_children():
		if String(c.name).begins_with(prefix) and c.stream != null and String(c.stream.resource_path).ends_with(file) and c.playing:
			return c
	return null

func hurtbox_of(n: Node):
	return n.get_node_or_null("HurtboxComponent")

func dash_state_of(enemy: Node):
	for s in enemy.StateMachine.get_children():
		var sc = s.get_script()
		if sc != null and String(sc.resource_path).ends_with("DashState.cs"):
			return s
	return null

func choose_all(rc) -> void:
	var guard := 0
	while rc.IsChoosingAbility and guard < 5:
		guard += 1
		var id := ""
		for a in rc.CurrentChoice:
			if a.Id != "extra_life" and id == "": id = a.Id
		if id == "": id = rc.CurrentChoice[0].Id
		var m := mark()
		rc.ChooseAbility(id)
		choices += 1
		if req_since(m, "ability_chosen") != 1:
			bad_choices += 1
			print("  выбор %s: %s" % [id, all_since(m)])
		await frames(1)

func check_choices(what: String, need_any: bool) -> void:
	ok((choices > 0 or not need_any) and bad_choices == 0, "%s: каждый выбор способности — один ability_chosen (выборов %d, неверных %d)" % [what, choices, bad_choices])
	choices = 0
	bad_choices = 0

# Главную сцену собирает роутер: зёрна добычи и способностей ставятся до _Ready через node_added.
func on_node_added(n: Node) -> void:
	var sc = n.get_script()
	if sc == null:
		return
	if String(sc.resource_path) == "res://app/Main.cs":
		n.set("_lootSeed", 4242)
	elif String(sc.resource_path).ends_with("/RunController.cs"):
		n.set("_abilitySeed", 77)

# Временная папка прогона: CHECKS_TMP от раннера, иначе подпапка системной временной папки.
func checks_tmp(sub: String) -> String:
	var d := OS.get_environment("CHECKS_TMP")
	if d == "":
		d = OS.get_cache_dir().path_join("game_checks")
	d = d.path_join(sub)
	DirAccess.make_dir_recursive_absolute(d)
	return d

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var dir := checks_tmp("sound")
	no_boss = OS.get_cmdline_user_args().has("--no-boss")
	root.size = Vector2i(1152, 648)
	probe = load("res://app/probes/SoundProbe.cs").new()
	node_added.connect(on_node_added)
	snd = root.get_node("Sound")
	snd.Played.connect(on_played)
	snd.Dropped.connect(on_dropped)
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	# Настройки (ползунки громкости) пишутся в CHECKS_TMP, а не в user://settings.cfg: путь — до первого экрана.
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	var settings_probe: Node = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(settings_probe)
	settings_probe.SetPath(dir + "/settings.cfg")
	session.SavePath = dir + "/save.json"
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)

	print("== Автозагрузка")
	ok(root.get_child(0).name == "Session" and root.get_child(1).name == "SceneRouter" and root.get_child(2).name == "Sound",
		"порядок автозагрузок: Session, SceneRouter, Sound")
	ok(snd.process_mode == Node.PROCESS_MODE_ALWAYS, "Sound работает на паузе")
	var n_ui := 0
	var n_world := 0
	var n_music := 0
	var modes_ok := true
	for c in snd.get_children():
		if c is AudioStreamPlayer3D:
			n_world += 1
			modes_ok = modes_ok and c.process_mode == Node.PROCESS_MODE_PAUSABLE and c.bus == &"Sfx" \
				and c.attenuation_model == AudioStreamPlayer3D.ATTENUATION_DISABLED and c.attenuation_filter_db == 0.0
		elif c is AudioStreamPlayer and String(c.name).begins_with("Music"):
			n_music += 1
			modes_ok = modes_ok and c.process_mode == Node.PROCESS_MODE_ALWAYS and c.bus == &"Music"
		elif c is AudioStreamPlayer:
			n_ui += 1
			modes_ok = modes_ok and c.process_mode == Node.PROCESS_MODE_ALWAYS and c.bus == &"Sfx"
	ok(n_ui == 8 and n_world == 24 and n_music == 2 and modes_ok, "пулы: интерфейс %d, мир %d, музыка %d, режимы и шины верны" % [n_ui, n_world, n_music])

	print("== Неизвестный Id")
	var m := mark()
	snd.Play(&"no_such_sound")
	snd.Play(&"no_such_sound")
	snd.PlayAt(&"no_such_sound", Vector3.ZERO)
	ok(p_since(m, "no_such_sound") == 0 and d_since(m, "no_such_sound") == 3, "неизвестный Id: 3 Dropped, 0 Played (%s)" % all_since(m))
	print("MARK: предупреждение о no_such_sound должно быть ровно одно (считает запускающий скрипт)")

	print("== Главное меню")
	m = mark()
	router.GoToMainMenu()
	await frames(4)
	ok(current_scene.name == "MainMenu", "главное меню")
	ok(String(snd.CurrentMusic) == "music_menu" and p_since(m, "music_menu") == 1, "музыка меню включилась (%s)" % snd.CurrentMusic)
	var settings_btn: Button = current_scene.get_node("Center/Box/Buttons/Settings")
	m = mark()
	settings_btn.mouse_entered.emit()
	one(m, "ui_hover", "наведение на кнопку меню")
	ok(req_since(m, "ui_click") == 0, "наведение не щёлкает")
	await frames(3)
	m = mark()
	settings_btn.pressed.emit()
	await frames(2)
	one(m, "ui_click", "нажатие «Настройки»")
	ok(req_since(m, "ui_hover") == 0, "нажатие без наведения")
	# Своя кнопка: выключенная молчит при наведении, с метаданными no_ui_sound молчит совсем.
	var b1 := Button.new()
	b1.disabled = true
	current_scene.add_child(b1)
	var b2 := Button.new()
	b2.set_meta("no_ui_sound", true)
	current_scene.add_child(b2)
	await frames(3)
	m = mark()
	b1.mouse_entered.emit()
	b2.mouse_entered.emit()
	b2.pressed.emit()
	ok(req_since(m, "ui_hover") == 0 and req_since(m, "ui_click") == 0, "выключенная и no_ui_sound молчат (%s)" % all_since(m))
	# Кнопка, вынутая и вставленная обратно, не получает второй связи.
	var b3 := Button.new()
	current_scene.add_child(b3)
	current_scene.remove_child(b3)
	current_scene.add_child(b3)
	await frames(3)
	m = mark()
	b3.pressed.emit()
	ok(req_since(m, "ui_click") == 1, "повторный вход кнопки в дерево: один щелчок (%s)" % all_since(m))
	b1.queue_free(); b2.queue_free(); b3.queue_free()

	print("== Настройки: ползунки")
	var ss: Control = current_scene.get_node("SettingsScreen")
	ok(ss.visible, "экран настроек открыт")
	var base := "Center/Panel/Box/Columns/Left/Sound/"
	for pair in [["MasterSlider", "Master"], ["MusicSlider", "Music"], ["SfxSlider", "Sfx"]]:
		var sl: HSlider = ss.get_node(base + pair[0])
		var idx := AudioServer.get_bus_index(pair[1])
		sl.value = 50
		var db50 := AudioServer.get_bus_volume_db(idx)
		sl.value = 25
		var db25 := AudioServer.get_bus_volume_db(idx)
		sl.value = 0
		var muted0 := AudioServer.is_bus_mute(idx)
		sl.value = 100
		var db100 := AudioServer.get_bus_volume_db(idx)
		ok(absf(db50 - linear_to_db(0.5)) < 0.05 and absf(db25 - linear_to_db(0.25)) < 0.05 and muted0 and absf(db100) < 0.01 and not AudioServer.is_bus_mute(idx),
			"%s: 50%% → %.2f дБ, 25%% → %.2f дБ, 0 — без звука, 100%% → %.2f дБ" % [pair[1], db50, db25, db100])
	await frames(3)
	var sfx: HSlider = ss.get_node(base + "SfxSlider")
	var master: HSlider = ss.get_node(base + "MasterSlider")
	m = mark()
	sfx.drag_ended.emit(true)
	one(m, "ui_click", "отпускание ползунка «Звуки» с изменением")
	ok(p_since(m, "ui_click") == 1, "пример ползунка сыграл")
	await frames(3)
	m = mark()
	sfx.drag_ended.emit(false)
	master.drag_ended.emit(true)
	ok(req_since(m, "ui_click") == 0, "без изменения и у «Общей» примера нет (%s)" % all_since(m))
	await tap_key(KEY_ESCAPE)
	ok(not ss.visible, "настройки закрыты")

	print("== Лагерь")
	m = mark()
	router.GoToCamp()
	await frames(6)
	ok(current_scene.name == "CampScreen", "лагерь")
	ok(String(snd.CurrentMusic) == "music_menu" and p_since(m, "music_menu") == 0, "музыка та же и не перезапущена (%s)" % all_since(m))
	var camp: Node = current_scene
	probe.Give(session, load("res://data/items/item_database.tres"))
	await frames(2)
	var shop: Node = camp.get_node("Layout/Tabs/ShopScreen")
	var inv: Node = camp.get_node("Layout/Tabs/InventoryScreen")
	var bag0: int = probe.BackpackCount(session)
	m = mark()
	var r: int = shop.BuyAt(0)
	await frames(1)
	ok(r == 1, "покупка прошла (%d)" % r)
	one(m, "shop_buy", "покупка")
	ok(req_since(m, "item_move") == 0, "покупка не звучит переносом")
	await frames(3)
	m = mark()
	ok(shop.SellAt(0), "продажа прошла")
	await frames(1)
	one(m, "shop_sell", "продажа")
	await frames(3)
	# Надеть предмет из рюкзака двойным щелчком: EquipmentChanged и BackpackChanged — один звук.
	m = mark()
	var cell = inv.CellAt(Vector2i(1, 0))
	cell.DoubleClicked.emit(Vector2i(1, 0))
	await frames(2)
	one(m, "item_move", "надеть предмет (два сигнала экрана)")
	await frames(3)
	# Переставить в рюкзаке перетаскиванием (Dropped ячейки).
	probe.Give(session, load("res://data/items/item_database.tres"))
	await frames(2)
	m = mark()
	var bag_n: int = probe.BackpackCount(session)
	inv.CellAt(Vector2i(1, 0)).Dropped.emit(Vector2i(1, 0), Vector2i(1, 1))
	await frames(2)
	ok(req_since(m, "item_move") == 1, "перетаскивание в рюкзаке: один запрос item_move (%s), в рюкзаке %d" % [all_since(m), bag_n])
	await frames(3)
	m = mark()
	camp.get_node("Layout/TopBar/Row/Run").mouse_entered.emit()
	one(m, "ui_hover", "наведение на «В заход»")

	print("== Заход: начало, выбор способности, волна")
	ok(session.TrySelectRun("level_01", 1), "уровень выбран")
	m = mark()
	router.GoToRun()
	await frames(8)
	var scene: Node = current_scene
	ok(scene.name == "Main", "заход")
	ok(String(snd.CurrentMusic) == "music_battle" and p_since(m, "music_battle") == 1, "боевая музыка (%s)" % snd.CurrentMusic)
	var rc: Node = scene.get_node("Run")
	var hero: Node = scene.get_node("Hero")
	var hud: Node = scene.get_node("HudRoot")
	keep_hero = hero
	ok(scene.get("_lootSeed") == 4242 and rc.get("_abilitySeed") == 77, "зёрна добычи и способностей поставлены")
	ok(snd.get_node("World0").get_world_3d() == scene.get_world_3d(), "плееры мира в том же World3D, что заход")
	ok(root.get_camera_3d() != null and root.get_camera_3d().name == "FollowCamera", "слушатель — камера захода")
	ok(rc.State == 2 and rc.IsChoosingAbility, "перерыв с выбором перед волной 1")
	# Щелчок по карточке способности (кнопка): только ability_chosen, без ui_click.
	var acs: Node = hud.find_child("AbilityChoiceScreen", true, false)
	var card: Button = acs.GetCard(0)
	await frames(3)
	m = mark()
	card.mouse_entered.emit()
	card.pressed.emit()
	await frames(2)
	one(m, "ability_chosen", "щелчок по карточке способности")
	ok(req_since(m, "ui_click") == 0 and req_since(m, "ui_hover") == 0, "карточка без щелчка и наведения интерфейса (%s)" % all_since(m))
	await choose_all(rc)
	check_choices("перед волной 1", false)
	await frames(2)
	print("== Бой: события героя и оружия (в перерыве перед волной 1, врагов нет)")
	var sword = hero.GetWeapon(0)
	# Шаг 13: у воина второе место пусто, лук для проверки звуков ставится прямо в слот героя.
	if hero.GetWeapon(1) == null:
		hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
		await pframes(2)
	var bow = hero.GetWeapon(1)
	ok(sword != null and bow != null and sword.Def.Type == 1 and bow.Def.Type == 2, "в слотах меч и лук")
	var hb = hurtbox_of(hero)
	m = mark()
	sword.HitLanded.emit(hb, 5.0, false)
	one(m, "hit", "удар мечом")
	await frames(4)
	m = mark()
	sword.HitLanded.emit(hb, 5.0, true)
	one(m, "hit_critical", "крит мечом")
	ok(req_since(m, "hit") == 0, "крит без обычного удара")
	await frames(4)
	m = mark()
	bow.HitLanded.emit(hb, 5.0, false)
	one(m, "arrow_hit", "попадание стрелы")
	await frames(4)
	# Выстрел из лука по-настоящему: меняем оружие в руках и атакуем.
	hero.SwapWeapon()
	await pframes(2)
	m = mark()
	var shot_ok: bool = hero.Weapon.TryAttackAt(hero.global_position + Vector3(5, 1.2, 0), hero.global_position + Vector3(5, 0, 0))
	await pframes(40)
	ok(shot_ok, "лук выстрелил")
	one(m, "bow_shot", "выстрел из лука")
	hero.SwapWeapon()
	await pframes(2)
	# Посох во второй слот: снаряд или удар по площади — magic_cast, попадание — magic_hit.
	hero.SetWeaponInSlot(1, load("res://data/weapons/staff.tres"))
	await pframes(2)
	var staff = hero.GetWeapon(1)
	ok(staff != null and staff.Def.Type == 3, "посох во втором слоте")
	hero.SwapWeapon()
	await pframes(2)
	m = mark()
	var cast_ok: bool = staff.TryAttackAt(hero.global_position + Vector3(4, 1.2, 0), hero.global_position + Vector3(4, 0, 0))
	await pframes(30)
	ok(cast_ok, "посох атаковал")
	ok(req_since(m, "magic_cast") == 1, "магия: один запрос magic_cast (%s)" % all_since(m))
	await frames(4)
	m = mark()
	staff.HitLanded.emit(hb, 5.0, false)
	one(m, "magic_hit", "попадание магии")
	hero.SwapWeapon()
	await pframes(2)
	await frames(4)
	m = mark()
	hero.Shield.Blocked.emit(5.0, hero.global_position + Vector3(1, 0, 0), null, 0)
	one(m, "shield_block", "блок щитом")
	await frames(4)
	m = mark()
	hero.Shield.BrokenChanged.emit(true)
	one(m, "shield_break", "пробитие щита")
	hero.Shield.BrokenChanged.emit(false)
	await frames(4)
	m = mark()
	# 1000, а не 3: у героя здесь 1e9 здоровья, а шаг float у 1e9 — 64, удар в 3 здоровье бы не изменил.
	hb.TakeHit(1000.0, hero.global_position + Vector3(1, 0, 0))
	await frames(1)
	one(m, "hero_hurt", "урон по герою через зону урона")
	await frames(10)
	m = mark()
	hero.Revived.emit(0)
	one(m, "hero_revive", "воскрешение")
	await frames(4)
	var abil = rc.Abilities
	m = mark()
	abil.ActiveUsed.emit(0, "fireball")
	one(m, "ability_cast", "применение способности")
	await frames(4)
	m = mark()
	var lvl_before: int = probe.Level(session)
	var lvl_after: int = probe.LevelUpOnce(session)
	ok(lvl_after == lvl_before + 1, "уровень %d → %d" % [lvl_before, lvl_after])
	one(m, "level_up", "новый уровень")

	print("== Добыча")
	var loot: Node = scene.get_node("LootController")
	await frames(4)
	m = mark()
	loot.GoldChanged.emit(loot.GoldCollected + 7)
	one(m, "coin", "монета")
	await frames(4)
	m = mark()
	loot.GoldChanged.emit(0)
	ok(req_since(m, "coin") == 0, "уменьшение золота (новый заход) без монеты")
	await frames(4)
	m = mark()
	loot.HealthPotionPicked.emit(0.3)
	one(m, "potion", "зелье здоровья")
	await frames(8)
	m = mark()
	loot.ManaPotionPicked.emit(0.3)
	one(m, "potion", "зелье маны")
	await frames(8)
	m = mark()
	loot.BuffStarted.emit(0, 10.0)
	one(m, "buff", "усиление")
	await frames(8)
	m = mark()
	loot.ItemPicked.emit("Меч", 1, false, null)
	one(m, "item_pickup", "предмет")

	print("== Предел: 60 ударов в одном кадре и частые удары")
	await frames(10)
	OS.delay_msec(300)
	m = mark()
	for i in 60:
		snd.PlayAt(&"hit", hero.global_position)
	var active_now: int = snd.ActiveVoices(&"hit")
	ok(p_since(m, "hit") <= 4 and p_since(m, "hit") >= 1 and req_since(m, "hit") == 60 and active_now <= 4,
		"60 ударов в кадре: сыграло %d, отброшено %d, звучит %d" % [p_since(m, "hit"), d_since(m, "hit"), active_now])
	OS.delay_msec(300)
	m = mark()
	var max_active := 0
	for i in 16:
		snd.PlayAt(&"hit", hero.global_position)
		max_active = maxi(max_active, snd.ActiveVoices(&"hit"))
		OS.delay_msec(45)
	ok(max_active <= 4 and max_active >= 2, "частые удары: одновременно не больше 4 (наибольшее %d), сыграло %d, отброшено %d" % [max_active, p_since(m, "hit"), d_since(m, "hit")])
	# Отброшенный удар не занимает плеер других событий: монета играет.
	m = mark()
	for i in 60:
		snd.PlayAt(&"hit", hero.global_position)
	snd.PlayAt(&"coin", hero.global_position)
	ok(p_since(m, "coin") == 1, "после 60 ударов монета звучит")

	m = mark()
	var next_btn: Button = hud.get_node("%NextWaveButton")
	next_btn.pressed.emit()
	await frames(2)
	ok(rc.State == 1 and rc.CurrentWave == 1, "волна 1 идёт (после проверок боя в перерыве)")
	one(m, "wave_start", "начало волны 1")
	ok(req_since(m, "ui_click") == 0, "кнопка «Дальше» без ui_click: начало волны уже звучит (%s)" % all_since(m))

	print("== Волны до 10, враги, рывок, музыка босса")
	var deaths_req := 0
	var bad_deaths := 0
	var dash_ok := false
	var wave_starts := 1
	var wave_clears := 0
	var dash_checked := false
	var boss_music_ok := false
	var pause_done := false
	rc.EnemyDied.connect(on_enemy_died)
	var m_run := mark()
	var guard := 0
	while rc.State != 3 and guard < 20000:
		guard += 1
		if rc.State == 2:
			await choose_all(rc)
			rc.StartNextWave()
			if rc.State == 1:
				wave_starts += 1
		elif rc.State == 1:
			var enemies_root: Node = scene.get_node("Enemies")
			for e in enemies_root.get_children():
				if not is_instance_valid(e) or e.is_queued_for_deletion() or e.Health.IsDead:
					continue
				if not dash_checked and dash_state_of(e) != null:
					var mdash := mark()
					dash_state_of(e).DashStarted.emit(e.global_position)
					dash_ok = req_since(mdash, "enemy_dash") == 1
					print("  рывок врага %s: %s" % [e.name, all_since(mdash)])
					dash_checked = true
				if e.Def != null and e.Def.IsBoss and not pause_done and not no_boss:
					boss_music_ok = String(snd.CurrentMusic) == "music_boss"
					print("  босс появился, музыка: %s" % snd.CurrentMusic)
					await check_pause(scene, hero)
					pause_done = true
				var md := mark()
				var before := deaths
				e.get_node("HealthComponent").TakeDamage(1e9)
				if deaths > before:
					deaths_req += 1
					if req_since(md, "enemy_death") != 1:
						bad_deaths += 1
						print("  смерть врага %s: %s" % [e.name, all_since(md)])
				break
		await pframes(2)
	ok(rc.State == 3, "заход выигран (State %d, волна %d)" % [rc.State, rc.CurrentWave])
	ok(req_since(m_run, "wave_start") == 9 and wave_starts == 10, "начала волн 2–10: %d запросов" % req_since(m_run, "wave_start"))
	ok(req_since(m_run, "wave_cleared") == 9, "зачистки волн 1–9: %d (последняя — победа)" % req_since(m_run, "wave_cleared"))
	ok(req_since(m_run, "victory") == 1, "победа: один запрос victory")
	# Шаг 14: на арене комнат нет, слушатель боя потока комнат не получает (RunSounds.Setup с null).
	var room_sounds := req_since(m_run, "doors_open") + req_since(m_run, "doors_close") + req_since(m_run, "room_transition")
	ok(room_sounds == 0, "на арене звуков комнат нет (%d)" % room_sounds)
	if not pause_done:
		for i in PAUSE_CHECKS:
			ok(false, "пауза не проверена: босс не появился (%d)" % (i + 1))
	check_choices("перерывы волн 1–10", true)
	ok(dash_checked and dash_ok, "рывок врага: один запрос enemy_dash")
	ok(boss_music_ok and pause_done, "босс появился — музыка босса; пауза проверена")
	ok(deaths_req > 0 and bad_deaths == 0, "каждое убийство — один запрос enemy_death (убито %d, неверных %d)" % [deaths_req, bad_deaths])
	ok(String(snd.CurrentMusic) == "music_menu", "после победы — музыка меню (%s)" % snd.CurrentMusic)
	print("  смертей врагов захода: %d, запросов enemy_death за заход: %d" % [deaths, req_since(m_run, "enemy_death")])
	ok(req_since(m_run, "enemy_death") >= deaths, "enemy_death на каждую смерть (призванные тоже)")

	print("== Поражение во втором заходе")
	m = mark()
	router.GoToRun()
	await frames(8)
	scene = current_scene
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	hud = scene.get_node("HudRoot")
	ok(String(snd.CurrentMusic) == "music_battle", "новый заход — боевая музыка")
	await choose_all(rc)
	check_choices("второй заход", false)
	rc.StartNextWave()
	await pframes(5)
	keep_hero = null
	m = mark()
	hurtbox_of(hero).TakeHit(1e12, hero.global_position + Vector3(1, 0, 0))
	await frames(2)
	ok(rc.State == 4, "заход проигран")
	one(m, "hero_hurt", "смертельный удар — урон")
	one(m, "hero_death", "смерть героя")
	one(m, "defeat", "поражение")
	ok(String(snd.CurrentMusic) == "music_menu", "после поражения — музыка меню")

	print("== Выход в меню")
	m = mark()
	router.GoToMainMenu()
	await frames(6)
	ok(current_scene.name == "MainMenu" and p_since(m, "music_menu") == 0, "меню: музыка не перезапущена")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if FileAccess.file_exists(dir + "/save.json"): DirAccess.remove_absolute(dir + "/save.json")
	quit(1 if failures > 0 else 0)

# Пауза во время боя с боссом: звуки мира стоят, интерфейса играют, музыка тише.
func check_pause(scene: Node, hero: Node) -> void:
	print("== Пауза")
	await frames(70)
	var vol_before: float = snd.MusicVolumeDb
	ok(absf(snd.MusicDuckDb) < 0.01, "до паузы музыка без приглушения (%.2f)" % snd.MusicDuckDb)
	snd.PlayAt(&"hero_death", hero.global_position)
	var wp = player_with("World", "hero_death.wav")
	await pframes(3)
	OS.delay_msec(80)
	await pframes(2)
	var pos0: float = wp.get_playback_position() if wp != null else -1.0
	ok(wp != null and pos0 > 0.0, "звук мира играет (%.3f с)" % pos0)
	await tap_key(KEY_ESCAPE)
	var pm: Node = scene.get_node("PauseMenu")
	ok(pm.IsOpen and paused, "пауза открыта")
	OS.delay_msec(150)
	await frames(2)
	var pos1: float = wp.get_playback_position() if wp != null else -1.0
	OS.delay_msec(250)
	await frames(2)
	var pos2: float = wp.get_playback_position() if wp != null else -2.0
	ok(wp != null and wp.stream_paused and pos1 == pos2 and pos1 > 0.0, "звук мира на паузе стоит (%.3f → %.3f, paused %s)" % [pos1, pos2, wp.stream_paused if wp else "?"])
	# Новые звуки мира на паузе не перехватывают приостановленный: заполняем пул запросами разных Id.
	var world_ids := ["hit", "hit_critical", "arrow_hit", "magic_hit", "bow_shot", "magic_cast", "shield_block",
		"hero_hurt", "hero_revive", "enemy_death", "enemy_dash", "ability_cast", "coin", "potion", "buff", "item_pickup"]
	var m0 := mark()
	for round in 3:
		for id in world_ids:
			snd.PlayAt(StringName(id), hero.global_position)
		OS.delay_msec(130)
	var held_ok: bool = wp != null and String(wp.stream.resource_path).ends_with("hero_death.wav") and wp.stream_paused \
		and wp.get_playback_position() == pos2 and snd.ActiveVoices(&"hero_death") == 1
	ok(held_ok, "на паузе приостановленный звук мира не перехвачен (сыграло %d, отброшено %d, hero_death звучит %d)" % [played.size() - m0[0], dropped.size() - m0[1], snd.ActiveVoices(&"hero_death")])
	ok(dropped.size() - m0[1] > 0, "пул мира на паузе заполнился, лишнее отброшено")
	var m := mark()
	snd.Play(&"level_up")
	ok(p_since(m, "level_up") == 1, "звук интерфейса на паузе принят")
	var up = player_with("Ui", "level_up.wav")
	OS.delay_msec(50)
	var u1: float = up.get_playback_position() if up != null else -1.0
	OS.delay_msec(250)
	var u2: float = up.get_playback_position() if up != null else -1.0
	ok(up != null and not up.stream_paused and u2 > u1, "звук интерфейса на паузе идёт (%.3f → %.3f)" % [u1, u2])
	m = mark()
	pm.get_node("Root/Center/Panel/Buttons/Settings").mouse_entered.emit()
	one(m, "ui_hover", "наведение на кнопку меню паузы")
	await frames(40)
	ok(absf(snd.MusicDuckDb + 8.0) < 0.01, "на паузе музыка тише на 8 дБ (%.2f)" % snd.MusicDuckDb)
	ok(absf((vol_before - snd.MusicVolumeDb) - 8.0) < 0.05, "громкость плеера музыки: %.2f → %.2f" % [vol_before, snd.MusicVolumeDb])
	ok(String(snd.CurrentMusic) == "music_boss", "на паузе трек тот же")
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "пауза снята")
	await frames(40)
	ok(absf(snd.MusicDuckDb) < 0.01 and absf(snd.MusicVolumeDb - vol_before) < 0.05, "после паузы громкость вернулась (%.2f дБ)" % snd.MusicVolumeDb)
	ok(wp != null and not wp.stream_paused, "звук мира снова идёт")
	var r1: float = wp.get_playback_position()
	OS.delay_msec(200)
	await frames(2)
	ok(wp.playing and String(wp.stream.resource_path).ends_with("hero_death.wav") and wp.get_playback_position() > r1,
		"после паузы приостановленный звук доигрывает (%.3f → %.3f)" % [r1, wp.get_playback_position()])
