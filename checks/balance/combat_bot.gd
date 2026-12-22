extends SceneTree

# Бот-замерщик боя (шаг 11, проход по балансу). Проходит один заход main.tscn на выбранной ступени с набором
# экипировки из checks/balance/kits.json и меряет числа, а не «победил или нет».
#
# Герой бессмертен: здоровье держится около 9e5 из 1e6 (у float шаг 0,06 — удар меняет здоровье, и зона урона его
# засчитывает; при 1e9 шаг 64 и удары терялись бы), а настоящий запас считает сценарий («виртуальное здоровье»):
# полученный урон (после брони и щита, сигнал HurtboxComponent.HitResolved) вычитается из максимума здоровья героя
# по его характеристикам; ушло в ноль — +1 «смерть», запас снова полный (как воскрешение). Лечение способностями
# (Healed во время волны) прибавляется, между волнами +30% максимума (IntermissionHealFraction уровня), как в игре.
# Подбор на арене выключен (узел Pickups не обрабатывается): зелья и усиления не подбираются, их число пишется.
# Второй счёт (deaths_potions) — то же виртуальное здоровье, но каждое выпавшее зелье здоровья засчитано сразу при
# выпадении (+HealthPotionFraction максимума): верхняя оценка пользы зелий, первый счёт — нижняя.
#
# Стили: stand — идёт к ближайшему врагу и бьёт (лук и посох — ближайшего видимого: колонны перекрывают снаряды);
# с мечом поднимает щит, когда враг ближнего боя рядом в замахе
# или рывке (MeleeAttackState, DashState) и меч не в замахе. kite — держит дистанцию 6–11 м, отходит от ближних.
# Застревание: если 8 с нет урона по врагам и убийств, бот 3 с идёт прямо к ближайшему врагу и бьёт его.
# Волна дольше 240 с — оставшиеся враги добиваются и пишутся в timeout_left (тайм-аут — признак сбоя бота).
# Способности: случайный выбор из предложенных (зерно --seed). Применяемые: огненный шар — враг ближе 15 м,
# ледяная волна — ближе 6 м, вихрь — ближе 3 м, лечение — запас ниже 60%.
#
# ВАЖНО: Godot запускается с подменённым HOME (свой каталог на процесс). Тогда user:// (сохранение и settings.cfg
# игрока в ~/Library/Application Support/Godot/app_userdata/First Game/) не читается и не пишется: иначе Session
# при старте загрузит профиль игрока. Набор всё равно ставится поверх через Session.NewGame, но так надёжнее.
# Запуск из корня (после dotnet build Game.csproj):
#   HOME=/tmp/balance_home_1 godot-mono --headless --path . --fixed-fps 60 -s res://checks/balance/combat_bot.gd -- \
#     --kit=sword_start --style=stand --tier=1 --seed=1 --out=/путь/result.json [--save=/путь/tmp_save.json]
# С ключом --check это сценарий раннера checks/run.sh: заход доходит до победы, волны не упираются в предел времени.
# Пачка прогонов — checks/balance/run_grid.sh. Результат — одна строка JSON в файле --out (дописывается).

const SCENE := "res://app/main.tscn"
const KITS := "res://checks/balance/kits.json"
const WAVE_TIME_LIMIT := 240.0
const MELEE_REACH := 2.1
const KITE_MIN := 6.0
const KITE_MAX := 11.0

var kit := "sword_start"
var style := "stand"
var tier := 1
var seed_value := 1
var out_path := ""
var save_path := ""
# --check: сценарий раннера checks/run.sh (один заход, PASS/FAIL и строка ИТОГ).
var check_mode := false

var rng := RandomNumberGenerator.new()
var scene: Node
var rc: Node
var hero: Node
var ab: Node
var enemies_root: Node
var pickups_root: Node
var nav_map: RID
var weapon_kind := "melee"

# Виртуальное здоровье.
var v_hp := 0.0
var v_max := 0.0
var deaths := 0
var first_death_wave := 0
var v_hp2 := 0.0
var deaths2 := 0
var first_death_wave2 := 0
var potion_fraction := 0.25
var heal_total := 0.0

# Счётчики текущей волны.
var wave_no := 0
var wave_frames := 0
var w_pre := 0.0
var w_post := 0.0
var w_hero_dmg := 0.0
# Урон по герою (после щита) по источнику за весь заход.
var dmg_by_source := {}
# Убитые по волне появления: смерть последнего врага приходит уже после WaveCleared.
var killed_hp_by_wave := {}
var kills_by_wave := {}
var w_deaths := 0
var w_heal := 0.0
var waves: Array = []
var potions_seen := {}
var potions_total := 0
var taken: Array = []
var timeouts := 0

# Управление.
var target: Node3D = null
var path: PackedVector3Array = PackedVector3Array()
var path_age := 0
var blocking := false
# Застревание: нет урона по врагам 8 с — 3 с идти прямо к ближайшему (стрелок за колонной, враг в углу).
var frames_since_progress := 0
var force_approach_frames := 0
var unstuck_count := 0
var timeout_left: Array = []
var started_msec := 0

class Driver extends Node:
	var bot
	func _physics_process(_delta: float) -> void:
		bot.drive()

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		var kv: PackedStringArray = a.trim_prefix("--").split("=", true, 1)
		if kv.size() < 2:
			continue
		match kv[0]:
			"kit": kit = kv[1]
			"style": style = kv[1]
			"tier": tier = int(kv[1])
			"seed": seed_value = int(kv[1])
			"out": out_path = kv[1]
			"save": save_path = kv[1]
	check_mode = OS.get_cmdline_user_args().has("--check")
	if kit.begins_with("bow"):
		weapon_kind = "bow"
	elif kit.begins_with("staff"):
		weapon_kind = "staff"
	rng.seed = seed_value * 7919 + tier
	run.call_deferred()

func _physics_process(_delta: float) -> bool:
	# Бессмертие: максимум 1e6, текущее около 9e5, чтобы лечение (Heal) проходило и было видно в сигнале Healed.
	if hero != null and is_instance_valid(hero) and not hero.IsDead:
		var h = hero.Health
		if h.MaxHealth < 1e5:
			h.SetMaxHealth(1e6)
		if (h.Current > 9.5e5 or h.Current < 5e5) and not h.IsInvulnerable:
			h.Restore()
			h.TakeDamage(1e5)
	return false

func real_max() -> float:
	return hero.Stats.GetStat(10)  # StatId.MaxHealth

func run() -> void:
	started_msec = Time.get_ticks_msec()
	var session = root.get_node("Session")
	if save_path == "":
		var tmp := OS.get_environment("CHECKS_TMP")
		save_path = (tmp if tmp != "" else OS.get_cache_dir()).path_join("balance_bot_save.json")
	session.SavePath = save_path
	var setup = load("res://app/probes/BalanceKitProbe.cs").new()
	if not setup.Apply(session, ProjectSettings.globalize_path(KITS), kit, tier):
		push_error("набор не применился: " + setup.Error)
		quit(2)
		return
	print("набор ", kit, ": ", setup.Describe(session))

	var inst: Node = load(SCENE).instantiate()
	inst.get_node("Run").set("_abilitySeed", seed_value)
	inst.set("_lootSeed", seed_value)
	root.add_child(inst)
	current_scene = inst
	await physics_frame
	await physics_frame
	scene = inst
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	ab = rc.Abilities
	enemies_root = scene.get_node("Enemies")
	pickups_root = scene.get_node("Pickups")
	pickups_root.process_mode = Node.PROCESS_MODE_DISABLED
	nav_map = hero.get_world_3d().navigation_map

	var driver := Driver.new()
	driver.bot = self
	hero.add_child(driver)

	hero.get_node("HurtboxComponent").HitResolved.connect(_on_hit)
	hero.Health.Healed.connect(_on_healed)
	hero.DamageDealt.connect(_on_dealt)
	rc.EnemySpawned.connect(_on_spawned)
	rc.WaveCleared.connect(_on_wave_cleared)

	v_max = real_max()
	v_hp = v_max
	v_hp2 = v_max
	potion_fraction = load("res://data/loot/pickup_rules.tres").HealthPotionFraction
	pickups_root.child_entered_tree.connect(_on_pickup)
	print("ступень ", rc.Tier, ", здоровье ", v_max, ", броня ", hero.Stats.GetStat(14), ", урон оружия ", hero.Weapon.Damage)

	await choose_all()
	rc.StartNextWave()
	wave_no = 1
	while rc.State != 3:
		await physics_frame
		if rc.State == 1:
			wave_frames += 1
			if wave_frames > WAVE_TIME_LIMIT * 60:
				timeouts += 1
				for e in alive():
					timeout_left.append("в%d:%s@%.0fм" % [rc.CurrentWave, e.Def.Id, flat(e.global_position - hero.global_position).length()])
				for e in alive():
					e.Health.TakeDamage(1e9)
				await physics_frame
		elif rc.State == 2:
			await choose_all()
			rc.StartNextWave()
			wave_no = rc.CurrentWave
		elif rc.State == 4:
			push_error("заход проигран, хотя герой бессмертен")
			break
	release_inputs()
	finish()

func choose_all() -> void:
	while rc.IsChoosingAbility:
		var ids := []
		for d in rc.CurrentChoice:
			ids.append(d.Id)
		var pick: String = ids[rng.randi_range(0, ids.size() - 1)]
		rc.ChooseAbility(pick)
		taken.append(pick)
		await physics_frame

func alive() -> Array:
	var res := []
	for e in enemies_root.get_children():
		if e.has_method("Setup") and not e.IsDead:
			res.append(e)
	return res

func flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0.0, v.z)

func nearest(list: Array) -> Node3D:
	var best: Node3D = null
	var bd := 1e9
	for e in list:
		var d: float = flat(e.global_position - hero.global_position).length()
		if d < bd:
			bd = d
			best = e
	return best

# ---------- Измерения ----------

func _on_hit(dealt: float, absorbed: float, _crit: bool, src: Vector3) -> void:
	w_pre += dealt + absorbed
	w_post += dealt
	var who := source_of(src)
	dmg_by_source[who] = dmg_by_source.get(who, 0.0) + dealt
	sync_max()
	v_hp -= dealt
	if v_hp <= 0.0:
		deaths += 1
		w_deaths += 1
		if first_death_wave == 0:
			first_death_wave = wave_no
		v_hp = v_max
	v_hp2 -= dealt
	if v_hp2 <= 0.0:
		deaths2 += 1
		if first_death_wave2 == 0:
			first_death_wave2 = wave_no
		v_hp2 = v_max

# Кто ударил: враг, у которого точка удара в пределах 2,5 м от тела; иначе «снаряд» (стрела, снаряд мага,
# площадные удары далеко от тела). Оценка грубая: снаряд, прилетевший к герою вплотную к врагу, засчитается врагу.
func source_of(src: Vector3) -> String:
	var best := "снаряд"
	var best_d := 2.5
	for e in alive():
		var d: float = flat(e.global_position - src).length()
		if d < best_d:
			best_d = d
			best = e.Def.Id
	return best

func _on_pickup(node: Node) -> void:
	if node.get("Kind") == 2 and rc != null and rc.State == 1:
		sync_max()
		v_hp2 = minf(v_max, v_hp2 + potion_fraction * v_max)

func _on_healed(amount: float) -> void:
	if rc == null or rc.State != 1:
		return
	sync_max()
	var before := v_hp
	v_hp = minf(v_max, v_hp + amount)
	v_hp2 = minf(v_max, v_hp2 + amount)
	w_heal += v_hp - before
	heal_total += v_hp - before

func _on_dealt(_target, damage: float, _crit: bool) -> void:
	w_hero_dmg += damage
	frames_since_progress = 0

func _on_spawned(enemy) -> void:
	enemy.Died.connect(_on_enemy_died.bind(enemy, rc.CurrentWave))

func _on_enemy_died(enemy, wave: int) -> void:
	frames_since_progress = 0
	kills_by_wave[wave] = kills_by_wave.get(wave, 0) + 1
	killed_hp_by_wave[wave] = killed_hp_by_wave.get(wave, 0.0) + enemy.Health.MaxHealth

# Максимум здоровья героя меняется способностями: запас растёт на прибавку, как HealthComponent.SetMaxHealth.
func sync_max() -> void:
	var m := real_max()
	if m > v_max:
		v_hp += m - v_max
		v_hp2 += m - v_max
	v_max = m
	v_hp = minf(v_hp, v_max)
	v_hp2 = minf(v_hp2, v_max)

func _on_wave_cleared(wave: int, total: int) -> void:
	sync_max()
	var new_potions := 0
	for p in pickups_root.get_children():
		if p.get("Kind") == 2 and not potions_seen.has(p.get_instance_id()):
			potions_seen[p.get_instance_id()] = true
			new_potions += 1
	potions_total += new_potions
	var t := wave_frames / 60.0
	waves.append({
		"wave": wave, "time": snappedf(t, 0.01), "hero_dps": snappedf(w_hero_dmg / maxf(t, 0.01), 0.01),
		"dmg_pre": snappedf(w_pre, 0.1), "dmg_post": snappedf(w_post, 0.1), "deaths": w_deaths,
		"hp_end": snappedf(v_hp / v_max, 0.001), "max_hp": snappedf(v_max, 0.1), "heal": snappedf(w_heal, 0.1),
		"potions": new_potions,
	})
	if wave < total:
		v_hp = minf(v_max, v_hp + rc.Level.IntermissionHealFraction * v_max)
		v_hp2 = minf(v_max, v_hp2 + rc.Level.IntermissionHealFraction * v_max)
	wave_frames = 0
	w_pre = 0.0
	w_post = 0.0
	w_hero_dmg = 0.0
	w_deaths = 0
	w_heal = 0.0

func finish() -> void:
	for w in waves:
		var hp: float = killed_hp_by_wave.get(w["wave"], 0.0)
		w["kills"] = kills_by_wave.get(w["wave"], 0)
		w["killed_hp"] = snappedf(hp, 0.1)
		w["hp_per_s"] = snappedf(hp / maxf(w["time"], 0.01), 0.01)
	var res := {
		"kit": kit, "style": style, "tier": tier, "seed": seed_value, "weapon": weapon_kind,
		"deaths": deaths, "first_death_wave": first_death_wave, "timeouts": timeouts,
		"deaths_potions": deaths2, "first_death_wave_potions": first_death_wave2,
		"extra_lives": int(hero.Stats.GetStat(22)), "heal_total": snappedf(heal_total, 0.1),
		"potions_dropped": potions_total, "abilities": taken, "waves": waves,
		"unstuck": unstuck_count, "timeout_left": timeout_left, "dmg_by_source": dmg_by_source,
		"wall_s": snappedf((Time.get_ticks_msec() - started_msec) / 1000.0, 0.1),
	}
	var line := JSON.stringify(res)
	print("РЕЗУЛЬТАТ ", line)
	if out_path != "":
		var f := FileAccess.open(out_path, FileAccess.READ_WRITE if FileAccess.file_exists(out_path) else FileAccess.WRITE)
		f.seek_end()
		f.store_line(line)
		f.close()
	if check_mode:
		var all_kills := true
		var all_dealt := true
		for w in waves:
			all_kills = all_kills and w["kills"] > 0
			all_dealt = all_dealt and w["hero_dps"] > 0.0
		var got := 0.0
		for v in dmg_by_source.values():
			got += v
		var checks := [
			[waves.size() == 10 and rc.State == 3, "заход дошёл до победы: волн %d, состояние %d" % [waves.size(), rc.State]],
			[timeouts == 0, "ни одна волна не упёрлась в предел %d с (тайм-аутов %d)" % [WAVE_TIME_LIMIT, timeouts]],
			[all_kills and all_dealt, "на каждой волне есть убийства и урон героя"],
			[got > 0.0 and deaths >= 0, "урон по герою учтён (%.0f), смертей %d" % [got, deaths]],
		]
		var fails := 0
		for c in checks:
			print(("PASS " if c[0] else "FAIL ") + c[1])
			if not c[0]:
				fails += 1
		print("ИТОГ: проверок %d, провалов %d" % [checks.size(), fails])
	hero = null
	quit(0)

# ---------- Управление ----------

func release_inputs() -> void:
	for a in ["move_left", "move_right", "move_up", "move_down"]:
		Input.action_release(a)
	set_block(false)

func set_block(on: bool) -> void:
	if on == blocking:
		return
	blocking = on
	var ev := InputEventAction.new()
	ev.action = "block"
	ev.pressed = on
	Input.parse_input_event(ev)

func steer(dir: Vector3) -> void:
	var d := flat(dir)
	if d.length() < 0.05:
		d = Vector3.ZERO
	else:
		d = d.normalized()
	press("move_right", d.x)
	press("move_left", -d.x)
	press("move_down", d.z)
	press("move_up", -d.z)

func press(action: String, strength: float) -> void:
	if strength > 0.0:
		Input.action_press(action, strength)
	else:
		Input.action_release(action)

# Направление к точке по навигационной сетке (путь пересчитывается раз в 6 кадров).
func dir_to(point: Vector3) -> Vector3:
	path_age += 1
	if path.size() == 0 or path_age > 6:
		path = NavigationServer3D.map_get_path(nav_map, hero.global_position, point, true)
		path_age = 0
	for p in path:
		var d := flat(p - hero.global_position)
		if d.length() > 0.6:
			return d
	return flat(point - hero.global_position)

# Куда отойти от врагов: из восьми направлений — точка сетки в 6 м, дальше всех от ближних врагов.
func flee_dir(list: Array) -> Vector3:
	var best := Vector3.ZERO
	var best_score := -1e9
	for i in 8:
		var a := TAU * i / 8.0
		var probe: Vector3 = hero.global_position + Vector3(cos(a), 0, sin(a)) * 6.0
		var p: Vector3 = NavigationServer3D.map_get_closest_point(nav_map, probe)
		if flat(p - hero.global_position).length() < 2.0:
			continue
		var score := 1e9
		for e in list:
			score = minf(score, flat(p - e.global_position).length())
		if score > best_score:
			best_score = score
			best = p
	if best == Vector3.ZERO:
		return Vector3.ZERO
	path = PackedVector3Array()
	return dir_to(best)

func threatens(e: Node) -> bool:
	var st = e.StateMachine.Current
	if st == null:
		return false
	var file: String = st.get_script().resource_path.get_file()
	return file == "MeleeAttackState.cs" or file == "DashState.cs"

func drive() -> void:
	if rc == null or rc.State != 1 or hero.IsDead:
		steer(Vector3.ZERO)
		set_block(false)
		return
	var list := alive()
	var t := nearest(list)
	if t == null:
		steer(Vector3.ZERO)
		set_block(false)
		return
	var dist: float = flat(t.global_position - hero.global_position).length()
	var aim_point: Vector3 = t.global_position + Vector3(0, 1.0, 0)
	use_abilities(list, t, dist)
	frames_since_progress += 1
	if frames_since_progress > 8 * 60 and force_approach_frames <= 0:
		force_approach_frames = 3 * 60
		frames_since_progress = 0
		unstuck_count += 1
	if force_approach_frames > 0:
		force_approach_frames -= 1
		set_block(false)
		hero.AimAtWorldPoint(aim_point)
		if dist <= (MELEE_REACH if weapon_kind == "melee" else hero.Weapon.Range * 0.9):
			hero.TryAttack()
		steer(Vector3.ZERO if dist <= 1.5 else dir_to(t.global_position))
		return

	if weapon_kind == "melee":
		drive_melee(list, t, dist, aim_point)
	else:
		drive_ranged(list, t, dist, aim_point)

func drive_melee(list: Array, t: Node3D, dist: float, aim_point: Vector3) -> void:
	# Щит: враг ближнего боя рядом в замахе или рывке, меч свободен.
	var threat := false
	if hero.Shield.Available and not hero.Shield.IsBroken and not hero.Weapon.IsBusy:
		for e in list:
			if flat(e.global_position - hero.global_position).length() < 3.2 and threatens(e):
				threat = true
				hero.AimAtWorldPoint(e.global_position)
				break
	set_block(threat)
	if threat:
		steer(Vector3.ZERO)
		return
	hero.AimAtWorldPoint(aim_point)
	if dist <= MELEE_REACH:
		hero.TryAttack()
	steer(Vector3.ZERO if dist <= 1.5 else dir_to(t.global_position))

# Прямая видимость на высоте груди: колонны и стены (слой world) перекрывают снаряды.
func sees(e: Node3D) -> bool:
	var q := PhysicsRayQueryParameters3D.create(hero.global_position + Vector3(0, 1.2, 0), e.global_position + Vector3(0, 1.0, 0), 1)
	return hero.get_world_3d().direct_space_state.intersect_ray(q).is_empty()

func drive_ranged(list: Array, t: Node3D, dist: float, aim_point: Vector3) -> void:
	var reach: float = hero.Weapon.Range * 0.9
	# Цель — ближайший видимый; если не видно никого, герой идёт к ближайшему по сетке.
	var visible: Array = list.filter(func(e): return sees(e))
	if visible.is_empty():
		steer(dir_to(t.global_position))
		return
	var vt := nearest(visible)
	var vdist: float = flat(vt.global_position - hero.global_position).length()
	hero.AimAtWorldPoint(vt.global_position + Vector3(0, 1.0, 0))
	if vdist <= reach:
		hero.TryAttack()
	if vt != t and dist < KITE_MIN and style == "kite":
		steer(flee_dir(list))
		return
	t = vt
	dist = vdist
	if style == "kite":
		if dist < KITE_MIN:
			steer(flee_dir(list))
		elif dist > KITE_MAX:
			steer(dir_to(t.global_position))
		else:
			steer(Vector3.ZERO)
	else:
		steer(dir_to(t.global_position) if dist > minf(reach * 0.6, 10.0) else Vector3.ZERO)

func use_abilities(list: Array, t: Node3D, dist: float) -> void:
	if ab == null:
		return
	for slot in 2:
		var def = ab.GetSlotDef(slot)
		if def == null or ab.GetCooldownLeft(slot) > 0.0 or not ab.HasManaFor(slot):
			continue
		var want := false
		match def.Id:
			"heal":
				want = v_hp < 0.6 * v_max
			"whirlwind":
				want = dist < 3.0
			"ice_wave":
				want = dist < 6.0
			"fireball":
				want = dist < 15.0
		if want:
			hero.AimAtWorldPoint(t.global_position + Vector3(0, 1.0, 0))
			ab.TryUseSlot(slot)
