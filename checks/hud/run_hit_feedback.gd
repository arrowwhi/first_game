extends SceneTree
# Шаг 12: полный заход ботом по main.tscn с откликом на попадание. Враги бьются через зоны получения урона
# (TakeHit), чтобы шли цифры и вспышки. Проверки: предел надписей при толпе, после каждой волны надписей,
# вспышек и подписок на врагов нет, тряска от круга и смерти босса, число узлов в начале и после волны 10.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s run_hit_feedback.gd
const SCENE := "res://app/main.tscn"
var failures := 0
var checks := 0
var rc
var fb
var cam
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		failures += 1
		print("FAIL ", m)
func frames(n: int) -> void:
	for i in n: await physics_frame
var keep_hero = null
func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e8:
		keep_hero.Health.SetMaxHealth(1e9)
		keep_hero.Health.Restore()
	return false
func pick_choice(r) -> String:
	for a in r.CurrentChoice:
		if a.Id != "extra_life": return a.Id
	return r.CurrentChoice[0].Id
func _initialize() -> void:
	run.call_deferred()
func alive(sc) -> Array:
	var r := []
	for e in sc.get_node("Enemies").get_children():
		if not e.IsDead: r.append(e)
	return r
func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(pick_choice(rc))
		await frames(1)
func count_fb(kind: String) -> int:
	var n := 0
	for c in fb.get_children():
		if c.is_queued_for_deletion(): continue
		if kind == "label" and c is Label3D: n += 1
		if kind == "fx" and c is CPUParticles3D: n += 1
	return n
func nodes() -> int:
	return int(Performance.get_monitor(Performance.OBJECT_NODE_COUNT))
func subtree(n: Node) -> int:
	var c := 1
	for ch in n.get_children(): c += subtree(ch)
	return c
var max_labels := 0
var max_fx := 0
var max_children := 0
var numbers_seen := 0
func sample() -> void:
	max_labels = maxi(max_labels, count_fb("label"))
	max_fx = maxi(max_fx, count_fb("fx"))
	max_children = maxi(max_children, fb.get_child_count())
func hit_all(sc, hero, frac: float) -> void:
	for e in alive(sc):
		if e.Def.IsBoss: continue
		var hb = e.get_node("HurtboxComponent")
		hb.TakeHit(e.Health.MaxHealth * frac + 0.01, hero.global_position)
func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file(SCENE)
	await frames(5)
	var sc = current_scene
	rc = sc.get_node("Run")
	var hero = sc.get_node("Hero")
	fb = sc.get_node("HudRoot").HitFeedback
	cam = sc.get_node("FollowCamera")
	keep_hero = hero
	hero.Health.SetMaxHealth(1e9)
	hero.Health.Restore()
	ok(fb.TrackedCount >= 1, "отклик подписан на героя: %d" % fb.TrackedCount)
	await finish_choices()
	rc.StartNextWave()
	await frames(3)
	var nodes_start := nodes()
	print("узлов в начале волны 1: ", nodes_start)
	var wave := 1
	while true:
		# Толпа: ждём, пока подойдут, бьём всех по трети здоровья каждые 12 кадров.
		var g := 0
		var tracked_max := 0
		while rc.State == 1 and g < 7200:
			tracked_max = maxi(tracked_max, fb.TrackedCount)
			if rc.CurrentWave == 10:
				break
			if g > 90 and g % 3 == 0:
				hit_all(sc, hero, 0.08)
			await frames(1)
			sample()
			g += 1
		if rc.CurrentWave == 10 and rc.State == 1:
			break
		ok(tracked_max >= 2, "волна %d: отклик подписан на врагов (до %d целей)" % [wave, tracked_max])
		await frames(90)
		ok(count_fb("label") == 0 and count_fb("fx") == 0 and fb.get_child_count() == 0,
			"волна %d: через 1,5 с после конца надписей %d, вспышек %d, узлов %d" % [wave, count_fb("label"), count_fb("fx"), fb.get_child_count()])
		var en: int = sc.get_node("Enemies").get_child_count()
		ok(fb.TrackedCount == 1 + en, "волна %d: подписки — герой и ещё не удалённые тела врагов (%d, тел %d)" % [wave, fb.TrackedCount, en])
		await finish_choices()
		rc.StartNextWave()
		await frames(1)
		wave += 1
	print("== Волна 10, узлов: ", nodes())
	# Герой неуязвим: удары по нему тряски не дают, тряска — только от босса.
	hero.Health.InvulnerableFor(10000.0)
	var boss = null
	for f in 600:
		await frames(1)
		sample()
		for e in alive(sc):
			if e.Def.IsBoss: boss = e
		if boss != null: break
	ok(boss != null, "босс появился")
	var area = null
	for s in boss.StateMachine.get_children():
		if s.get_class() == "Node" and s.has_method("CanStart") and s.get("StrikesPlaced") != null: area = s
	ok(area != null, "у босса есть удар по площади")
	# Ждём срабатывания круга, свиту бьём.
	var struck_trauma := 0.0
	var seen_struck := false
	var g2 := 0
	while g2 < 3600 and not seen_struck:
		await frames(1)
		sample()
		g2 += 1
		if g2 % 12 == 0: hit_all(sc, hero, 0.34)
		var s = area.LastStrike if area != null else null
		if s != null and s.HasStruck:
			seen_struck = true
			struck_trauma = cam.Trauma
	ok(seen_struck, "круг босса сработал (за %.1f с)" % (g2 / 60.0))
	ok(struck_trauma >= 0.4, "тряска при срабатывании круга: %s" % struck_trauma)
	await frames(60)
	cam.StopShake()
	var hb = boss.get_node("HurtboxComponent")
	var guard := 0
	while not boss.IsDead and guard < 100:
		hb.TakeHit(boss.Health.MaxHealth * 0.2 + 0.01, hero.global_position)
		guard += 1
	await frames(1)
	ok(boss.IsDead and cam.Trauma >= 0.75, "смерть босса — сильная тряска: %s" % cam.Trauma)
	# Добиваем остальных (и призванных).
	var g3 := 0
	while rc.State == 1 and g3 < 3600:
		if g3 % 12 == 0: hit_all(sc, hero, 0.5)
		await frames(1)
		sample()
		g3 += 1
	ok(rc.State == 3, "победа: состояние %d" % rc.State)
	await frames(120)
	ok(count_fb("label") == 0 and count_fb("fx") == 0 and fb.get_child_count() == 0,
		"после волны 10: надписей %d, вспышек %d, узлов в отклике %d" % [count_fb("label"), count_fb("fx"), fb.get_child_count()])
	ok(cam.Trauma == 0.0, "тряска погасла")
	await frames(300)
	var en_end: int = sc.get_node("Enemies").get_child_count()
	ok(fb.TrackedCount == 1 and en_end == 0, "через 5 с после победы тел нет (%d), подписка только на героя: %d" % [en_end, fb.TrackedCount])
	var pickups: int = sc.get_node("Pickups").get_child_count()
	var pickup_nodes: int = subtree(sc.get_node("Pickups")) - 1
	var nodes_end := nodes()
	print("узлов без предметов на полу: начало %d, конец %d" % [nodes_start, nodes_end - pickup_nodes])
	ok(nodes_end - pickup_nodes <= nodes_start + 20, "узлов без предметов на полу сравнимо: %d → %d" % [nodes_start, nodes_end - pickup_nodes])
	print("узлов: начало %d, после волны 10 %d; предметов на полу %d" % [nodes_start, nodes_end, pickups])
	ok(max_labels <= 40, "надписей одновременно не больше 40: %d" % max_labels)
	ok(max_fx <= 24, "вспышек одновременно не больше 24: %d" % max_fx)
	ok(max_labels >= 20, "толпа действительно была (надписей до %d)" % max_labels)
	ok(max_children <= 40 + 24 + 24, "узлов в отклике не больше предела: %d" % max_children)
	print("узлы %d → %d (на полу %d)" % [nodes_start, nodes_end, pickups])
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
