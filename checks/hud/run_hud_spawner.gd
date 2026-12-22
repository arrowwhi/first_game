extends SceneTree

# HUD захода на настоящем WaveSpawner: счётчики волны и врагов, перерыв, победа и поражение.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s <этот файл>

const SCENE := "res://features/hud/run_hud_test.tscn"
var failures := 0
var checks := 0

func _initialize() -> void:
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

# Ждёт, пока условие станет истинным, не дольше limit кадров.
func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func run() -> void:
	change_scene_to_file(SCENE)
	await frames(5)
	var scene: Node = current_scene
	var rc: Node = scene.get_node("RunController")
	var hud: Node = scene.get_node("HudRoot")
	var hero: Node = scene.get_node("Hero")
	# Герой не должен погибнуть за время проверки.
	hero.Health.MaxHealth = 1000000.0
	hero.Health.Restore()

	var wave_label: Label = hud.get_node("%WaveLabel")
	var enemies_label: Label = hud.get_node("%EnemiesLabel")
	var inter: Control = hud.get_node("%IntermissionPanel")
	var outcome: Control = hud.get_node("%OutcomePanel")
	var next_btn: Button = hud.get_node("%NextWaveButton")
	var victory: Control = hud.get_node("%VictoryTitle")

	ok(rc.State == 1, "после старта State == WaveInProgress")
	ok(wave_label.text == "Волна 1 / 10", "счётчик волны: " + wave_label.text)
	var total: int = rc.EnemiesTotal
	ok(total > 0 and enemies_label.text == "Осталось: %d / %d" % [total, total], "счётчик врагов на старте: " + enemies_label.text)
	ok(scene.AliveEnemyCount == 0, "в кадре старта врагов ещё нет (подсветка места)")
	ok(not inter.visible and not outcome.visible, "панели скрыты во время волны")

	var total_waves: int = rc.TotalWaves
	for wave in range(1, total_waves + 1):
		ok(rc.CurrentWave == wave and rc.State == 1, "волна %d идёт" % wave)
		# Убиваем появившихся, пока волна не кончится: враги выходят группами с задержками.
		var guard := 0
		while rc.State == 1 and guard < 3600:
			if scene.AliveEnemyCount > 0:
				scene.KillAllEnemies()
			await physics_frame
			guard += 1
		ok(rc.EnemiesRemaining == 0, "волна %d: осталось 0 (кадров %d)" % [wave, guard])
		await frames(2)
		if wave < total_waves:
			ok(rc.State == 2, "волна %d: перерыв" % wave)
			ok(inter.visible and not outcome.visible, "волна %d: панель перерыва видна" % wave)
			next_btn.pressed.emit()
			next_btn.pressed.emit()
			await frames(2)
			ok(rc.CurrentWave == wave + 1, "двойное «Дальше» даёт волну %d, а не %d" % [wave + 1, rc.CurrentWave])
			ok(not inter.visible, "панель перерыва спрятана")
			ok(wave_label.text == "Волна %d / %d" % [wave + 1, total_waves], "счётчик: " + wave_label.text)

	ok(rc.State == 3, "после последней волны State == Won")
	ok(outcome.visible and victory.visible, "панель исхода с «Победа»")
	ok(not inter.visible, "панели перерыва нет")

	# Поражение: новая загрузка сцены, герой гибнет во время волны.
	change_scene_to_file(SCENE)
	await frames(5)
	scene = current_scene
	rc = scene.get_node("RunController")
	hud = scene.get_node("HudRoot")
	hero = scene.get_node("Hero")
	await wait_until(func(): return scene.AliveEnemyCount > 0, 600)
	ok(scene.AliveEnemyCount > 0, "вторая загрузка: враги появились")
	hero.Health.TakeDamage(100000.0)
	await frames(3)
	ok(rc.State == 4, "смерть героя: State == Lost")
	ok(hud.get_node("%OutcomePanel").visible and hud.get_node("%DefeatTitle").visible, "панель исхода с «Поражение»")
	ok(not hud.get_node("%DeathTitle").visible and not hud.get_node("%VictoryTitle").visible, "других заголовков нет")
	var remaining_before: int = rc.EnemiesRemaining
	var alive_before: int = scene.AliveEnemyCount
	await frames(300)
	ok(scene.AliveEnemyCount <= alive_before, "после поражения новые враги не появляются (%d -> %d)" % [alive_before, scene.AliveEnemyCount])
	ok(rc.EnemiesRemaining == remaining_before, "счётчик после поражения не меняется сам")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
