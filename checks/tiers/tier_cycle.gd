extends SceneTree
# Шаг 11: полный цикл ступеней через лагерь. Проба: app/probes/TierProbe.cs.
# godot-mono --headless --path . --fixed-fps 60 -s tier_cycle.gd
# Настоящий user://save.json не трогается: путь сохранения Session подменён до первого экрана.
# Победа ускорена читом: каждый появившийся враг сразу убивается, герой бессмертен.

var run_dir := checks_tmp("tier_cycle")
const DAMAGE_BONUS := 23

var checks := 0
var fails := 0
var session
var router
var probe
var rules
var db

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if not cond:
		fails += 1
	print(("PASS " if cond else "FAIL ") + msg)

func frames(n: int) -> void:
	for i in n:
		await process_frame

func _initialize() -> void:
	run.call_deferred()

func save_path() -> String:
	return run_dir + "/save.json"

func run() -> void:
	root.size = Vector2i(1152, 648)
	DirAccess.make_dir_recursive_absolute(run_dir)
	if FileAccess.file_exists(save_path()):
		DirAccess.remove_absolute(save_path())
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = save_path()
	session.NewGame(1)  # воин: класс по умолчанию (HeroClass.Warrior)
	probe = load("res://app/probes/TierProbe.cs").new()
	rules = load("res://data/progression/profile_rules.tres")
	db = load("res://data/items/item_database.tres")

	# Лагерь новой игры: открыта ступень 1, подпись из правил. Шаг 14: по умолчанию выбран бесконечный режим,
	# ступени есть только у арены — выбираем её, дальше лагерь сам держит этот выбор.
	var camp = await go(router.GoToCamp)
	ok(camp.SelectedMode == 0 and not camp.IsTierSelectVisible, "лагерь новой игры: бесконечный режим, ступеней не видно")
	var modes: OptionButton = camp.ModeSelect
	modes.select(modes.get_item_index(1))
	modes.item_selected.emit(modes.get_item_index(1))
	ok(camp.IsTierSelectVisible and session.SelectedLevelId == "level_01", "выбрана «Арена»: ступени видны")
	var opt: OptionButton = camp.get("_tierSelect")
	ok(camp.TierCount == 1 and opt.get_item_text(0) == "Ступень 1: враги ×1 здоровья, ×1 урона, опыт ×1, золото ×1", "лагерь: 1 ступень, «%s»" % opt.get_item_text(0))
	ok(session.SelectedTier == 1, "выбрана ступень 1")

	# Заход на ступени 1 → победа открывает ступень 2.
	await win_run(1, 1.0, 1.0)
	ok(probe.Highest(session) == 2, "победа на ступени 1 открыла ступень 2 (высшая %d)" % probe.Highest(session))
	camp = await go(router.GoToCamp)
	opt = camp.get("_tierSelect")
	ok(camp.TierCount == 2, "лагерь: 2 ступени")
	print("  пункты: ", opt.get_item_text(0), " | ", opt.get_item_text(1))
	ok(opt.get_item_text(1) == "Ступень 2: враги ×1,4 здоровья, ×1,5 урона, опыт ×1,5, золото ×1,4", "подпись ступени 2: «%s»" % opt.get_item_text(1))
	ok(FileAccess.file_exists(save_path()), "лагерь записал сохранение")
	# Выбор ступени 2 в лагере, как щелчок по пункту.
	opt.select(1)
	opt.item_selected.emit(1)
	ok(session.SelectedTier == 2, "в лагере выбрана ступень 2")

	# Заход на ступени 2 идёт с множителями, победа открывает ступень 3.
	await win_run(2, 1.4, 1.5)
	ok(probe.Highest(session) == 3, "победа на ступени 2 открыла ступень 3")
	camp = await go(router.GoToCamp)
	ok(camp.TierCount == 3, "лагерь: 3 ступени")
	ok(describe_file() == 3, "сохранение на диске помнит ступень 3")

	# Последняя ступень: открыть до 5, выбрать в лагере, победить — ошибок нет, ступеней по-прежнему 5.
	probe.Unlock(session, 5)
	camp = await go(router.GoToCamp)
	opt = camp.get("_tierSelect")
	ok(camp.TierCount == 5, "лагерь: 5 ступеней")
	print("  ступень 5: ", opt.get_item_text(4))
	opt.select(4)
	opt.item_selected.emit(4)
	ok(session.SelectedTier == 5, "в лагере выбрана ступень 5")
	await win_run(5, 2.8, 3.2)
	ok(probe.Highest(session) == 5, "победа на последней ступени ничего не открыла (высшая %d)" % probe.Highest(session))
	camp = await go(router.GoToCamp)
	ok(camp.TierCount == 5 and session.SelectedTier == 5, "лагерь после победы на 5: 5 ступеней, выбрана 5")
	ok(describe_file() == 5, "сохранение помнит ступень 5")
	await go(router.GoToMainMenu)

	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	for i in 20:
		await process_frame
	quit(1 if fails > 0 else 0)

func go(fn: Callable) -> Node:
	fn.call()
	await frames(4)
	return current_scene

func describe_file() -> int:
	var s = load("res://app/Session.cs").new()
	s.SavePath = save_path()
	s.Setup(rules, db)
	s.name = "FileProbeSession"
	root.add_child(s)
	var highest: int = probe.Highest(s)
	root.remove_child(s)
	s.free()
	return highest

# Заход через SceneRouter, победа читом. Проверяет ступень захода и множители появившихся врагов.
func win_run(tier: int, h: float, d: float) -> void:
	var sc = await go(router.GoToRun)
	var rc = sc.get_node("Run")
	var hero = sc.get_node("Hero")
	ok(rc.Tier == tier and is_equal_approx(rc.EnemyHealthMultiplier, h) and is_equal_approx(rc.EnemyDamageMultiplier, d),
		"заход: ступень %d, ×%s, ×%s" % [rc.Tier, rc.EnemyHealthMultiplier, rc.EnemyDamageMultiplier])
	ok(sc.get_node("HudRoot/%TierLabel").text == "Ступень %d" % tier, "HUD: «%s»" % sc.get_node("HudRoot/%TierLabel").text)
	var seen := 0
	var bad := 0
	var bosses := 0
	var summoned_ok := 0
	var checked := {}
	var frames_left := 60 * 60 * 6
	while rc.State != 3 and frames_left > 0:
		if hero.Health.MaxHealth < 1e6:
			hero.Health.SetMaxHealth(1e7)
		hero.Health.Restore()
		if rc.State == 2:
			if rc.IsChoosingAbility:
				rc.ChooseAbility(rc.CurrentChoice[0].Id)
			else:
				rc.StartNextWave()
		for e in sc.get_node("Enemies").get_children():
			if e.IsDead or checked.has(e.get_instance_id()):
				continue
			checked[e.get_instance_id()] = true
			seen += 1
			var base: float = 20.0 + 10.0 * e.Def.Endurance
			if not (is_equal_approx(e.Health.MaxHealth, base * h) and is_equal_approx(e.Stats.GetStat(DAMAGE_BONUS), d - 1.0)):
				bad += 1
				print("  неверно: %s %s/%s DamageBonus %s" % [e.Def.Id, e.Health.Current, e.Health.MaxHealth, e.Stats.GetStat(DAMAGE_BONUS)])
			if e.Def.IsBoss:
				bosses += 1
				# Босс живёт 15 с, чтобы успеть призвать.
				var boss = e
				get_root().get_tree().create_timer(15.0, true, true).timeout.connect(func(): if is_instance_valid(boss) and not boss.IsDead: boss.Health.TakeDamage(1e9))
				continue
			if rc.get_node("WaveSpawner").IsSummoned(e):
				summoned_ok += 1
			e.Health.TakeDamage(1e9)
		await physics_frame
		frames_left -= 1
	ok(rc.State == 3, "заход на ступени %d выигран (волна %d)" % [tier, rc.CurrentWave])
	ok(seen > 100 and bad == 0 and bosses == 1, "враги захода: %d, с неверными числами %d, босс %d, призванных %d" % [seen, bad, bosses, summoned_ok])
	await frames(10)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
