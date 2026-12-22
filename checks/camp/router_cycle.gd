extends SceneTree
# Переходы между экранами через SceneRouter. Режим — первый аргумент после «--»:
#   camp   — лагерь на свежем профиле открывается и живёт 60 кадров;
#   cycle  — меню → лагерь → заход (выбор перед волной 1, волна 1) → «В лагерь»; файл записан, пауза снята;
#   cycle2 — меню → лагерь → заход → лагерь → заход;
#   pause  — меню → лагерь → заход → пауза «В лагерь» → заход → пауза «В главное меню» (с подтверждением).
# Настоящий user://save.json не трогается: путь файла подменяется до первого экрана (папка CHECKS_TMP).

var checks := 0
var fails := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		fails += 1
		print("FAIL ", msg)

# Временная папка прогона: CHECKS_TMP от раннера, иначе подпапка системной временной папки.
func checks_tmp() -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks").path_join("router_cycle")
	DirAccess.make_dir_recursive_absolute(dir)
	return dir

func frames(n: int) -> void:
	for i in n:
		await process_frame

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	var mode: String = args[0] if args.size() > 0 else "cycle"
	var dir := checks_tmp().path_join(mode)
	DirAccess.make_dir_recursive_absolute(dir)
	if FileAccess.file_exists(dir + "/save.json"):
		DirAccess.remove_absolute(dir + "/save.json")
	var session: Node = root.get_node("Session")
	var router: Node = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	if mode == "camp":
		change_scene_to_file("res://features/camp/camp_screen.tscn")
		await frames(60)
		ok(current_scene != null and current_scene.name == "CampScreen", "лагерь открыт: " + str(current_scene.name if current_scene else "<нет>"))
	elif mode == "cycle":
		router.GoToMainMenu()
		await frames(10)
		ok(current_scene.name == "MainMenu", "меню: " + current_scene.name)
		router.GoToCamp()
		await frames(20)
		ok(current_scene.name == "CampScreen", "лагерь: " + current_scene.name)
		router.GoToRun()
		await frames(10)
		var rc: Node = current_scene.get_node("Run")
		var choice: Control = current_scene.get_node("HudRoot/%AbilityChoiceScreen")
		ok(current_scene.name == "Main" and rc.IsChoosingAbility and choice.is_visible_in_tree(),
			"заход: выбор перед волной 1 на экране (state=%s, wave=%s)" % [rc.State, rc.CurrentWave])
		# Выбор перед волной 1: первая карточка, пока выбор не закончится.
		while rc.IsChoosingAbility:
			rc.ChooseAbility(rc.CurrentChoice[0].Id)
			await frames(1)
		rc.StartNextWave()
		await frames(60)
		ok(rc.CurrentWave == 1 and not choice.is_visible_in_tree(), "волна 1 идёт, экран выбора скрыт (wave=%s)" % rc.CurrentWave)
		current_scene.get_node("HudRoot").CampRequested.emit()
		await frames(20)
		ok(current_scene.name == "CampScreen", "после «В лагерь» — лагерь: " + current_scene.name)
		ok(FileAccess.file_exists(dir + "/save.json"), "профиль записан во временный файл")
		ok(root.find_child("AbilityChoiceScreen", true, false) == null, "экрана выбора способности не осталось")
		ok(not paused, "пауза снята")
	elif mode == "cycle2":
		router.GoToMainMenu()
		await frames(10)
		var names := [String(current_scene.name)]
		for step in [router.GoToCamp, router.GoToRun, router.GoToCamp, router.GoToRun]:
			step.call()
			await frames(30)
			names.append(String(current_scene.name))
			if current_scene.name == "Main":
				var r: Node = current_scene.get_node("Run")
				while r.IsChoosingAbility:
					r.ChooseAbility(r.CurrentChoice[0].Id)
					await frames(1)
				r.StartNextWave()
				await frames(30)
		ok(names == ["MainMenu", "CampScreen", "Main", "CampScreen", "Main"], "путь: " + " → ".join(names))
	elif mode == "pause":
		router.GoToMainMenu()
		await frames(10)
		var names := [String(current_scene.name)]
		router.GoToCamp()
		await frames(20)
		names.append(String(current_scene.name))
		for exit_to in ["Camp", "MainMenu"]:
			session.TrySelectRun("level_01", 1)
			router.GoToRun()
			await frames(20)
			names.append(String(current_scene.name))
			var r: Node = current_scene.get_node("Run")
			while r.IsChoosingAbility:
				r.ChooseAbility(r.CurrentChoice[0].Id)
				await frames(1)
			r.StartNextWave()
			await frames(30)
			var pm: Node = current_scene.get_node("PauseMenu")
			var esc := InputEventKey.new()
			esc.physical_keycode = KEY_ESCAPE
			esc.pressed = true
			Input.parse_input_event(esc)
			await frames(2)
			var up: InputEventKey = esc.duplicate()
			up.pressed = false
			Input.parse_input_event(up)
			await frames(2)
			ok(pm.IsOpen and paused, "Esc в заходе открыл паузу (перед «%s»)" % exit_to)
			pm.get_node("Root/Center/Panel/Buttons/" + exit_to).pressed.emit()
			if exit_to == "MainMenu":
				await frames(1)
				pm.get_node("Root/Confirm/Panel/Box/Buttons/Confirm").pressed.emit()
			await frames(20)
			names.append(String(current_scene.name))
			ok(not paused, "после «%s» пауза снята" % exit_to)
		ok(names == ["MainMenu", "CampScreen", "Main", "CampScreen", "Main", "MainMenu"], "путь: " + " → ".join(names))
	else:
		ok(false, "неизвестный режим " + mode)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
