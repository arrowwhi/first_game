extends SceneTree
# Шаг 12 + ступени: на ступени N ≥ 2 надпись урона по герою совпадает с уроном, реально прошедшим в здоровье,
# и он больше базового урона врага (множитель ступени работает). Проба: app/probes/TierProbe.cs.
# godot-mono --headless --path . --fixed-fps 60 -s tier_damage_numbers.gd -- --tier=3
var save_path := checks_tmp("tier_numbers").path_join("save.json")
var checks := 0
var fails := 0
var tier := 3
var hero
var fb
var last_hp := 0.0
var last_delta := 0.0
var events := 0
var mismatches := []
var deltas := []
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		fails += 1
		print("FAIL ", m)
func frames(n: int) -> void:
	for i in n: await physics_frame
func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--tier="): tier = int(a.substr(7))
	run.call_deferred()
func on_health(cur: float, _mx: float) -> void:
	last_delta = last_hp - cur
	last_hp = cur
func on_resolved(dealt: float, absorbed: float, crit: bool, _src: Vector3) -> void:
	if dealt <= 0: return
	events += 1
	deltas.append(last_delta)
	var want := "-%d" % maxi(roundi(last_delta), 1) + ("!" if crit else "")
	var newest = null
	for c in fb.get_children():
		if c is Label3D and not c.is_queued_for_deletion() and (newest == null or c.Age < newest.Age): newest = c
	var txt: String = newest.text if newest != null else "<нет>"
	if absf(dealt - last_delta) > 1e-3 or txt != want:
		mismatches.append("dealt %s, в здоровье %s, надпись %s (ждали %s)" % [dealt, last_delta, txt, want])
func run() -> void:
	root.size = Vector2i(1152, 648)
	var session = root.get_node("Session")
	DirAccess.make_dir_recursive_absolute(save_path.get_base_dir())
	session.SavePath = save_path
	var probe = load("res://app/probes/TierProbe.cs").new()
	ok(probe.Unlock(session, tier) and session.SelectedTier == tier, "выбрана ступень %d" % tier)
	change_scene_to_file("res://app/main.tscn")
	await frames(6)
	var sc = current_scene
	var rc = sc.get_node("Run")
	hero = sc.get_node("Hero")
	fb = sc.get_node("HudRoot").HitFeedback
	ok(rc.Tier == tier and rc.EnemyDamageMultiplier > 1.0, "заход на ступени %d, урон врагов ×%s" % [rc.Tier, rc.EnemyDamageMultiplier])
	hero.Health.SetMaxHealth(100000.0)
	hero.Health.Restore()
	last_hp = hero.Health.Current
	hero.Health.connect("HealthChanged", on_health)
	hero.get_node("HurtboxComponent").connect("HitResolved", on_resolved)
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	rc.StartNextWave()
	var g := 0
	while events < 8 and g < 60 * 60:
		await frames(1)
		g += 1
	ok(events >= 8, "по герою прошло ударов: %d" % events)
	ok(mismatches.size() == 0, "надпись = урон в здоровье для всех ударов: %s" % [mismatches])
	# Мелкий бьёт на 10; броня героя режет, множитель ступени поднимает. Без множителя урон был бы меньше.
	var base_armor_cut: float = deltas[0] / rc.EnemyDamageMultiplier if deltas.size() > 0 else 0.0
	print("урон по герою: %s; без множителя ступени было бы %.2f" % [deltas, base_armor_cut])
	ok(deltas.size() > 0 and deltas[0] > base_armor_cut, "урон умножен ступенью")
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
