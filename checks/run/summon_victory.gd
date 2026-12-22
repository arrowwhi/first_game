extends SceneTree
# Ревью PR #60, пункт A: босс просит призыв и сразу умирает (вызов ещё отложен до конца кадра, маркеров нет).
# Ожидаем: победы нет, пока призванные не появились и не убиты; RunWon ровно один раз; после победы призванных
# и маркеров нет. Предупреждения в журнале проверяются grep снаружи.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s summon_victory.gd
const SCENE := "res://app/main.tscn"
var failures := 0
var checks := 0
var won := 0
var spawned_summoned := 0
var rc
var sp
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		failures += 1
		print("FAIL ", m)
func frames(n: int) -> void:
	for i in n: await physics_frame
# Шаг 8 этап 2: способность «Запас здоровья» пересчитывает максимум здоровья героя, а «Дополнительная жизнь»
# перехватывает смерть. Бот держит героя бессмертным каждый кадр и не берёт дополнительную жизнь.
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
func on_won() -> void:
	won += 1
func on_spawned(e) -> void:
	if sp.IsSummoned(e): spawned_summoned += 1
func alive(sc) -> Array:
	var r := []
	for e in sc.get_node("Enemies").get_children():
		if not e.IsDead: r.append(e)
	return r
func markers() -> int:
	var n := 0
	for m in sp.get_children():
		if String(m.name).begins_with("SpawnMarker") and not m.is_queued_for_deletion(): n += 1
	return n
func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(pick_choice(rc))
		await frames(1)
func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file(SCENE)
	await frames(5)
	var sc = current_scene
	rc = sc.get_node("Run")
	sp = rc.get_node("WaveSpawner")
	var hero = sc.get_node("Hero")
	hero.Health.SetMaxHealth(1e9)
	keep_hero = hero
	hero.Health.Restore()
	rc.connect("RunWon", on_won)
	rc.connect("EnemySpawned", on_spawned)
	await finish_choices()
	rc.StartNextWave()
	while rc.CurrentWave < 10:
		var g := 0
		while rc.State == 1 and g < 3600:
			for e in alive(sc): e.Health.TakeDamage(1e9)
			await frames(1)
			g += 1
		await frames(2)
		await finish_choices()
		rc.StartNextWave()
		await frames(1)
	print("== Волна 10")
	var boss = null
	for f in 600:
		await frames(1)
		for e in alive(sc):
			if e.Def.IsBoss: boss = e
			else: e.Health.TakeDamage(1e9)
		if boss != null and sp.PendingCount == 0 and alive(sc).size() == 1: break
	ok(boss != null and alive(sc).size() == 1 and sp.SummonedReserved == 0, "босс один, сопровождение убито, призывов ещё нет")
	# Случай 1: просьба и смерть в одном кадре — вызов показа отложен до конца кадра.
	boss.RequestSummon(boss.Def.SummonScene, 3, boss.global_position, 3.0)
	boss.Health.TakeDamage(1e9)
	ok(sp.PendingSummons == 3, "после просьбы ждут 3 призыва (отложены): %d" % sp.PendingSummons)
	ok(rc.State == 1 and won == 0, "босс мёртв, призыв отложен: волна идёт, RunWon нет")
	await frames(2)
	ok(markers() == 3 and rc.State == 1 and won == 0, "маркеры призыва стоят (%d), победы нет" % markers())
	var waited := 0
	while spawned_summoned < 3 and waited < 180:
		await frames(1)
		waited += 1
		if rc.State != 1: break
	ok(spawned_summoned == 3 and rc.State == 1 and won == 0, "призванные появились (%d) через %.2f с, волна идёт" % [spawned_summoned, waited / 60.0])
	ok(rc.EnemiesRemaining == 3 and markers() == 0, "осталось %d, маркеров %d" % [rc.EnemiesRemaining, markers()])
	var s := alive(sc)
	for i in range(s.size() - 1): s[i].Health.TakeDamage(1e9)
	await frames(2)
	ok(rc.State == 1 and won == 0, "убиты не все призванные — победы нет")
	alive(sc)[0].Health.TakeDamage(1e9)
	await frames(2)
	ok(rc.State == 3 and won == 1, "последний призванный убит — победа, RunWon %d" % won)
	# Случай 2: после победы ничего не появляется.
	var count_before: int = sc.get_node("Enemies").get_child_count()
	await frames(300)
	ok(won == 1, "RunWon ровно один раз за 5 с (%d)" % won)
	ok(markers() == 0 and sp.PendingSummons == 0, "после победы маркеров и ждущих призывов нет")
	var new_alive := alive(sc).size()
	ok(new_alive == 0 and spawned_summoned == 3, "после победы призванные не появились (живых %d, всего призвано %d)" % [new_alive, spawned_summoned])
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
