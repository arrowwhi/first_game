extends SceneTree
# Проверка паузы шага 12 на главной сцене захода.
# Режим camp: заход «из лагеря» (Session.TrySelectRun): Esc на обоих выборах применяемой (перед волнами 1 и 4),
# стоп врагов, снарядов, призыва, замедления, горящей земли, неуязвимости после лечения, маны,
# таймеров способностей и усилений; волна 10 с боссом и призывом (полоска босса под меню паузы); пауза не открывается
# на панели исхода; «В лагерь» из паузы переносит добычу и сохраняет; «В главное меню» с подтверждением;
# после ухода пауза снята.
# Режим direct: прямой запуск main.tscn — в паузе нет «В лагерь».
# Проба: app/probes/SettingsProbe.cs. Папка файлов — CHECKS_TMP (или второй аргумент), снимки — только в окне.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s pause.gd -- <camp|direct> [<папка>] [window]
var checks := 0
var failures := 0
var mode := "camp"
var window := false
var shots := ""
var keep_hero = null

# Зерна захода из лагеря. Main._lootSeed и RunController._abilitySeed — экспортируемые поля; node_added приходит
# раньше _Ready, поэтому зерно попадает в настройку добычи и выбора. С ними первая карточка выбора — огненный шар,
# а усиление выпадает за волны 1–9: число проверок от случая не зависит.
const LOOT_SEED := 11
const ABILITY_SEED := 1
var mains_added := 0
var loot_seeded := 0
var ability_seeded := 0

func seed_main(n: Node) -> void:
	if n.name == "Main":
		mains_added += 1
	if n.name == "Main" and "_lootSeed" in n:
		n.set("_lootSeed", LOOT_SEED)
		loot_seeded += 1
	elif n.name == "Run" and "_abilitySeed" in n:
		n.set("_abilitySeed", ABILITY_SEED)
		ability_seeded += 1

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

func tap_shift_tab() -> void:
	var e := InputEventKey.new()
	e.physical_keycode = KEY_TAB
	e.keycode = KEY_TAB
	e.shift_pressed = true
	e.pressed = true
	Input.parse_input_event(e)
	await frames(2)
	var r := e.duplicate()
	r.pressed = false
	Input.parse_input_event(r)
	await frames(2)

func tab_stays_inside(box: Control, n: int) -> int:
	var seen := {}
	for i in n:
		await tap_key(KEY_TAB)
		var f = root.gui_get_focus_owner()
		if f == null or not box.is_ancestor_of(f): return -1
		seen[f] = true
	for i in n:
		await tap_shift_tab()
		var f = root.gui_get_focus_owner()
		if f == null or not box.is_ancestor_of(f): return -1
		seen[f] = true
	return seen.size()

func tap_action(action: String) -> void:
	var e := InputEventAction.new()
	e.action = action
	e.pressed = true
	Input.parse_input_event(e)
	await frames(2)
	var r := InputEventAction.new()
	r.action = action
	r.pressed = false
	Input.parse_input_event(r)
	await frames(2)

func shot(name: String) -> void:
	if not window: return
	await RenderingServer.frame_post_draw
	DirAccess.make_dir_recursive_absolute(shots)
	root.get_texture().get_image().save_png(shots + "/" + name + ".png")
	print("  снимок ", name)

func pick_choice(r) -> String:
	for a in r.CurrentChoice:
		if a.Id == "fireball": return a.Id
	for a in r.CurrentChoice:
		if a.Id != "extra_life": return a.Id
	return r.CurrentChoice[0].Id

func choose_preferring(rc, ids: Array) -> String:
	# Выбор применяемой: первая из ids, что предложена; иначе обычный pick_choice.
	var taken := ""
	while rc.IsChoosingAbility:
		var id := ""
		if rc.ChoiceKind == 1:
			for want in ids:
				for a in rc.CurrentChoice:
					if a.Id == want and id == "": id = a.Id
		if id == "": id = pick_choice(rc)
		if rc.ChoiceKind == 1 and taken == "": taken = id
		rc.ChooseAbility(id)
		await frames(1)
	return taken

func slot_of(abilities, id: String) -> int:
	for i in 2:
		if abilities.GetSlotDef(i) != null and abilities.GetSlotDef(i).Id == id: return i
	return -1

func slow_of(enemy: Node):
	for n in enemy.find_children("*", "Node", true, false):
		var s = n.get_script()
		if s != null and String(s.resource_path).ends_with("SlowStatus.cs") and not n.is_queued_for_deletion():
			return n
	return null

func area_strikes(scene: Node) -> Array:
	var r := []
	for n in scene.get_node("Projectiles").get_children():
		var s = n.get_script()
		if s != null and String(s.resource_path).ends_with("AreaStrike.cs") and not n.is_queued_for_deletion():
			r.append(n)
	return r

# Esc на экране выбора: пауза открывается, «Продолжить» и Esc, Esc возвращают фокус на ту же карточку.
func esc_on_choice(rc, pm, choice: Control, label: String) -> void:
	ok(rc.IsChoosingAbility and rc.ChoiceKind == 1 and choice.is_visible_in_tree(), "%s: идёт выбор применяемой" % label)
	var focus_before = root.gui_get_focus_owner()
	ok(focus_before != null and choice.is_ancestor_of(focus_before), "%s: фокус на карточке выбора" % label)
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and paused and choice.is_visible_in_tree() and rc.IsChoosingAbility, "%s: Esc открыл паузу, выбор под ней на месте" % label)
	ok(root.gui_get_focus_owner() == pm.get_node("Root/Center/Panel/Buttons/Resume"), "%s: фокус на «Продолжить»" % label)
	await tap_action("ui_accept")
	ok(not pm.IsOpen and not paused and rc.IsChoosingAbility and root.gui_get_focus_owner() == focus_before,
		"%s: Enter на «Продолжить» закрыл паузу, фокус на той же карточке" % label)
	await tap_key(KEY_ESCAPE)
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused and root.gui_get_focus_owner() == focus_before, "%s: Esc, Esc — пауза открылась и закрылась, фокус вернулся" % label)

func finish_choices(rc) -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(pick_choice(rc))
		await frames(1)

func enemies_of(scene: Node) -> Array:
	var r := []
	for e in scene.get_node("Enemies").get_children():
		if e.has_method("TakeHit") or e.get("Health") != null:
			if not e.IsDead: r.append(e)
	return r

func projectiles_of(scene: Node) -> Array:
	var r := []
	for n in scene.find_children("*", "Node3D", true, false):
		var s = n.get_script()
		if s != null and String(s.resource_path).contains("rojectile") and n.is_inside_tree():
			r.append(n)
	return r

func positions(list: Array) -> Array:
	var r := []
	for n in list: r.append(n.global_position)
	return r

func same_positions(a: Array, b: Array) -> bool:
	if a.size() != b.size(): return false
	for i in a.size():
		if a[i].distance_to(b[i]) > 0.0001: return false
	return true

func gather_pickups(scene: Node, hero: Node3D) -> void:
	for p in scene.get_node("Pickups").get_children():
		p.global_position = hero.global_position

func save_gold(path: String) -> int:
	if not FileAccess.file_exists(path): return -1
	var data = JSON.parse_string(FileAccess.get_file_as_string(path))
	if data is Dictionary:
		for k in data.keys():
			if String(k).to_lower() == "gold": return int(data[k])
	return -2

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() > 0: mode = args[0]
	window = args.has("window")
	var dir: String = args[1] if args.size() > 1 and args[1] != "window" else checks_tmp("pause_" + mode)
	shots = checks_tmp("pause_" + mode).path_join("shots")
	DirAccess.make_dir_recursive_absolute(dir)
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	root.size = Vector2i(1152, 648)
	var probe: Node = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(probe)
	probe.SetPath(dir + "/settings.cfg")
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	if mode == "direct":
		await direct_mode(dir)
	else:
		ok(session.TrySelectRun("level_01", 1), "уровень выбран, как из лагеря")
		node_added.connect(seed_main)
		router.GoToRun()
		await frames(6)
		node_added.disconnect(seed_main)
		ok(mains_added == 1 and loot_seeded == 1 and ability_seeded == 1,
			"зёрна захода поставлены: сцен %d, добыча %d, способности %d" % [mains_added, loot_seeded, ability_seeded])
		await camp_mode(dir, session, router)
	ok(not FileAccess.file_exists(dir + "/settings.cfg"), "файл настроек не создан")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	probe.queue_free()
	quit(1 if failures > 0 else 0)

func direct_mode(dir: String) -> void:
	print("== Прямой запуск main.tscn")
	change_scene_to_file("res://app/main.tscn")
	await frames(6)
	var scene := current_scene
	var pm: Node = scene.get_node("PauseMenu")
	await weapon_abilities_on_pause(scene, scene.get_node("Run"), scene.get_node("Hero"), pm)
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and paused, "Esc открывает паузу")
	ok(not pm.IsCampAvailable, "«В лагерь» в паузе нет")
	for b in ["Resume", "Settings", "Controls", "MainMenu"]:
		ok(pm.get_node("Root/Center/Panel/Buttons/" + b).visible, "кнопка %s видна" % b)
	pm.get_node("Root/Center/Panel/Buttons/Controls").pressed.emit()
	await frames(2)
	var hint: Control = pm.get_node("ControlsHint")
	ok(hint.visible and hint.KeyTextOf("move_up") == "W" and hint.KeyTextOf("pause") == "Escape" and hint.KeyTextOf("attack") == "ЛКМ",
		"подсказка из паузы: %s %s %s" % [hint.KeyTextOf("move_up"), hint.KeyTextOf("pause"), hint.KeyTextOf("attack")])
	await tap_key(KEY_ESCAPE)
	ok(not hint.visible and pm.IsOpen and paused, "Esc закрывает подсказку, пауза остаётся")
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(2)
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and not pm.get_node("SettingsScreen").visible, "настройки открылись и закрылись без изменений")
	pm.get_node("Root/Center/Panel/Buttons/MainMenu").pressed.emit()
	await frames(2)
	ok(pm.IsConfirmVisible and pm.get_node("Root/Confirm/Panel/Box/Question").text.contains("прерван"), "вопрос для прямого запуска")
	pm.get_node("Root/Confirm/Panel/Box/Buttons/Confirm").pressed.emit()
	await frames(6)
	ok(current_scene.name == "MainMenu" and not paused, "в главном меню, пауза снята")
	ok(not FileAccess.file_exists(dir + "/save.json"), "прямой запуск на диск не пишет")

func camp_mode(dir: String, session: Node, router: Node) -> void:
	var scene := current_scene
	var rc: Node = scene.get_node("Run")
	var spawner: Node = rc.get_node("WaveSpawner")
	var hero: Node3D = scene.get_node("Hero")
	var hud: CanvasLayer = scene.get_node("HudRoot")
	var pm: CanvasLayer = scene.get_node("PauseMenu")
	var loot: Node = scene.get_node("LootController")
	var abilities = rc.Abilities
	var choice: Control = hud.get_node("%AbilityChoiceScreen")
	var bar: Control = hud.get_node("%BossHealthBar")
	hero.set("_aimDeadZone", 100000)
	keep_hero = hero
	hero.Health.SetMaxHealth(1e9)
	hero.Health.Restore()
	ok(scene.name == "Main" and pm.IsCampAvailable and not pm.IsOpen, "заход из лагеря: «В лагерь» в паузе есть")
	ok(pm.process_mode == Node.PROCESS_MODE_ALWAYS and pm.layer > hud.layer, "меню паузы: Always, слой %d над HUD %d" % [pm.layer, hud.layer])

	print("== Esc на выборе способности")
	await esc_on_choice(rc, pm, choice, "выбор перед волной 1")
	print("== Tab в паузе поверх карточек выбора")
	var card_focus = root.gui_get_focus_owner()
	await tap_key(KEY_ESCAPE)
	var n_menu: int = await tab_stays_inside(pm.get_node("Root"), 12)
	ok(n_menu >= 4, "Tab и Shift+Tab в меню паузы не уходят на карточки (кнопок %d)" % n_menu)
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(2)
	var pset: Control = pm.get_node("SettingsScreen")
	ok(pset.visible and not pm.get_node("Root/Center/Panel").visible, "настройки из паузы, панель паузы скрыта")
	var n_set: int = await tab_stays_inside(pset, 40)
	ok(n_set > 10, "Tab и Shift+Tab по 40 раз не уходят с настроек (элементов %d)" % n_set)
	await shot("pause_settings_tab")
	await tap_key(KEY_ESCAPE)
	ok(not pset.visible and pm.IsOpen and root.gui_get_focus_owner() == pm.get_node("Root/Center/Panel/Buttons/Settings"), "Esc закрыл настройки, фокус на «Настройки»")
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused and root.gui_get_focus_owner() == card_focus, "Esc закрыл паузу, фокус снова на карточке")
	var focus_before = root.gui_get_focus_owner()
	var slot_before = abilities.GetSlotDef(0)
	await tap_action("ui_accept")
	await frames(2)
	ok(slot_before == null and abilities.GetSlotDef(0) != null, "Enter на карточке выбрал способность: %s" % (abilities.GetSlotDef(0).Id if abilities.GetSlotDef(0) else "нет"))
	await finish_choices(rc)
	await frames(2)

	print("== Волна 1: маркеры появления на паузе")
	rc.StartNextWave()
	await pframes(2)
	var pending_before: int = spawner.PendingCount
	ok(rc.State == 1 and pending_before > 0, "волна 1 началась, ждут маркеры: %d" % pending_before)
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and paused, "пауза в волне")
	var pending_paused: int = spawner.PendingCount
	var enemies_paused := enemies_of(scene).size()
	await frames(240)
	ok(spawner.PendingCount == pending_paused and enemies_of(scene).size() == enemies_paused, "240 кадров паузы: маркеров %d, врагов %d — без изменений" % [spawner.PendingCount, enemies_of(scene).size()])
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "пауза снята")
	var appeared := false
	for i in 600:
		if enemies_of(scene).size() >= 4:
			appeared = true
			break
		await physics_frame
	ok(appeared, "после паузы враги появились: %d" % enemies_of(scene).size())
	await pframes(60)

	print("== Враги, снаряд, перезарядка на паузе")
	var fire_slot := -1
	for i in 2:
		if abilities.GetSlotDef(i) != null and abilities.GetSlotDef(i).Id == "fireball": fire_slot = i
	ok(fire_slot >= 0, "огненный шар в слоте (зерно выбора %d)" % ABILITY_SEED)
	if fire_slot >= 0:
		ok(abilities.TryUseSlot(fire_slot), "огненный шар выпущен")
	await pframes(3)
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen, "пауза открыта")
	# Списки собираются уже на паузе: за кадры нажатия шар может взорваться, а враг погибнуть.
	var en := enemies_of(scene)
	var pr := projectiles_of(scene)
	var pos_e := positions(en)
	var pos_p := positions(pr)
	var pos_h := hero.global_position
	var cd: float = abilities.GetCooldownLeft(fire_slot) if fire_slot >= 0 else 0.0
	var mana: float = hero.Mana.Current
	var phys0 := Engine.get_physics_frames()
	await frames(180)
	ok(Engine.get_physics_frames() - phys0 >= 170, "кадры физики идут (%d), а мир стоит:" % (Engine.get_physics_frames() - phys0))
	ok(en.size() > 0 and same_positions(pos_e, positions(en)), "  враги стоят: %d" % en.size())
	ok(same_positions(pos_p, positions(pr)), "  снаряды стоят: %d" % pr.size())
	ok(pos_h.distance_to(hero.global_position) < 0.0001, "  герой стоит")
	if fire_slot >= 0:
		ok(cd > 0.0 and is_equal_approx(cd, abilities.GetCooldownLeft(fire_slot)), "  перезарядка стоит: %.3f" % cd)
	else:
		print("  ПРОПУСК: огненного шара в выборе не было, перезарядка не проверена")
	ok(is_equal_approx(mana, hero.Mana.Current), "  мана не восстанавливается: %.2f" % mana)
	await shot("pause_wave1")
	# Атака на паузе: щелчок попадает в меню, герой не бьёт.
	await tap_key(KEY_Q)
	ok(fire_slot < 0 or is_equal_approx(cd, abilities.GetCooldownLeft(fire_slot)), "  Q на паузе способность не применяет")
	await tap_key(KEY_ESCAPE)
	await pframes(30)
	ok(not same_positions(pos_e, positions(en)), "после паузы враги двигаются")
	if fire_slot >= 0:
		ok(abilities.GetCooldownLeft(fire_slot) < cd, "перезарядка идёт: %.3f" % abilities.GetCooldownLeft(fire_slot))

	print("== Волны 1–9 (бот), усиление на паузе")
	var buff_checked := false
	var gold_a := 0
	var wave := 1
	while wave < 10:
		var guard := 0
		while rc.State == 1 and guard < 60 * 90:
			for e in enemies_of(scene):
				e.Health.TakeDamage(1000000.0)
			gather_pickups(scene, hero)
			if not buff_checked:
				for k in [1, 2]:
					if loot.BuffTimeLeft(k) > 1.0 and not buff_checked:
						buff_checked = true
						await tap_key(KEY_ESCAPE)
						var left: float = loot.BuffTimeLeft(k)
						await frames(120)
						ok(pm.IsOpen and is_equal_approx(left, loot.BuffTimeLeft(k)), "усиление %d на паузе стоит: %.3f" % [k, left])
						await tap_key(KEY_ESCAPE)
						await pframes(30)
						ok(loot.BuffTimeLeft(k) < left, "после паузы усиление убывает: %.3f" % loot.BuffTimeLeft(k))
			await physics_frame
			guard += 1
		ok(rc.State == 2, "волна %d пройдена" % wave)
		await pframes(10)
		gather_pickups(scene, hero)
		await pframes(5)
		if wave == 3:
			print("== Второй выбор применяемой перед волной 4")
			ok(rc.IsChoosingAbility and rc.ChoiceKind == 1, "после волны 3 первым идёт выбор применяемой")
			if rc.IsChoosingAbility and rc.ChoiceKind == 1:
				await esc_on_choice(rc, pm, choice, "выбор перед волной 4")
				var e_before = abilities.GetSlotDef(1)
				await tap_action("ui_accept")
				await frames(2)
				ok(e_before == null and abilities.GetSlotDef(1) != null, "Enter на карточке выбрал вторую способность: %s" % (abilities.GetSlotDef(1).Id if abilities.GetSlotDef(1) else "нет"))
		await finish_choices(rc)
		rc.StartNextWave()
		wave += 1
		await pframes(1)
	ok(buff_checked, "усиление выпало за волны 1–9 и проверено на паузе (зерно добычи %d)" % LOOT_SEED)

	print("== Волна 10: босс и призыв на паузе")
	var boss = null
	for i in 60 * 15:
		for e in enemies_of(scene):
			if e.Def.IsBoss: boss = e
		if boss != null: break
		for e in enemies_of(scene):
			if not e.Def.IsBoss: e.Health.TakeDamage(1000000.0)
		await physics_frame
	ok(boss != null, "босс появился")
	await pframes(2)
	var summon_state = boss.StateMachine.get_node("Summon")
	var waited := 0
	while spawner.PendingSummons == 0 and waited < 60 * 60:
		for e in enemies_of(scene):
			if not e.Def.IsBoss and not spawner.IsSummoned(e): e.Health.TakeDamage(1000000.0)
		await physics_frame
		waited += 1
	ok(spawner.PendingSummons > 0, "призыв начался: ждут %d призванных (просьб %d)" % [spawner.PendingSummons, summon_state.SummonsRequested])
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and paused, "пауза во время призыва")
	var ps: int = spawner.PendingSummons
	var alive_n := enemies_of(scene).size()
	var boss_pos: Vector3 = boss.global_position
	var markers := 0
	for m in spawner.get_children():
		if String(m.name).begins_with("SpawnMarker"): markers += 1
	ok(bar.visible, "полоска босса видна под паузой")
	var dim: ColorRect = pm.get_node("Root/Dim")
	ok(dim.get_global_rect().encloses(bar.get_global_rect()) and pm.layer > hud.layer, "затемнение паузы перекрывает полоску босса")
	await shot("pause_boss")
	await frames(300)
	var markers2 := 0
	for m in spawner.get_children():
		if String(m.name).begins_with("SpawnMarker"): markers2 += 1
	ok(spawner.PendingSummons == ps and enemies_of(scene).size() == alive_n and markers2 == markers,
		"300 кадров паузы: призванных ждёт %d, живых %d, маркеров %d — без изменений" % [ps, alive_n, markers])
	ok(boss.global_position.distance_to(boss_pos) < 0.0001, "босс стоит")
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused and bar.visible, "пауза снята, полоска босса на месте")
	var summoned_ok := false
	for i in 600:
		if spawner.PendingSummons < ps:
			summoned_ok = true
			break
		await physics_frame
	ok(summoned_ok, "после паузы призыв продолжился: ждут %d" % spawner.PendingSummons)
	# Добиваем всех.
	var guard2 := 0
	while rc.State == 1 and guard2 < 60 * 60:
		for e in enemies_of(scene):
			e.Health.TakeDamage(1000000.0)
		await physics_frame
		guard2 += 1
	ok(rc.State == 3, "победа")
	await frames(5)
	gold_a = loot.GoldCollected
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "на панели победы Esc паузу не открывает")
	ok(not pm.Open(), "Open() на панели исхода отказывает")

	print("== «В лагерь» из паузы")
	router.GoToRun()
	await frames(6)
	scene = current_scene
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	pm = scene.get_node("PauseMenu")
	loot = scene.get_node("LootController")
	keep_hero = hero
	hero.set("_aimDeadZone", 100000)
	ok(not paused and pm.IsCampAvailable, "новый заход, без паузы")
	await abilities_on_pause(scene, rc, hero, pm)
	var g := 0
	while loot.RunGold == 0 and g < 60 * 90:
		for e in enemies_of(scene):
			e.Health.TakeDamage(1000000.0)
		gather_pickups(scene, hero)
		await physics_frame
		g += 1
	var gold_b: int = loot.RunGold
	ok(gold_b > 0, "в заходе подобрано золото: %d (в прошлом заходе %d)" % [gold_b, gold_a])
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and paused, "пауза")
	pm.get_node("Root/Center/Panel/Buttons/Camp").pressed.emit()
	await frames(8)
	ok(current_scene.name == "CampScreen" and not paused, "в лагере, пауза снята")
	var file_gold := save_gold(dir + "/save.json")
	ok(file_gold == gold_a + gold_b, "лагерь сохранил добычу обоих заходов: в файле %d, ожидалось %d" % [file_gold, gold_a + gold_b])

	print("== Поражение: пауза не открывается")
	router.GoToRun()
	await frames(6)
	scene = current_scene
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	pm = scene.get_node("PauseMenu")
	keep_hero = null
	await finish_choices(rc)
	rc.StartNextWave()
	await pframes(2)
	var k := 0
	while rc.State != 4 and k < 600:
		if not hero.IsDead: hero.Health.TakeDamage(1e9)
		await physics_frame
		k += 1
	ok(rc.State == 4, "поражение")
	await frames(3)
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "на панели поражения Esc паузу не открывает")

	print("== «В главное меню» из паузы")
	router.GoToRun()
	await frames(6)
	scene = current_scene
	pm = scene.get_node("PauseMenu")
	await heal_on_pause(scene, scene.get_node("Run"), scene.get_node("Hero"), pm)
	await tap_key(KEY_ESCAPE)
	pm.get_node("Root/Center/Panel/Buttons/MainMenu").pressed.emit()
	await frames(2)
	ok(pm.IsConfirmVisible and pm.get_node("Root/Confirm/Panel/Box/Question").text.contains("лагерь"), "вопрос о выходе с подсказкой про лагерь")
	await shot("pause_confirm")
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsConfirmVisible and pm.IsOpen and paused, "Esc закрыл вопрос, пауза осталась")
	pm.get_node("Root/Center/Panel/Buttons/MainMenu").pressed.emit()
	await frames(1)
	pm.get_node("Root/Confirm/Panel/Box/Buttons/Confirm").pressed.emit()
	pm.get_node("Root/Confirm/Panel/Box/Buttons/Confirm").pressed.emit()
	await frames(6)
	ok(current_scene.name == "MainMenu" and not paused, "в главном меню, пауза снята")
	ok(root.get_node("SceneRouter").ChangeCount >= 6, "переходов: %d" % root.get_node("SceneRouter").ChangeCount)

# Огненный шар с «Горящей землёй» и ледяная волна: замедление, удары горящей земли, перезарядка, мана на паузе.
func abilities_on_pause(scene: Node, rc, hero, pm) -> void:
	print("== Замедление, горящая земля, перезарядка и мана на паузе")
	var ab = rc.Abilities
	var first := await choose_preferring(rc, ["fireball", "ice_wave"])
	for id in ["fireball", "ice_wave"]:
		# Одна проверка при любом выборе: число проверок не зависит от того, что предложил экран выбора.
		ok(slot_of(ab, id) >= 0 or ab.Take(id), "%s в слоте (выбрана или взята)" % id)
	ok(ab.Take("fireball_burning_ground"), "взято усиление «Горящая земля» (в выборе было %s)" % first)
	var fs := slot_of(ab, "fireball")
	var isl := slot_of(ab, "ice_wave")
	rc.StartNextWave()
	var n := 0
	while enemies_of(scene).size() < 2 and n < 600:
		await physics_frame
		n += 1
	var en := enemies_of(scene)
	ok(en.size() >= 2, "враги появились: %d" % en.size())
	if en.size() < 2: return
	for e in en:
		e.Health.SetMaxHealth(1e6)
		e.Health.Restore()
	var a: Node3D = en[0]
	var b: Node3D = en[1]
	var mana_max: float = hero.Mana.Max
	ok(ab.TryUseSlot(fs), "огненный шар выпущен")
	var burning := []
	n = 0
	while burning.is_empty() and n < 180:
		await physics_frame
		n += 1
		for st in area_strikes(scene):
			if st.Delay > 0.0 and not st.HasStruck: burning.append(st)
	ok(burning.size() == 3, "шар взорвался, горящая земля: %d удара с задержками" % burning.size())
	if burning.is_empty(): return
	var spot: Vector3 = burning[0].global_position
	ok(ab.TryUseSlot(isl), "ледяная волна выпущена")
	# Удар волны — с задержкой 0: ставим врага A в его центр, пока он не сработал.
	for st in area_strikes(scene):
		if st.Delay == 0.0 and not st.HasStruck and not burning.has(st):
			a.global_position = Vector3(st.global_position.x, a.global_position.y, st.global_position.z)
	b.global_position = Vector3(spot.x, b.global_position.y, spot.z)
	var slow = null
	n = 0
	while slow == null and n < 20:
		await physics_frame
		n += 1
		slow = slow_of(a)
		b.global_position = Vector3(spot.x, b.global_position.y, spot.z)
	ok(slow != null, "на враге висит замедление: %.3f с" % (slow.TimeLeft if slow else -1.0))
	await tap_key(KEY_ESCAPE)
	ok(pm.IsOpen and paused, "пауза")
	var slow_left: float = slow.TimeLeft if slow else 0.0
	var struck := []
	var fills := []
	for st in burning:
		struck.append(st.HasStruck)
		fills.append(st.get_node("WarningFill").scale)
	var b_hp: float = b.Health.Current
	var cd_f: float = ab.GetCooldownLeft(fs)
	var cd_i: float = ab.GetCooldownLeft(isl)
	var mana: float = hero.Mana.Current
	await frames(180)
	ok(slow == null or (is_instance_valid(slow) and is_equal_approx(slow_left, slow.TimeLeft)), "  замедление стоит: %.3f с" % slow_left)
	var same_strikes := true
	for i in burning.size():
		if not is_instance_valid(burning[i]) or burning[i].HasStruck != struck[i] or burning[i].get_node("WarningFill").scale != fills[i]:
			same_strikes = false
	ok(same_strikes, "  горящая земля стоит: удары живы, отсчёт задержки не идёт (сработало %d из %d)" % [struck.count(true), burning.size()])
	ok(is_equal_approx(b_hp, b.Health.Current), "  урона по тикам нет: здоровье врага %.1f" % b_hp)
	ok(cd_f > 0.0 and cd_i > 0.0 and is_equal_approx(cd_f, ab.GetCooldownLeft(fs)) and is_equal_approx(cd_i, ab.GetCooldownLeft(isl)),
		"  перезарядки стоят: %.3f и %.3f" % [cd_f, cd_i])
	ok(mana < mana_max and hero.Mana.Regen > 0.0 and is_equal_approx(mana, hero.Mana.Current), "  мана не восстанавливается: %.2f из %.0f (реген %.2f/с)" % [mana, mana_max, hero.Mana.Regen])
	await tap_key(KEY_ESCAPE)
	ok(not pm.IsOpen and not paused, "пауза снята")
	n = 0
	while n < 120:
		await physics_frame
		n += 1
		if is_instance_valid(b) and not b.IsDead:
			b.global_position = Vector3(spot.x, b.global_position.y, spot.z)
	var struck_after := 0
	for st in burning:
		if not is_instance_valid(st) or st.HasStruck: struck_after += 1
	ok(slow == null or not is_instance_valid(slow) or slow.TimeLeft < slow_left, "после паузы замедление убывает")
	ok(struck_after > struck.count(true), "после паузы горящая земля сработала: %d из %d" % [struck_after, burning.size()])
	ok(b.Health.Current < b_hp, "после паузы урон по тикам идёт: %.1f → %.1f" % [b_hp, b.Health.Current])
	ok(ab.GetCooldownLeft(fs) < cd_f and ab.GetCooldownLeft(isl) < cd_i, "после паузы перезарядки идут")
	ok(hero.Mana.Current > mana, "после паузы мана восстанавливается: %.2f" % hero.Mana.Current)

# Лечение с «Защитной вспышкой»: неуязвимость на паузе стоит.
func heal_on_pause(scene: Node, rc, hero, pm) -> void:
	print("== Неуязвимость от «Защитной вспышки» на паузе")
	var ab = rc.Abilities
	await choose_preferring(rc, ["heal"])
	ok(slot_of(ab, "heal") >= 0 or ab.Take("heal"), "лечение в слоте (выбрано или взято)")
	ok(ab.Take("heal_protective_flash"), "взято усиление «Защитная вспышка»")
	hero.Health.TakeDamage(10.0)
	await pframes(1)
	ok(ab.TryUseSlot(slot_of(ab, "heal")), "лечение применено")
	await pframes(2)
	var inv: float = hero.Health.InvulnerableTimeLeft
	ok(hero.Health.IsInvulnerable and inv > 1.0, "герой неуязвим: %.3f с" % inv)
	await tap_key(KEY_ESCAPE)
	inv = hero.Health.InvulnerableTimeLeft
	var cd: float = ab.GetCooldownLeft(slot_of(ab, "heal"))
	await frames(180)
	ok(pm.IsOpen and hero.Health.IsInvulnerable and is_equal_approx(inv, hero.Health.InvulnerableTimeLeft), "  неуязвимость на паузе стоит: %.3f с" % inv)
	ok(is_equal_approx(cd, ab.GetCooldownLeft(slot_of(ab, "heal"))), "  перезарядка лечения стоит: %.3f" % cd)
	await tap_key(KEY_ESCAPE)
	await pframes(20)
	ok(not paused and hero.Health.InvulnerableTimeLeft < inv, "после паузы неуязвимость убывает: %.3f" % hero.Health.InvulnerableTimeLeft)

func knockback_of(enemy: Node):
	for c in enemy.get_children():
		if c.name.begins_with("KnockbackStatus") and not c.is_queued_for_deletion(): return c
	return null

func pause_via_esc(pm) -> void:
	await tap_key(KEY_ESCAPE)

# Способности оружия (PR №73): отброс, пробивание и рикошет, линия цепной молнии, щит с Blocked — на паузе стоят.
func weapon_abilities_on_pause(scene: Node, rc, hero, pm) -> void:
	print("== Способности оружия на паузе")
	await finish_choices(rc)
	var ab = rc.Abilities
	for id in ["knockback", "pierce", "ricochet", "shield_thorns"]:
		ok(ab.Take(id), "взята %s" % id)
	hero.Health.SetMaxHealth(1e6)
	hero.Health.Restore()
	rc.StartNextWave()
	var n := 0
	while enemies_of(scene).size() < 2 and n < 600:
		await physics_frame
		n += 1
	var en := enemies_of(scene)
	ok(en.size() >= 2, "враги появились: %d" % en.size())
	if en.size() < 2: return
	for e in en:
		e.Health.SetMaxHealth(1e6)
		e.Health.Restore()

	# Отброс: враг в 1,5 м перед героем, удар мечом.
	var a: Node3D = en[0]
	var fwd: Vector3 = -hero.global_basis.z
	fwd.y = 0
	fwd = fwd.normalized()
	a.global_position = hero.global_position + fwd * 1.5
	hero.AimAtWorldPoint(a.global_position)
	ok(hero.TryAttack(), "удар мечом")
	var kb = null
	n = 0
	while kb == null and n < 60:
		await physics_frame
		n += 1
		kb = knockback_of(a)
	ok(kb != null, "враг отброшен: KnockbackStatus есть (кадр %d)" % n)
	if kb != null:
		await pause_via_esc(pm)
		ok(pm.IsOpen and paused, "пауза во время отброса")
		var t0: float = kb.TimeLeft
		var p0: Vector3 = a.global_position
		await pframes(40)
		ok(is_instance_valid(kb) and is_equal_approx(kb.TimeLeft, t0) and a.global_position.distance_to(p0) < 0.0001,
			"на паузе отброс стоит: осталось %.3f → %.3f с, сдвиг %.4f м" % [t0, kb.TimeLeft if is_instance_valid(kb) else -1.0, a.global_position.distance_to(p0)])
		await tap_key(KEY_ESCAPE)
		await pframes(3)
		ok(not is_instance_valid(kb) or kb.is_queued_for_deletion() or kb.TimeLeft < t0, "после паузы отброс продолжается")

	# Стрела с пробиванием и рикошетом: лук, выстрел в сторону от врагов. Шаг 13: воин начинает без лука
	# (меч и щит) — лук ставится во второй слот героя напрямую.
	await pframes(40)
	hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
	hero.SwapWeapon()
	await pframes(2)
	var shots := []
	var on_shot := func(_w, p): shots.append(p)
	hero.connect("ShotFired", on_shot)
	hero.AimAtWorldPoint(hero.global_position - fwd * 15.0)
	var fired := false
	n = 0
	while shots.is_empty() and n < 120:
		if not fired: fired = hero.TryAttack()
		await physics_frame
		n += 1
	hero.disconnect("ShotFired", on_shot)
	ok(shots.size() >= 1, "стрела выпущена")
	if shots.size() >= 1:
		var arrow = shots[0]
		await pframes(2)
		ok(arrow.PierceLeft >= 1 and arrow.RicochetLeft >= 1, "у стрелы пробивание %d и рикошет %d" % [arrow.PierceLeft, arrow.RicochetLeft])
		await pause_via_esc(pm)
		var tr0: float = arrow.Traveled
		var ap0: Vector3 = arrow.global_position
		await pframes(40)
		ok(is_instance_valid(arrow) and arrow.Traveled == tr0 and arrow.global_position.distance_to(ap0) < 0.0001,
			"на паузе стрела стоит: пролетела %.2f м" % tr0)
		await tap_key(KEY_ESCAPE)
		await pframes(3)
		ok(not is_instance_valid(arrow) or arrow.Traveled > tr0, "после паузы стрела летит")
	hero.SwapWeapon()

	# Линия цепной молнии: тает за 0,3 с; на паузе остаётся.
	var bolt: Node3D = load("res://features/abilities/magic/chain_lightning_bolt.tscn").instantiate()
	scene.get_node("Projectiles").add_child(bolt)
	bolt.Setup(hero.global_position + Vector3.UP, hero.global_position + Vector3(3, 1, 0))
	await pframes(3)
	await pause_via_esc(pm)
	await pframes(60)
	ok(is_instance_valid(bolt) and not bolt.is_queued_for_deletion(), "на паузе линия молнии не тает (1 с при сроке 0,3 с)")
	await tap_key(KEY_ESCAPE)
	await pframes(30)
	ok(not is_instance_valid(bolt), "после паузы линия молнии исчезла")

	# Щит с шипами: поднятый щит, удар спереди на паузе не приходит (враги стоят), Blocked после паузы.
	var shield = hero.Shield
	var blocked := [0]
	var on_blocked := func(_a, _b, _c, _d): blocked[0] += 1
	ok(shield.has_signal("Blocked"), "у щита есть сигнал Blocked")
	shield.connect("Blocked", on_blocked)
	await pause_via_esc(pm)
	var hits0: int = blocked[0]
	await pframes(60)
	ok(blocked[0] == hits0, "на паузе блоков нет: %d" % (blocked[0] - hits0))
	await tap_key(KEY_ESCAPE)
	shield.Raise()
	hero.get_node("HurtboxComponent").TakeHit(5.0, hero.global_position - hero.global_basis.z * 2.0)
	await pframes(2)
	ok(blocked[0] > hits0, "после паузы удар в поднятый щит даёт Blocked")
	shield.disconnect("Blocked", on_blocked)
	shield.Lower()
	for e in enemies_of(scene): e.Health.TakeDamage(1e9)
	await pframes(5)
