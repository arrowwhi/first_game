extends SceneTree

# Шаг 8 + добыча шага 9 в главной сцене: зелье маны, модификаторы способностей и усилений добычи, перезапуск.
# godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const MAIN := "res://app/main.tscn"
const MANA := 3
const BUFF := 4
const DOUBLE_DAMAGE := 1
const SPEED := 2
const MOVE_SPEED := 15
const CRIT := 17
const DAMAGE_BONUS := 23
var tmp_save := checks_tmp("loot_with_abilities").path_join("save.json")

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

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await RenderingServer.frame_post_draw
	var path := shots_dir.path_join(name + ".png")
	root.get_texture().get_image().save_png(path)
	print("  SHOT ", path)

func of_kind(loot: Node, kind: int) -> Array:
	var res := []
	for p in loot.GetPickups():
		if is_instance_valid(p) and p.Kind == kind:
			res.append(p)
	return res

func buff_of(loot: Node, buff: int) -> Array:
	var res := []
	for p in of_kind(loot, BUFF):
		if p.Buff == buff:
			res.append(p)
	return res

func put_on(p: Node, target: Node3D) -> void:
	p.global_position = Vector3(target.global_position.x, 0.0, target.global_position.z)

func far_point(hero: Node3D, dx: float) -> Vector3:
	return Vector3(hero.global_position.x + dx, 0.0, hero.global_position.z)

# Бросает добычу элиты вдали, пока не выпадет нужное (kind, а для усиления — вид buff).
func drop_until(loot: Node, hero: Node3D, kind: int, buff := 0) -> Node:
	for i in 200:
		var found := buff_of(loot, buff) if kind == BUFF else of_kind(loot, kind)
		if found.size() > 0:
			return found[0]
		loot.DropFor("elite_warrior", far_point(hero, 10.0))
		await frames(1)
	return null

func finish_choices(rc: Node) -> void:
	# ПРАВКА ПАЧКИ 1 ШАГА 8: применяемых четыре; «Лечение» при полном здоровье не применяется, а проверка ниже жмёт Q
	# при полном здоровье — поэтому бот лечение не берёт (берёт первую другую карточку).
	while rc.IsChoosingAbility:
		var pick: String = rc.CurrentChoice[0].Id
		for a in rc.CurrentChoice:
			if a.Id != "heal":
				pick = a.Id
				break
		rc.ChooseAbility(pick)
		await frames(1)

func run() -> void:
	var user_save := ProjectSettings.globalize_path("user://save.json")
	var existed := FileAccess.file_exists(user_save)
	var md5 := FileAccess.get_md5(user_save) if existed else ""
	root.get_node("Session").SavePath = tmp_save
	root.size = Vector2i(1152, 648)
	change_scene_to_file(MAIN)
	await frames(5)
	var scene: Node = current_scene
	var rc: Node = scene.get_node("Run")
	var hero: Node3D = scene.get_node("Hero")
	var loot: Node = scene.get_node("LootController")
	var hud: Node = scene.get_node("HudRoot")
	var ab: Node = rc.Abilities
	var mana: Node = hero.Mana
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	var crit_base: float = hero.Stats.GetStat(CRIT)
	var speed_base: float = hero.Stats.GetStat(MOVE_SPEED)
	var dmg_base: float = hero.Stats.GetStat(DAMAGE_BONUS)
	ok(loot.IsSetUp and rc.IsChoosingAbility, "добыча настроена, идёт выбор перед волной 1")
	await finish_choices(rc)
	rc.StartNextWave()
	await frames(2)
	ok(rc.State == 1 and ab.GetSlotDef(0) != null, "волна 1, в слоте Q %s" % ab.GetSlotDef(0).Id)

	# ---------- Зелье маны ----------
	print("== Зелье маны")
	var potions := []
	loot.ManaPotionPicked.connect(func(f): potions.append(f))
	var fraction: float = load("res://data/loot/pickup_rules.tres").ManaPotionFraction
	ok(mana.TrySpend(30.0), "потрачено 30 маны")
	var p: Node = await drop_until(loot, hero, MANA)
	ok(p != null, "выпало зелье маны")
	var before: float = mana.Current
	put_on(p, hero)
	await frames(4)
	var expected: float = before + fraction * mana.Max
	ok(potions.size() == 1 and abs(mana.Current - expected) < 0.2, "зелье: %.2f → %.2f (ожидалось ~%.2f, +%s × %s)" % [before, mana.Current, expected, fraction, mana.Max])
	ok(hud.get_node("%ManaBar").ValueText == "Мана %d / %d" % [int(floor(mana.Current)), int(mana.Max)], "полоска: " + hud.get_node("%ManaBar").ValueText)
	mana.Refill()
	ok(mana.TrySpend(5.0), "потрачено 5 маны из полной")
	p = await drop_until(loot, hero, MANA)
	put_on(p, hero)
	await frames(4)
	ok(potions.size() == 2 and is_equal_approx(mana.Current, mana.Max), "зелье при почти полной мане: %.2f / %.2f, не выше максимума" % [mana.Current, mana.Max])

	# ---------- Модификаторы способностей и усилений ----------
	print("== Крит от способности и усиления добычи")
	ok(ab.Take("crit_chance"), "взят шанс крита")
	ok(is_equal_approx(hero.Stats.GetStat(CRIT), crit_base + 0.05), "CritChance %s" % hero.Stats.GetStat(CRIT))
	p = await drop_until(loot, hero, BUFF, SPEED)
	put_on(p, hero)
	await frames(4)
	ok(is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), speed_base * 1.5), "усиление скорости: MoveSpeed %s" % hero.Stats.GetStat(MOVE_SPEED))
	p = await drop_until(loot, hero, BUFF, DOUBLE_DAMAGE)
	put_on(p, hero)
	await frames(4)
	var dmg_buffed: float = hero.Stats.GetStat(DAMAGE_BONUS)
	ok(dmg_buffed != dmg_base, "двойной урон: DamageBonus %s → %s" % [dmg_base, dmg_buffed])
	ok(ab.Take("crit_chance"), "крит взят второй раз во время усилений")
	ok(is_equal_approx(hero.Stats.GetStat(CRIT), crit_base + 0.10) and is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), speed_base * 1.5) and hero.Stats.GetStat(DAMAGE_BONUS) == dmg_buffed,
		"крит %s, скорость и урон усилений не тронуты" % hero.Stats.GetStat(CRIT))
	ok(ab.TryUseSlot(0), "огненный шар во время усилений")
	await frames(10)
	await shot("s8_loot_hud")
	var g := 0
	while (loot.BuffTimeLeft(SPEED) > 0.0 or loot.BuffTimeLeft(DOUBLE_DAMAGE) > 0.0) and g < 900:
		await physics_frame
		g += 1
	ok(loot.BuffTimeLeft(SPEED) == 0.0 and loot.BuffTimeLeft(DOUBLE_DAMAGE) == 0.0, "усиления кончились через %d кадров" % g)
	await frames(2)
	ok(is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), speed_base) and is_equal_approx(hero.Stats.GetStat(DAMAGE_BONUS), dmg_base), "снятие усилений вернуло скорость %s и урон %s" % [hero.Stats.GetStat(MOVE_SPEED), hero.Stats.GetStat(DAMAGE_BONUS)])
	ok(is_equal_approx(hero.Stats.GetStat(CRIT), crit_base + 0.10), "крит способности остался: %s" % hero.Stats.GetStat(CRIT))

	# ---------- Перезапуск сбрасывает и то, и другое ----------
	print("== Перезапуск")
	p = await drop_until(loot, hero, BUFF, SPEED)
	put_on(p, hero)
	await frames(4)
	ok(is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), speed_base * 1.5) and hud.get_node("%BuffIcons").ShownCount > 0, "перед перезапуском: усиление скорости и значок")
	ok(mana.TrySpend(10.0), "перед перезапуском потрачена мана")
	hud.get_node("%RestartButton").pressed.emit()
	await frames(5)
	scene = current_scene
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	loot = scene.get_node("LootController")
	hud = scene.get_node("HudRoot")
	ab = rc.Abilities
	ok(is_equal_approx(hero.Stats.GetStat(CRIT), crit_base) and is_equal_approx(hero.Stats.GetStat(MOVE_SPEED), speed_base) and is_equal_approx(hero.Stats.GetStat(DAMAGE_BONUS), dmg_base),
		"новый заход: крит %s, скорость %s, урон %s — базовые" % [hero.Stats.GetStat(CRIT), hero.Stats.GetStat(MOVE_SPEED), hero.Stats.GetStat(DAMAGE_BONUS)])
	ok(hud.get_node("%BuffIcons").ShownCount == 0 and loot.BuffTimeLeft(SPEED) == 0.0, "значков усилений нет")
	ok(ab.GetSlotDef(0) == null and ab.TimesTaken("crit_chance") == 0 and rc.IsChoosingAbility and rc.ChoiceKind == 1, "способностей нет, снова выбор применяемой")
	ok(hero.Mana.Current == hero.Mana.Max, "мана полная: %s / %s" % [hero.Mana.Current, hero.Mana.Max])
	await frames(2)
	await shot("s8_loot_choice")

	print("== user://save.json")
	ok(FileAccess.file_exists(user_save) == existed and (not existed or FileAccess.get_md5(user_save) == md5), "user://save.json не изменён")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
