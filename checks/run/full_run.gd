extends SceneTree
# Полный заход главной сцены после сборки шага 7: состав волн, элита на волне 5, босс на волне 10 с полоской,
# исполнение призыва (подсветка, лимит, призванные идут к герою), победа только после босса и призванных,
# добыча босса есть, с призванных нет. Бот читерский: герой неуязвим, враги волн 1–9 убиваются уроном из скрипта.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s run/full_run.gd
const SCENE := "res://app/main.tscn"
const EXPECT := {
	1: {"skeleton_minion": 4},
	2: {"skeleton_minion": 7},
	3: {"skeleton_minion": 7, "skeleton_archer": 2},
	4: {"skeleton_minion": 8, "skeleton_warrior": 1, "skeleton_archer": 2},
	5: {"skeleton_minion": 7, "elite_warrior": 1, "skeleton_archer": 2},
	6: {"skeleton_minion": 8, "skeleton_warrior": 2, "skeleton_mage": 2, "skeleton_archer": 2},
	7: {"skeleton_minion": 9, "skeleton_warrior": 2, "skeleton_archer": 2, "skeleton_mage": 2},
	8: {"skeleton_minion": 10, "skeleton_warrior": 2, "skeleton_archer": 3, "skeleton_mage": 3},
	9: {"skeleton_minion": 10, "elite_warrior": 1, "skeleton_warrior": 2, "skeleton_archer": 3, "skeleton_mage": 3},
	10: {"skeleton_minion": 4, "skeleton_boss": 1},
}
var failures := 0
var checks := 0
var rc: Node
var spawner: Node
var scene: Node
var hero: Node
# Появившиеся на текущей волне: Id → число (без призванных), и призванные отдельно.
var spawned := {}
var summoned_list := []
var wave_enemies := []
var warned := []
var died_ids := []
var first_seen := {}
var won_count := 0
func on_won() -> void:
	won_count += 1
func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond: print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)
func frames(n: int) -> void:
	for i in n: await physics_frame
func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call(): return true
		await physics_frame
	return cond.call()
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
func on_spawned(enemy) -> void:
	var id: String = enemy.Def.Id
	if spawner.IsSummoned(enemy):
		summoned_list.append(enemy)
		first_seen[enemy] = enemy.global_position
	else:
		spawned[id] = spawned.get(id, 0) + 1
		wave_enemies.append(enemy)
func on_warned(pos: Vector3) -> void:
	warned.append(pos)
func on_died(id: String, _pos: Vector3) -> void:
	died_ids.append(id)
func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(pick_choice(rc))
		await frames(1)
func alive(list: Array) -> Array:
	var r := []
	for e in list:
		if is_instance_valid(e) and not e.IsDead: r.append(e)
	return r
func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file(SCENE)
	await frames(5)
	scene = current_scene
	rc = scene.get_node("Run")
	spawner = rc.get_node("WaveSpawner")
	hero = scene.get_node("Hero")
	var hud: Node = scene.get_node("HudRoot")
	var bar: Control = hud.get_node("%BossHealthBar")
	var pickups: Node = scene.get_node("Pickups")
	hero.Health.SetMaxHealth(1000000.0)
	keep_hero = hero
	hero.Health.Restore()
	rc.connect("EnemySpawned", on_spawned)
	spawner.connect("SpawnWarned", on_warned)
	rc.connect("EnemyDied", on_died)
	rc.connect("RunWon", on_won)
	ok(rc.State == 2 and rc.CurrentWave == 0 and rc.IsChoosingAbility, "старт: перерыв перед волной 1 с выбором")
	await finish_choices()
	rc.StartNextWave()
	ok(spawner.MaxAliveSummoned == 6, "лимит призванных из LevelDef: %d" % spawner.MaxAliveSummoned)
	ok(not bar.visible, "полоски босса до волны 10 нет")
	for wave in range(1, 11):
		ok(rc.State == 1 and rc.CurrentWave == wave, "волна %d идёт" % wave)
		spawned = {}
		wave_enemies = []
		if wave < 10:
			var guard := 0
			while rc.State == 1 and guard < 60 * 90:
				for e in alive(wave_enemies):
					e.Health.TakeDamage(1000000.0)
				if wave != 5 and wave != 9:
					ok(not bar.visible, "  полоска босса скрыта") if guard == 0 else null
				await physics_frame
				guard += 1
			ok(spawned == EXPECT[wave], "  волна %d: состав %s" % [wave, spawned])
			ok(rc.State == 2, "  волна %d пройдена за %.1f с" % [wave, guard / 60.0])
			await frames(2)
			await finish_choices()
			rc.StartNextWave()
			await frames(1)
		else:
			await boss_wave(hud, bar, pickups)
	await frames(120)
	ok(won_count == 1, "RunWon пришёл ровно один раз (%d)" % won_count)
	ok(rc.State == 3, "после волны 10 State == Won")
	ok(hud.get_node("%OutcomePanel").visible and hud.get_node("%VictoryTitle").visible, "панель «Победа»")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)

func boss_wave(hud: Node, bar: Control, pickups: Node) -> void:
	print("== Волна 10, босс")
	var boss = null
	var ok_boss := await wait_until(func():
		for e in wave_enemies:
			if is_instance_valid(e) and e.Def.IsBoss: return true
		return false, 60 * 15)
	for e in wave_enemies:
		if is_instance_valid(e) and e.Def.IsBoss: boss = e
	ok(ok_boss and boss != null, "босс появился")
	await frames(1)
	ok(bar.visible and bar.ShownName == "Король-некромант", "полоска босса видна, имя «%s»" % bar.ShownName)
	ok(is_equal_approx(bar.ShownHealth, boss.Health.MaxHealth), "полоска полная: %.0f" % bar.ShownHealth)
	# Сопровождение убиваем сразу, босса бьём понемногу, призванных копим до лимита.
	var max_alive_summoned := 0
	var summon_state = boss.StateMachine.get_node("Summon")
	var warned_before_first := -1
	var shown_prev: float = bar.ShownHealth
	var bar_dropped := 0
	var t := 0
	# Фаза 1: 60 с — копим призванных, босса держим выше половины (ярость позже).
	var seen_requests := 0
	var markers_seen := []
	while t < 60 * 60:
		for e in alive(wave_enemies):
			if not e.Def.IsBoss: e.Health.TakeDamage(1000000.0)
		if t % 120 == 60 and boss.Health.Current > boss.Health.MaxHealth * 0.6:
			boss.Health.TakeDamage(40.0)
		if summon_state.SummonsRequested > seen_requests:
			seen_requests = summon_state.SummonsRequested
			var before_alive := alive(summoned_list).size()
			await frames(2)
			t += 2
			var near := 0
			for m in spawner.get_children():
				if String(m.name).begins_with("SpawnMarker") and (m.global_position - boss.global_position).length() < 4.5:
					near += 1
			markers_seen.append([seen_requests, before_alive, near])
		max_alive_summoned = max(max_alive_summoned, alive(summoned_list).size() + 0)
		max_alive_summoned = max(max_alive_summoned, spawner.SummonedReserved)
		await physics_frame
		t += 1
		if bar.ShownHealth < shown_prev - 0.01:
			bar_dropped += 1
			shown_prev = bar.ShownHealth
	ok(bar_dropped > 0 and bar.ShownHealth < boss.Health.MaxHealth, "полоска убывает вместе со здоровьем: %.0f (изменений %d)" % [bar.ShownHealth, bar_dropped])
	ok(is_equal_approx(bar.ShownHealth, boss.Health.Current), "полоска = здоровье босса (%.0f)" % boss.Health.Current)
	var requests: int = summon_state.SummonsRequested
	ok(requests >= 3, "босс просил призыв %d раз (третья — при полном лимите)" % requests)
	ok(summoned_list.size() > 0, "призванные появились: %d" % summoned_list.size())
	ok(max_alive_summoned <= 6, "лимит держится: живых и ждущих призванных не больше %d" % max_alive_summoned)
	ok(summoned_list.size() <= 6, "создано не больше лимита, пока никого не убивали: %d" % summoned_list.size())
	# Маркеры: при каждой просьбе подсвечено столько мест, сколько позволяет лимит (6 − уже живых, не больше 3).
	var markers_ok := markers_seen.size() == requests
	for m in markers_seen:
		if m[2] != min(3, 6 - m[1]): markers_ok = false
	ok(markers_ok and markers_seen.size() >= 3, "маркеры у кольца по каждой просьбе [просьба, живых до, маркеров]: %s" % [markers_seen])
	# Призванный идёт к герою, если он гонится за героем или бьёт его (Chase, MeleeAttack, HitStun) и либо подошёл
	# на 0,5 м ближе места появления, либо уже стоит у героя — в первом или втором ряду толпы. Кольцо призыва
	# (радиус 3 м) лежит вокруг босса, а босс стоит у героя, поэтому призванный может появиться прямо во втором ряду
	# (2,5–3 м) и подойти ближе ему не дают соседи. Порог «у героя» — дальность удара скелета (1,4 м) и два диаметра
	# тела (по 1 м) с запасом: 3,5 м. Прежний порог 2,5 м лежал на втором ряду, и примерно раз на 15 прогонов
	# один призванный оставался за ним («5 из 6»).
	var moved := 0
	var details := []
	for e in alive(summoned_list):
		var d0: float = (first_seen[e] - hero.global_position).length()
		var d1: float = (e.global_position - hero.global_position).length()
		var st: String = e.StateMachine.Current.name
		var engaged: bool = st in ["Chase", "MeleeAttack", "HitStun"]
		if engaged and (d1 < d0 - 0.5 or d1 < 3.5): moved += 1
		details.append("%s %.2f→%.2f %s" % [e.name, d0, d1, st])
	ok(moved == alive(summoned_list).size() and moved > 0, "призванные идут к герою: %d из %d (появился → сейчас, м; состояние: %s)" % [moved, alive(summoned_list).size(), details])
	ok(rc.EnemiesTotal == 5 + summoned_list.size(), "призванные входят в волну: всего %d" % rc.EnemiesTotal)
	# Убиваем босса при живых призванных: волна не кончается.
	var died_before := died_ids.size()
	var pick_before := pickups.get_child_count()
	boss.Health.TakeDamage(1000000.0)
	await frames(3)
	ok(not bar.visible, "полоска скрыта после смерти босса")
	ok(died_ids.slice(died_before).has("skeleton_boss"), "смерть босса передана добыче (EnemyDied skeleton_boss)")
	ok(pickups.get_child_count() > pick_before, "с босса упала добыча: %d → %d" % [pick_before, pickups.get_child_count()])
	var has_item := false
	for p in pickups.get_children():
		if String(p.name).to_lower().contains("item"): has_item = true
	ok(has_item, "среди добычи босса есть предмет")
	var alive_s := alive(summoned_list)
	ok(alive_s.size() > 0 and rc.State == 1 and won_count == 0, "босс мёртв, призванные живы (%d) — волна идёт, RunWon нет" % alive_s.size())
	# Призванные умирают: добычи и EnemyDied нет.
	await frames(10)
	var pick_mid := pickups.get_child_count()
	died_before = died_ids.size()
	for e in alive_s:
		e.Health.TakeDamage(1000000.0)
	await frames(5)
	ok(died_ids.size() == died_before, "о призванных EnemyDied не приходит (%d)" % (died_ids.size() - died_before))
	ok(pickups.get_child_count() <= pick_mid, "с призванных добычи нет: %d → %d" % [pick_mid, pickups.get_child_count()])
	await wait_until(func(): return rc.State != 1, 60 * 5)
	ok(rc.State == 3, "победа после смерти босса и призванных")
