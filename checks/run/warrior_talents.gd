extends SceneTree
# Эффекты всех 12 узлов воина (DESIGN.md, 6.7) в настоящем заходе: главная сцена, герой из Session. Бой — в перерыве,
# по неподвижным врагам, которых ставит сценарий: их не удаляет заход, а очки можно тратить в любой момент.
#   данные  — эффект есть у каждого узла воина; до покупки эффекты выключены;
#   Кровь   — вампиризм 2 / 4 / 6 % снятого здоровья (броня, добивание), покупка в перерыве действует сразу; вихрь не
#             лечит; «Пир» только за убийство ударом; +15 / 30 % к лечению; лишнее лечение чинит щит, но не пробитый;
#   Ярость  — прибавка за каждые полные 10 %; −10 / 20 % урона ниже половины; ускорение на 5 с раз в 30 с; верный крит
#             у меча, но не у вихря, и у оружия, надетого потом;
#   Размах  — каждый третий взмах, 50 / 75 / 100 %, счёт сбрасывается за 2 с, прерванный взмах не считается; радиус
#             +20 / 40 %; отброс на 1,8 м только круговым; «Ураган» — каждый второй; круговой лечит и убивает для «Пира»;
#   конец   — профиль прежний, в новом заходе временных рангов нет.
# С ключом window — настоящее окно и снимок кругового удара в CHECKS_TMP/warrior_talents/shots.
# Пробы: app/probes/TalentProbe.cs, features/dev_tools/probes/AbilityProbe.cs.
# Запуск: HOME="$(mktemp -d)" CHECKS_TMP="$(mktemp -d)" godot-mono [--headless] --path . --fixed-fps 60 -s "$PWD/checks/run/warrior_talents.gd" -- [window]
const STEP := 350
const NODES := ["bloodthirst", "feast", "thick_blood", "blood_shield", "anger", "thick_skin", "second_wind", "on_the_edge",
	"circular_strike", "long_arm", "knock_down", "hurricane"]
const MAX_HEALTH := 10
const ARMOR := 14
const ATTACK_SPEED := 16
const CRIT_CHANCE := 17
const MELEE_POWER := 18
const HP := 1000.0

var checks := 0
var failures := 0
var window := false
var dir := ""
var minion: PackedScene
var probe
var session: Node
var router: Node
var sc: Node
var rc: Node
var hero: Node
var ab: Node
var helper: Node
var dummies := []
var crits := []
var sounds := []

func _initialize() -> void:
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func same(got: Variant, want: Variant, msg: String) -> void:
	ok(got == want, "%s: %s%s" % [msg, got, "" if got == want else " (нужно %s)" % [want]])

func near(got: float, want: float, msg: String, eps := 0.01) -> void:
	ok(absf(got - want) <= eps, "%s: %.4f%s" % [msg, got, "" if absf(got - want) <= eps else " (нужно %.4f)" % want])

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

# ---------- Заход ----------

# Новый воин с раскладкой ranks (узел → ранг) в заходе: меч в руках, 1000 здоровья, без критов, применяемая — вихрь.
func enter_run(ranks: Dictionary) -> void:
	session.NewGame("warrior")
	probe.LevelUp(session, 11)
	var refused := []
	for node in ranks:
		for i in ranks[node]:
			if probe.Buy(session, "warrior", node) != "None":
				refused.append(node)
	ok(refused.is_empty() and session.TrySelectRun("level_01", 1), "раскладка %s %s" % [ranks, refused])
	router.GoToRun()
	await frames(6)
	sc = current_scene
	rc = sc.get_node("Run")
	hero = sc.get_node("Hero")
	ab = rc.Abilities
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)
	if ab.TimesTaken("whirlwind") == 0:
		ok(ab.Take("whirlwind"), "вихрь взят")
	else:
		ok(true, "вихрь взят выбором")
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	sc.add_child(helper)
	helper.WatchShots(rc)
	hero.set("_aimDeadZone", 100000.0)
	hero.rotation = Vector3.ZERO
	helper.AddFlat(hero.Stats, CRIT_CHANCE, -10.0)
	hero.Health.SetMaxHealth(HP)
	hero.Health.Restore()
	watch_crits(hero.Weapon)
	dummies = []
	await frames(2)

func watch_crits(weapon: Node) -> void:
	weapon.HitLanded.connect(func(_target, _damage, crit): crits.append(crit))

func set_hp(value: float) -> void:
	hero.Health.Restore()
	hero.Health.TakeDamage(HP - value)

# Враг-мишень на месте: физика выключена, живёт под корнем сцены, а не в Enemies, поэтому заход о нём не знает.
func dummy(pos: Vector3, extra_hp := 5000.0) -> Node3D:
	var e: Node3D = minion.instantiate()
	# Место — до входа в дерево: враг, возникший в центре героя, вытолкнул бы его.
	e.position = hero.global_position + pos
	sc.add_child(e)
	await frames(1)
	e.set_physics_process(false)
	helper.AddFlat(e.Stats, MAX_HEALTH, extra_hp)
	e.Health.Restore()
	dummies.append(e)
	await frames(2)
	return e

func clear_dummies() -> void:
	for e in dummies:
		if is_instance_valid(e):
			e.free()
	dummies = []
	await frames(2)

func lost(e: Node) -> float:
	return e.Health.MaxHealth - e.Health.Current

func give_and_buy(node: String, cost: int) -> void:
	rc.AddTalentExperience(cost * STEP)
	ok(rc.TryBuyTalent(node), "куплен в перерыве: %s, итоговый ранг %d" % [node, probe.EffectRank(rc, node)])

# Один взмах до конца его удара и задержки. Возвращает, начался ли он.
func swing() -> bool:
	var weapon = hero.Weapon
	for i in 120:
		if weapon.TryAttackAt(Vector3(0, 1, -5), Vector3(0, 0, -5)):
			await wait_until(func(): return not weapon.IsBusy, 120)
			await frames(4)
			return true
		await physics_frame
	return false

# Простой дольше reset_time: счёт взмахов с нуля.
func idle() -> void:
	await frames(130)

func spin() -> void:
	# В каком слоте вихрь, зависит от случайного выбора в начале захода.
	var slot := 0 if ab.GetSlotDef(0).Id == "whirlwind" else 1
	await wait_until(func(): return ab.GetCooldownLeft(slot) == 0.0, 400)
	hero.Mana.RestoreFraction(1.0)
	ok(ab.GetSlotDef(slot).Id == "whirlwind" and ab.TryUseSlot(slot), "вихрь применён")
	await frames(20)

func front_hit(damage: float) -> float:
	var before: float = hero.Health.Current
	hero.get_node("HurtboxComponent").TakeHit(damage, hero.global_position + Vector3(0, 0, -2))
	return before - hero.Health.Current

# ---------- Кровь ----------

func check_blood() -> void:
	print("== Кровь: вампиризм")
	await enter_run({"bloodthirst": 1})
	same([probe.EffectState(rc, "bloodthirst"), probe.EffectState(rc, "feast")],
		["LifestealTalentEffect 1", "KillHealTalentEffect 0 выкл"], "взятый в лагере действует, не взятый — нет")
	var e := await dummy(Vector3(0, 0, -1.3))
	for rank in [1, 2, 3]:
		if rank > 1:
			give_and_buy("bloodthirst", 1)
		e.Health.Restore()
		set_hp(500.0)
		await swing()
		ok(lost(e) > 1.0, "удар снял %.2f" % lost(e))
		near(hero.Health.Current - 500.0, lost(e) * 0.02 * rank, "ранг %d: вылечено %d%% снятого" % [rank, 2 * rank])
	var bare := lost(e)
	var armor: float = e.Stats.GetStat(ARMOR)
	helper.AddFlat(e.Stats, ARMOR, 100.0)
	e.Health.Restore()
	set_hp(500.0)
	await swing()
	near(lost(e) / bare, (100.0 + armor) / (200.0 + armor), "броня +100 режет урон", 1e-3)
	near(hero.Health.Current - 500.0, lost(e) * 0.06, "лечит урон после брони")
	e.Health.Restore()
	set_hp(500.0)
	await spin()
	ok(lost(e) > 1.0 and hero.Health.Current == 500.0, "вихрь снял %.2f и не лечит" % lost(e))
	e.Health.Restore()
	e.Health.TakeDamage(e.Health.MaxHealth - 5.0)
	set_hp(500.0)
	await swing()
	ok(e.IsDead, "мишень с 5 здоровья убита")
	near(hero.Health.Current - 500.0, 5.0 * 0.06, "добивание лечит от снятых 5, а не от всего удара")

	print("== Кровь: Пир и Густая кровь")
	give_and_buy("feast", 2)
	await clear_dummies()
	e = await dummy(Vector3(0, 0, -1.3))
	set_hp(500.0)
	await swing()
	near(hero.Health.Current - 500.0, lost(e) * 0.06, "попадание без убийства «Пир» не даёт")
	e.Health.TakeDamage(e.Health.Current - 5.0)
	set_hp(500.0)
	await swing()
	near(hero.Health.Current - 500.0, 40.0 + 0.3, "убийство ударом: 4% запаса и вампиризм")
	await clear_dummies()
	e = await dummy(Vector3(0, 0, -1.3))
	e.Health.TakeDamage(e.Health.Current - 5.0)
	set_hp(500.0)
	await spin()
	ok(e.IsDead and hero.Health.Current == 500.0, "убийство вихрем не лечит")
	await clear_dummies()
	hero.Health.Heal(100.0)
	near(hero.Health.Current, 600.0, "лечение без «Густой крови»")
	for rank in [1, 2]:
		give_and_buy("thick_blood", 1)
		set_hp(500.0)
		hero.Health.Heal(100.0)
		near(hero.Health.Current, 600.0 + 15.0 * rank, "ранг %d: лечение 100 даёт +%d%%" % [rank, 15 * rank])

	print("== Кровь: Кровавый щит")
	var shield = hero.Shield
	var overflow := []
	hero.Health.HealOverflowed.connect(func(amount): overflow.append(amount))
	hero.Health.Restore()
	ok(shield.Raise() and front_hit(20.0) == 0.0, "щит принял удар: %.1f из %.1f" % [shield.Durability, shield.MaxDurability])
	var worn: float = shield.Durability
	hero.Health.Heal(5.0)
	ok(shield.Durability == worn and overflow.size() == 1, "без узла лишнее лечение щит не чинит")
	give_and_buy("blood_shield", 3)
	hero.Health.Heal(5.0)
	near(shield.Durability - worn, 6.5, "при полном здоровье: 5 × 1,3 в прочность поднятого щита")
	worn = shield.Durability
	hero.Health.TakeDamage(3.0)
	hero.Health.Heal(5.0)
	ok(hero.Health.Current == HP, "недостающие 3 — в здоровье")
	near(shield.Durability - worn, 3.5, "остальное — в щит")
	hero.Health.Heal(10000.0)
	ok(shield.Durability == shield.MaxDurability, "не выше максимума")
	front_hit(shield.Durability + 1.0)
	hero.Health.Restore()
	hero.Health.Heal(50.0)
	ok(shield.IsBroken and shield.Durability == 0.0, "пробитый щит не чинится")
	await wait_until(func(): return not shield.IsBroken, 300)

# ---------- Ярость ----------

func check_rage() -> void:
	print("== Ярость: Злость")
	await enter_run({"anger": 1})
	var power: float = hero.Stats.GetStat(MELEE_POWER)
	for rank in [1, 2, 3]:
		if rank > 1:
			give_and_buy("anger", 1)
		var got := []
		for hp in [1000.0, 901.0, 900.0, 650.0, 100.0]:
			set_hp(hp)
			got.append(roundi((hero.Stats.GetStat(MELEE_POWER) - power) * 100.0))
		same(got, [0, 0, rank, 3 * rank, 9 * rank],
			"ранг %d, здоровье 1000 / 901 / 900 / 650 / 100: прибавка в %%" % rank)
	hero.Health.Restore()
	near(hero.Stats.GetStat(MELEE_POWER), power, "вылечился — прибавки нет", 1e-5)
	var e := await dummy(Vector3(0, 0, -1.3))
	await swing()
	var full := lost(e)
	e.Health.Restore()
	set_hp(500.0)
	await swing()
	near(lost(e) / full, (1.0 + power + 0.15) / (1.0 + power), "удар на половине здоровья сильнее на 15% силы", 1e-3)

	print("== Ярость: Толстая кожа")
	hero.Health.SetMaxHealth(HP)
	set_hp(400.0)
	near(front_hit(100.0), 100.0, "без узла урон полный")
	for rank in [1, 2]:
		give_and_buy("thick_skin", 1)
		set_hp(500.0)
		near(front_hit(100.0), 100.0, "ранг %d: ровно на 50%% урон полный" % rank)
		set_hp(499.0)
		near(front_hit(100.0), 100.0 - 10.0 * rank, "ранг %d: ниже 50%%" % rank)
	set_hp(400.0)
	hero.Shield.Raise()
	var durability: float = hero.Shield.Durability
	near(front_hit(10.0), 0.0, "щит принял удар")
	near(durability - hero.Shield.Durability, 10.0, "и потратил прочность на весь урон")
	hero.Shield.Lower()

	print("== Ярость: Второе дыхание")
	hero.Health.Restore()
	var speed: float = hero.Stats.GetStat(ATTACK_SPEED)
	give_and_buy("second_wind", 2)
	set_hp(300.0)
	near(hero.Stats.GetStat(ATTACK_SPEED), speed, "ровно на 30% не срабатывает", 1e-5)
	hero.Health.TakeDamage(1.0)
	var start := Engine.get_physics_frames()
	near(hero.Stats.GetStat(ATTACK_SPEED), speed * 1.25, "ниже 30%: скорость атаки +25%", 1e-4)
	near(hero.Weapon.AttackSpeed, speed * 1.25, "и у меча", 1e-4)
	await wait_until(func(): return is_equal_approx(hero.Stats.GetStat(ATTACK_SPEED), speed), 400)
	near(Engine.get_physics_frames() - start, 300, "длится 5 с, кадров", 2)
	set_hp(200.0)
	near(hero.Stats.GetStat(ATTACK_SPEED), speed, "второе падение до 30 с не срабатывает", 1e-5)
	await frames(1380)
	set_hp(200.0)
	near(hero.Stats.GetStat(ATTACK_SPEED), speed, "на 28-й секунде (кадр %d от срабатывания) падение не срабатывает" % (Engine.get_physics_frames() - start), 1e-5)
	ok(Engine.get_physics_frames() - start < 1790, "контроль: 30 с ещё не прошли")
	await frames(140)
	near(hero.Stats.GetStat(ATTACK_SPEED), speed, "перезарядка кончилась, но герой не падал ниже порога заново", 1e-5)
	set_hp(200.0)
	near(hero.Stats.GetStat(ATTACK_SPEED), speed * 1.25, "после 30 с падение снова срабатывает", 1e-4)

	print("== Ярость: На краю")
	crits = []
	set_hp(340.0)
	await swing()
	give_and_buy("on_the_edge", 3)
	await swing()
	set_hp(351.0)
	await swing()
	same(crits, [false, true, false], "крит: до покупки, на 34%, на 35,1%")
	e.Health.Restore()
	set_hp(1000.0)
	await spin()
	var calm := lost(e)
	e.Health.Restore()
	set_hp(340.0)
	await spin()
	near(lost(e) / calm, (1.0 + power + 0.18) / (1.0 + power), "вихрь на краю: только «Злость», без крита", 1e-3)
	hero.SetWeaponInSlot(0, load("res://data/weapons/axe.tres"))
	await frames(2)
	crits = []
	watch_crits(hero.Weapon)
	await swing()
	same([hero.Weapon.Def.Id, crits], ["axe", [true]], "оружие, надетое на краю, тоже бьёт критом")
	await clear_dummies()

# ---------- Размах ----------

# Урон задней мишени по взмахам: её достаёт только круговой удар.
func back_damage(back: Node, count: int) -> Array:
	var out := []
	for i in count:
		var before := lost(back)
		await swing()
		out.append(lost(back) - before)
	return out

func check_sweep() -> void:
	print("== Размах: Круговой удар")
	await enter_run({"circular_strike": 1, "bloodthirst": 1})
	var front := await dummy(Vector3(0, 0, -1.3))
	var back := await dummy(Vector3(0, 0, 2.0))
	await dummy(Vector3(4.2, 0, 0))
	await swing()
	var hit := lost(front)
	ok(hit > 1.0 and lost(back) == 0.0, "обычный взмах: впереди %.2f, сзади 0" % hit)
	await idle()
	for rank in [1, 2, 3]:
		if rank > 1:
			give_and_buy("circular_strike", 1)
		await idle()
		var share: float = [0.5, 0.75, 1.0][rank - 1]
		front.Health.Restore()
		var got := (await back_damage(back, 6)).map(func(d): return snappedf(d / hit, 0.01))
		same(got, [0.0, 0.0, share, 0.0, 0.0, share], "ранг %d: доля урона оружия сзади по взмахам" % rank)
		near(lost(front) / hit, 6.0 + 2.0 * share, "ранг %d: спереди — взмах и круговой вместе" % rank)
	near(helper.LastStrikeRadius, 2.5, "радиус")
	ok(lost(dummies[2]) == 0.0, "мишень в 4,2 м не задета")
	ok(sounds.has(&"ability_cast"), "круговой удар слышен")
	await idle()
	await swing()
	await swing()
	same(probe.SwingCount(rc), 2, "счёт")
	await frames(60)
	same(probe.SwingCount(rc), 2, "секунда простоя счёт держит")
	await idle()
	same(probe.SwingCount(rc), 0, "2 с без атаки — счёт с нуля")
	await wait_until(func(): return hero.Weapon.TryAttackAt(Vector3.ZERO, Vector3.ZERO), 60)
	hero.Weapon.Cancel()
	same(probe.SwingCount(rc), 0, "прерванный до удара взмах не считается")

	print("== Размах: вампиризм кругового удара")
	await idle()
	await swing()
	await swing()
	front.Health.Restore()
	back.Health.Restore()
	set_hp(500.0)
	await swing()
	near(hero.Health.Current - 500.0, (lost(front) + lost(back)) * 0.02, "лечит и взмах, и круговой по обоим")
	give_and_buy("feast", 2)
	await swing()
	await swing()
	back.Health.TakeDamage(back.Health.Current - 5.0)
	front.Health.Restore()
	set_hp(500.0)
	await swing()
	ok(back.IsDead, "круговой убил заднего")
	near(hero.Health.Current - 500.0, 40.0 + (lost(front) + 5.0) * 0.02, "и это убийство кормит «Пир»")

	print("== Размах: Длинная рука, Сбить с ног, Ураган")
	await clear_dummies()
	await idle()
	front = await dummy(Vector3(0, 0, -1.3))
	back = await dummy(Vector3(0, 0, 2.0))
	for rank in [1, 2]:
		give_and_buy("long_arm", 1)
		await idle()
		await back_damage(back, 3)
		near(helper.LastStrikeRadius, 2.5 + 0.5 * rank, "ранг %d: радиус" % rank)
	ok(back.global_position.distance_to(hero.global_position + Vector3(0, 0, 2.0)) < 0.05, "без «Сбить с ног» мишень на месте")
	give_and_buy("knock_down", 2)
	await idle()
	var at_front := front.global_position
	var at_back := back.global_position
	await swing()
	await swing()
	ok(front.global_position.distance_to(at_front) < 0.05, "обычный взмах не отбрасывает")
	await swing()
	await frames(10)
	near(at_back.distance_to(back.global_position), 1.8, "круговой отбросил заднего, м", 0.2)
	near(at_front.distance_to(front.global_position), 1.8, "и переднего, м", 0.2)
	ok(back.global_position.z > at_back.z and front.global_position.z < at_front.z, "оба — от героя")
	await clear_dummies()
	give_and_buy("hurricane", 3)
	back = await dummy(Vector3(0, 0, 2.0))
	await idle()
	var pattern := []
	for i in 4:
		var before := lost(back)
		await swing()
		pattern.append(lost(back) > before)
		await clear_dummies()
		back = await dummy(Vector3(0, 0, 2.0))
	same(pattern, [false, true, false, true], "«Ураган»: круговой — каждый второй взмах")
	await shot_strike()
	await clear_dummies()

func shot_strike() -> void:
	if not window:
		return
	await idle()
	await swing()
	await wait_until(func(): return hero.Weapon.TryAttackAt(Vector3.ZERO, Vector3.ZERO), 60)
	await wait_until(func(): return not sc.find_children("CircularStrike*", "", true, false).is_empty(), 60)
	await frames(3)
	RenderingServer.force_draw()
	root.get_texture().get_image().save_png(dir + "/shots/circular_strike.png")
	print("  снимок ", dir + "/shots/circular_strike.png")

# ---------- Сценарий ----------

func run() -> void:
	window = OS.get_cmdline_user_args().has("window")
	dir = OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join("warrior_talents")
	DirAccess.make_dir_recursive_absolute(dir + "/shots")
	if window:
		DisplayServer.window_set_size(Vector2i(1152, 648))
	else:
		root.size = Vector2i(1152, 648)
	minion = load("res://features/enemies/skeleton_minion/skeleton_minion.tscn")
	probe = load("res://app/probes/TalentProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"
	root.get_node("Sound").Played.connect(func(id): sounds.append(id))

	print("== Данные")
	same(probe.NodesWithoutEffect(session, "warrior"), "", "воин: узлы без эффекта")
	await enter_run({})
	var states := NODES.map(func(node): return probe.EffectState(rc, node))
	ok(states.all(func(state): return state.ends_with(" 0 выкл")), "раскладка пустая: 12 эффектов есть, все выключены %s" % [states])

	await check_blood()
	var profile: String = probe.DescribeCurrent(session)
	same(profile, "free=10 branch= bloodthirst=1", "заход профиля не тронул")
	await check_rage()
	await check_sweep()

	print("== Новый заход")
	router.GoToRun()
	await frames(6)
	rc = current_scene.get_node("Run")
	hero = current_scene.get_node("Hero")
	same([probe.EffectState(rc, "circular_strike"), probe.EffectState(rc, "hurricane"), probe.EffectState(rc, "feast")],
		["CircularStrikeTalentEffect 1", "NodeValueTalentEffect 0 выкл", "KillHealTalentEffect 0 выкл"], "остались постоянные ранги")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
