extends SceneTree

# Проверка сборки шага 3 в главной сцене: полный заход, поражение, перезапуск с обеих панелей.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]
const Mouse := preload("res://checks/common/mouse.gd")

const SCENE := "res://app/main.tscn"
var failures := 0
var checks := 0
var shots_dir := ""

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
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
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await process_frame
	await process_frame
	var img := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	img.save_png(path)
	print("  SHOT ", path)

# Нажатие кнопки в фокусе действием ui_accept, как Enter на клавиатуре.
func press_accept() -> void:
	var ev := InputEventAction.new()
	ev.action = "ui_accept"
	ev.pressed = true
	Input.parse_input_event(ev)
	await process_frame
	var up := InputEventAction.new()
	up.action = "ui_accept"
	up.pressed = false
	Input.parse_input_event(up)
	await process_frame

# Щелчок левой кнопкой мыши в экранной точке: нажатие, кадр, отпускание.
func click_at(pos: Vector2) -> void:
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		ev.position = Mouse.to_window(root, pos)
		ev.global_position = ev.position
		Input.parse_input_event(ev)
		await process_frame
		await physics_frame

var swings := 0
func on_swing() -> void:
	swings += 1

var button_presses := 0
func on_button_pressed() -> void:
	button_presses += 1

# Кнопка целиком внутри окна, иначе щелчок по её центру промахнётся.
func inside_viewport(btn: Control) -> bool:
	return root.get_visible_rect().encloses(btn.get_global_rect())

func watch_swings(hero: Node) -> void:
	hero.Weapon.AttackStarted.connect(on_swing)

func alive_enemies(scene: Node) -> Array:
	var res := []
	for e in scene.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

func kill_alive(scene: Node) -> void:
	for e in alive_enemies(scene):
		e.get_node("HealthComponent").TakeDamage(1000000.0)

# ПРАВКА ПАЧКИ 1 ШАГА 8: бот не берёт «Запас здоровья» (пересчёт максимума снимает бессмертие 1e6)
# и «Дополнительную жизнь» (перехватывает смерть); иначе первая карточка.
func bot_pick(r: Node) -> String:
	for a in r.CurrentChoice:
		if a.Id != "max_health" and a.Id != "extra_life":
			return a.Id
	return r.CurrentChoice[0].Id

# ПРАВКА ШАГА 8: выборы способностей в перерыве делает бот (первая карточка).
func finish_choices(sc: Node) -> void:
	var r: Node = sc.get_node("Run")
	while r.IsChoosingAbility:
		r.ChooseAbility(bot_pick(r))
		await frames(1)

# ПРАВКА ШАГА 8: перед волной 1 теперь перерыв с выбором применяемой; выбираем и начинаем волну 1.
func pass_wave1_choice(sc: Node) -> void:
	var r: Node = sc.get_node("Run")
	if r.State == 2 and r.CurrentWave == 0:
		await finish_choices(sc)
		r.StartNextWave()
		await frames(1)

func load_main() -> Node:
	# Без окна корневое окно 64 × 64, и HUD лежит за его краем: щелчки по кнопкам мимо. Ставим размер окна проекта.
	# Здесь уже не _initialize (run вызван отложенно): размер, поставленный в _initialize, движок сбрасывает.
	root.size = Vector2i(1152, 648)
	change_scene_to_file(SCENE)
	await frames(5)
	await pass_wave1_choice(current_scene)
	return current_scene

func run() -> void:
	# ---------- Полный заход ----------
	print("== Полный заход")
	var scene: Node = await load_main()
	var rc: Node = scene.get_node("Run")
	var hud: Node = scene.get_node("HudRoot")
	var hero: Node = scene.get_node("Hero")
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()

	var wave_label: Label = hud.get_node("%WaveLabel")
	var enemies_label: Label = hud.get_node("%EnemiesLabel")
	var inter: Control = hud.get_node("%IntermissionPanel")
	var inter_label: Label = hud.get_node("%IntermissionLabel")
	var outcome: Control = hud.get_node("%OutcomePanel")
	var next_btn: Button = hud.get_node("%NextWaveButton")

	ok(rc.State == 1 and rc.CurrentWave == 1, "старт: State == WaveInProgress, волна 1")
	# Шаг 14: арену уровня (LevelDef.Arena) Main ставит под узел Stage, точку старта даёт скрипт Arena.
	var stage: Node3D = scene.get_node("Stage")
	ok(stage.get_child_count() == 1 and stage.get_child(0).name == "Arena01" and rc.Level.Arena.resource_path == "res://features/arenas/arena_01.tscn",
		"под Stage одна арена уровня: %s" % [stage.get_children()])
	ok(hero.global_position.distance_to(stage.get_node("Arena01").HeroStart.global_position) < 0.01, "герой в HeroStart")
	ok(wave_label.text == "Волна 1 / 10", "счётчик волны: " + wave_label.text)
	ok(enemies_label.text == "Осталось: %d / %d" % [rc.EnemiesTotal, rc.EnemiesTotal], "счётчик врагов: " + enemies_label.text)
	ok(scene.get_node("Enemies").get_child_count() == 0, "в кадре старта врагов ещё нет")
	await wait_until(func(): return alive_enemies(scene).size() > 0, 300)
	ok(alive_enemies(scene).size() > 0, "враги волны 1 появились")
	await shot("01_wave")
	watch_swings(hero)
	await click_at(Vector2(100, 600))
	await frames(2)
	ok(swings == 1, "контроль: щелчок по полю даёт взмах (%d)" % swings)
	await frames(60)

	var total_waves: int = rc.TotalWaves
	ok(total_waves == 10, "волн в уровне: %d" % total_waves)
	for wave in range(1, total_waves + 1):
		ok(rc.CurrentWave == wave and rc.State == 1, "волна %d идёт" % wave)
		ok(wave_label.text == "Волна %d / %d" % [wave, total_waves], "  счётчик: " + wave_label.text)
		var guard := 0
		while rc.State == 1 and guard < 3600:
			kill_alive(scene)
			await physics_frame
			guard += 1
		ok(rc.EnemiesRemaining == 0, "  волна %d: осталось 0 (кадров %d)" % [wave, guard])
		await frames(2)
		if wave < total_waves:
			await finish_choices(scene)
			ok(rc.State == 2 and inter.visible and not outcome.visible, "  перерыв, панель перерыва видна: " + inter_label.text)
			if wave == 1:
				await shot("02_intermission")
			# Чётные волны — ui_accept по кнопке в фокусе, нечётные — сигнал pressed.
			if wave == 1:
				swings = 0
				button_presses = 0
				next_btn.pressed.connect(on_button_pressed)
				ok(inside_viewport(next_btn), "  «Дальше» внутри окна %s: %s" % [root.get_visible_rect().size, next_btn.get_global_rect()])
				await click_at(next_btn.get_global_rect().get_center())
				await frames(2)
				ok(button_presses == 1, "  щелчок мышью нажал «Дальше» (pressed: %d)" % button_presses)
				ok(swings == 0 and not hero.Weapon.IsBusy, "  щелчок мышью по «Дальше» не даёт взмаха")
			elif wave % 2 == 0:
				await press_accept()
			else:
				next_btn.pressed.emit()
			await frames(2)
			ok(rc.CurrentWave == wave + 1 and not inter.visible, "  «Дальше» → волна %d" % rc.CurrentWave)

	ok(rc.State == 3, "после волны 10 State == Won")
	ok(outcome.visible and hud.get_node("%VictoryTitle").visible and not inter.visible, "панель «Победа»: " + hud.get_node("%OutcomeWaveLabel").text)
	await frames(30)
	await shot("03_victory")

	# ---------- Перезапуск после победы ----------
	print("== Перезапуск после победы")
	var old_scene := scene
	swings = 0
	button_presses = 0
	var restart_btn: Button = hud.get_node("%RestartButton")
	restart_btn.pressed.connect(on_button_pressed)
	ok(inside_viewport(restart_btn), "«Начать заново» внутри окна: %s" % restart_btn.get_global_rect())
	await click_at(restart_btn.get_global_rect().get_center())
	ok(button_presses == 1, "щелчок мышью нажал «Начать заново» (pressed: %d)" % button_presses)
	await frames(5)
	scene = current_scene
	ok(scene != old_scene and not is_instance_valid(old_scene), "щелчок мышью по «Начать заново»: сцена перезагружена, старая освобождена")
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	await pass_wave1_choice(scene)
	watch_swings(hero)
	await frames(10)
	ok(swings == 0 and not Input.is_action_pressed("attack"), "щелчок по «Начать заново» не дал взмаха ни старому, ни новому герою")
	hud = scene.get_node("HudRoot")
	ok(rc.State == 1 and rc.CurrentWave == 1, "после победы: волна 1, State == WaveInProgress")
	ok(hero.Health.Current == hero.Health.MaxHealth and hero.Health.MaxHealth == 100.0, "у героя полное HP: %s / %s" % [hero.Health.Current, hero.Health.MaxHealth])
	ok(hud.get_node("%WaveLabel").text == "Волна 1 / 10" and not hud.get_node("%OutcomePanel").visible, "HUD: волна 1, панели исхода нет")

	# ---------- Поражение ----------
	print("== Поражение")
	# Герой терпит удары, пока враги не подойдут и не начнут бить: проверяем, что после поражения бой остановился.
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	var hit := await wait_until(func(): return hero.Health.Current < hero.Health.MaxHealth, 1800)
	ok(hit, "враги дошли до героя и ударили")
	# Оставляем 1 HP: смертельным должен быть настоящий удар скелета, он приходит из сигнала зоны (обработчик физики).
	hero.Health.TakeDamage(hero.Health.Current - 1.0)
	ok(not hero.IsDead and hero.Health.Current == 1.0, "у героя 1 HP")
	var died := await wait_until(func(): return hero.IsDead, 1800)
	ok(died, "герой погиб от удара скелета")
	await frames(2)
	ok(rc.State == 4, "смерть героя: State == Lost")
	var hud_outcome: Control = hud.get_node("%OutcomePanel")
	ok(hud_outcome.visible and hud.get_node("%DefeatTitle").visible and not hud.get_node("%DeathTitle").visible, "панель «Поражение»: " + hud.get_node("%OutcomeWaveLabel").text)
	var enemies_root: Node3D = scene.get_node("Enemies")
	# Шаг 7: заморозки больше нет, враги сами уходят в Idle по смерти цели.
	ok(enemies_root.process_mode == Node.PROCESS_MODE_INHERIT, "обработка Enemies не выключается")

	var count_before := enemies_root.get_child_count()
	var pos_before := {}
	var anim_before := {}
	for e in enemies_root.get_children():
		pos_before[e] = e.global_position
		var ap = e.find_child("AnimationPlayer", true, false)
		if ap != null:
			anim_before[e] = ap.current_animation_position
	await frames(300)
	ok(enemies_root.get_child_count() == count_before, "новые враги не появились (%d → %d)" % [count_before, enemies_root.get_child_count()])
	var moved := 0
	var animated := 0
	for e in pos_before.keys():
		if e.global_position.distance_to(pos_before[e]) > 0.05:
			moved += 1
		if not e.IsDead and String(e.StateMachine.Current.name) != "Idle":
			animated += 1
	ok(moved == 0, "живые враги не двигаются (сдвинулось %d из %d)" % [moved, count_before])
	ok(animated == 0, "все живые враги в Idle (не в Idle: %d)" % animated)
	ok(rc.State == 4 and hud_outcome.visible, "через 5 с всё ещё «Поражение»")
	await shot("04_defeat")

	# ---------- Перезапуск после поражения ----------
	print("== Перезапуск после поражения")
	old_scene = scene
	await press_accept()
	await frames(5)
	scene = current_scene
	ok(scene != old_scene and not is_instance_valid(old_scene), "сцена перезагружена")
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	hud = scene.get_node("HudRoot")
	await pass_wave1_choice(scene)
	ok(rc.State == 1 and rc.CurrentWave == 1, "после поражения: волна 1")
	ok(hero.Health.Current == 100.0 and not hero.IsDead, "у героя полное HP: %s" % hero.Health.Current)
	ok(scene.get_node("Enemies").process_mode == Node.PROCESS_MODE_INHERIT, "Enemies снова обрабатывается")
	ok(not hud.get_node("%OutcomePanel").visible, "панели исхода нет")
	await wait_until(func(): return alive_enemies(scene).size() > 0, 300)
	ok(alive_enemies(scene).size() > 0, "враги новой волны 1 появились")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
