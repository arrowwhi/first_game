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
# skirmish (только меч, шаг 14) — как stand, но после каждого удара, если рядом (ближе 3,5 м) двое и больше врагов
# или запас ниже 50%, 0,6 с отходит от толпы (как kite) и возвращается: «подход — удар — отход», щит тот же.
# spacing (только меч, шаг 14) — держит цель на краю досягаемости меча (1,6–1,95 м; меч достаёт на 2,1 м, мелкий
# скелет — на 1,4, воин — на 1,8) и бьёт; враг ближнего боя в замахе или ударе (фаза атаки Windup/Active, рывок)
# ближе своей дальности + 0,7 м — щит, если он есть и меч свободен, иначе отход от толпы; трое и больше ближе 2,5 м —
# тоже отход. Бьёт в восстановлении врага и между его ударами. Кроме того (шаг 14, воин в бесконечном режиме):
# снаряд врага (Projectile с маской зоны героя), который пройдёт ближе 1,1 м и долетит быстрее 0,6 с, — щит лицом
# к снаряду; удар по площади (AreaStrike врага, щит его не принимает) — выход из круга сразу, а если рядом враг
# в замахе — сначала щит, из круга со щитом, когда до удара остаётся чуть больше времени на выход; рывок элиты
# и босса (DashState) — за 0,3 с до конца замаха и весь бросок: --dash=block (по умолчанию) — щит лицом к врагу,
# --dash=side — шаг вбок с линии броска (щит пробит — шаг вбок; вбок некуда — щит или отход). Замер выбрал block.
# Герой в ещё не ударившем круге — сначала выход из круга, рывок ждёт. Другие значения --dash — ошибка.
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
#
# Режим --mode=endless (шаг 14, баланс бесконечного режима): заход «до смерти» в настоящей комнате игры. Набор ставит
# та же проба, затем Session выбирает уровень endless (как лагерь: TrySelectRun("endless", 1)), сцена — main.tscn.
# Здесь герой смертен по-настоящему: виртуального здоровья нет, подбор включён, дополнительные жизни работают, как
# в игре. В бою бот идёт к зелью здоровья ближе 12 м, когда здоровья меньше 45%; после зачистки и выбора способности
# собирает лежащие зелья (если здоровье не полное, не дольше 10 с) и идёт в ближайший открытый выход (через 20 с
# без перехода — перенос к двери, счётчик teleports). Заход кончается смертью, пределом глубины (--max-depth,
# по умолчанию 40 зачищенных комнат) или пределом игрового времени (--time-limit, по умолчанию 5400 с).
# Комната дольше 240 с добивается, как волна (timeouts). По каждой комнате пишется время боя и перехода,
# урон по герою до и после щита и по источникам, здоровье в начале и в конце, выпитые зелья, состав и убитое
# здоровье врагов (вместе с призванными боссом: EnemySpawned приходит и о них); итог — глубина смерти (death_depth,
# 0 — не умер) и число зачищенных комнат. Ещё пишется урон по источнику и его состоянию (dmg_by_state:
# «elite_warrior:DashState», «снаряд:area» — удар по площади, «снаряд:arrow» — стрела) и по положению щита в момент
# удара (dmg_by_guard: area — удар по площади, щит его не принимает; break — удар, который сам пробил поднятый щит
# (урон сверх прочности); broken — щит уже пробит; raised — щит поднят, удар сбоку или сзади; down — щит опущен);
# у spacing — счётчики ответов (spacing). Набор --kit — любой из kits.json; --tier в этом режиме не действует.
#   HOME=/tmp/endless_home_1 godot-mono --headless --path . --fixed-fps 60 -s res://checks/balance/combat_bot.gd -- \
#     --mode=endless --kit=bow_start --style=kite --seed=1 --max-depth=40 --out=/путь/result.jsonl
# С ключом --check (--mode=endless --max-depth=3): сценарий раннера — три комнаты подряд с переходами через двери.
# Пачка прогонов бесконечного режима — checks/balance/run_endless.sh, сводка — summarize_endless.gd.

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
# arena — заход на уровне арены с виртуальным здоровьем; endless — бесконечный режим до смерти.
var mode := "arena"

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
# Бесконечный режим: урон по источнику и его состоянию («elite_warrior:DashState»).
var dmg_by_state := {}
# Бесконечный режим: урон по положению щита в момент удара (raised — прошёл сквозь поднятый, broken — щит пробит,
# down — опущен).
var dmg_by_guard := {}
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
# skirmish: удар начат (ждём конца замаха) и оставшиеся кадры отхода.
var swung := false
var retreat_frames := 0
const SKIRMISH_CROWD_RANGE := 3.5
const SKIRMISH_RETREAT_FRAMES := 36
var unstuck_count := 0
var timeout_left: Array = []
var started_msec := 0

# ---------- Бесконечный режим (--mode=endless) ----------
const ENDLESS_LEVEL := "endless"
const POTION_FIGHT_HP := 0.45
const POTION_FIGHT_RANGE := 12.0
const POTION_GATHER_LIMIT := 10.0
const EXIT_TELEPORT_AFTER := 20.0
var max_depth := 40
var time_limit := 5400.0
var flow: Node
var loot: Node
var rooms: Array = []
var room_active := false
var room_depth := 0
var room_frames := 0
var gap_frames := 0
var gather_frames := 0
var exit_frames := 0
var total_frames := 0
var r_pre := 0.0
var r_post := 0.0
var r_heal := 0.0
var r_potions := 0
var r_src := {}
var r_hp_start := 0.0
var r_comp := {}
var r_timeout := 0
var potions_picked := 0
var revives := 0
var teleports := 0
var rooms_entered := 0
var end_reason := ""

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
			"mode": mode = kv[1]
			"max-depth": max_depth = int(kv[1])
			"time-limit": time_limit = float(kv[1])
			"dash": dash_mode = kv[1]
	check_mode = OS.get_cmdline_user_args().has("--check")
	if dash_mode != "block" and dash_mode != "side":
		push_error("--dash=%s: допустимы только block и side" % dash_mode)
		quit(2)
		return
	if kit.begins_with("bow"):
		weapon_kind = "bow"
	elif kit.begins_with("staff"):
		weapon_kind = "staff"
	rng.seed = seed_value * 7919 + tier
	if mode == "endless":
		run_endless.call_deferred()
	else:
		run.call_deferred()

func _physics_process(_delta: float) -> bool:
	# Бессмертие: максимум 1e6, текущее около 9e5, чтобы лечение (Heal) проходило и было видно в сигнале Healed.
	# В бесконечном режиме герой смертен.
	if mode != "endless" and hero != null and is_instance_valid(hero) and not hero.IsDead:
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
	if mode == "endless":
		var by := source_of(src)
		var how := "снаряд:area" if is_area_src(src) else by + ":" + source_state(src)
		dmg_by_state[how] = dmg_by_state.get(how, 0.0) + dealt
		var guard := guard_bucket(src, absorbed)
		dmg_by_guard[guard] = dmg_by_guard.get(guard, 0.0) + dealt
		r_pre += dealt + absorbed
		r_post += dealt
		r_src[by] = r_src.get(by, 0.0) + dealt
		dmg_by_source[by] = dmg_by_source.get(by, 0.0) + dealt
		return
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

# Удар по площади врага: в точке удара стоит ударивший круг врага (AreaStrike кладёт зону в центр круга); круги
# героя (способности) отсекаются по маске, иначе удар врага, стоящего в своём круге героя, сошёл бы за площадной.
func is_area_src(src: Vector3) -> bool:
	for n in current_scene.get_children():
		if n.get("HasStruck") == null or not n.HasStruck or flat(n.global_position - src).length() >= 0.3:
			continue
		var hb := n.get_node_or_null("HitboxComponent")
		if hb != null and (hb.collision_mask & layer_hero_hurtbox) != 0:
			return true
	return false

# Положение щита в момент удара. HitResolved приходит после щита: удар, который сам пробил поднятый щит, видит его
# уже пробитым и опущенным, поэтому он отдельно — щит что-то поглотил и теперь пробит (пробитый щит не поглощает).
# area — удар по площади (Unblockable, щит его не принимает при любом положении), break — пробил поднятый щит,
# broken — щит уже был пробит, raised — щит поднят, а удар сбоку или сзади, down — щит опущен.
func guard_bucket(src: Vector3, absorbed: float) -> String:
	if is_area_src(src):
		return "area"
	if absorbed > 0.0 and hero.Shield.IsBroken:
		return "break"
	if hero.Shield.IsBroken:
		return "broken"
	return "raised" if hero.Shield.IsRaised else "down"

# Состояние врага-источника удара (для разбивки урона: рывок или обычный удар элиты).
func source_state(src: Vector3) -> String:
	var best := ""
	var best_d := 2.5
	for e in alive():
		var d: float = flat(e.global_position - src).length()
		if d < best_d:
			best_d = d
			var st = e.StateMachine.Current
			best = st.get_script().resource_path.get_file().get_basename() if st != null else "?"
	if best == "":
		best = "arrow"
		for n in current_scene.get_children():
			if n.get("HasStruck") != null and flat(n.global_position - src).length() < 0.3:
				best = "area"
	return best

func _on_pickup(node: Node) -> void:
	if node.get("Kind") == 2 and rc != null and rc.State == 1:
		sync_max()
		v_hp2 = minf(v_max, v_hp2 + potion_fraction * v_max)

func _on_healed(amount: float) -> void:
	if mode == "endless":
		if rc != null and rc.State == 1:
			r_heal += amount
			heal_total += amount
		return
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
	if mode == "endless":
		r_comp[enemy.Def.Id] = r_comp.get(enemy.Def.Id, 0) + 1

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
	if style == "spacing":
		res["spacing"] = spacing_counts
		res["dash_mode"] = dash_mode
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
	if hero == null:
		return
	if mode == "endless" and rc != null and rc.State == 2 and not hero.IsDead:
		drive_intermission()
		return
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

	if mode == "endless" and drive_to_potion_in_fight(t, dist, aim_point):
		return
	if weapon_kind == "melee":
		drive_melee(list, t, dist, aim_point)
	else:
		drive_ranged(list, t, dist, aim_point)

func drive_melee(list: Array, t: Node3D, dist: float, aim_point: Vector3) -> void:
	if style == "spacing":
		drive_spacing(list, t, dist, aim_point)
		return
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
	if style == "skirmish":
		if swung and not hero.Weapon.IsBusy:
			swung = false
			var crowd := 0
			for e in list:
				if flat(e.global_position - hero.global_position).length() < SKIRMISH_CROWD_RANGE:
					crowd += 1
			var h = hero.Health
			if crowd >= 2 or h.Current < 0.5 * h.MaxHealth:
				retreat_frames = SKIRMISH_RETREAT_FRAMES
		if retreat_frames > 0:
			retreat_frames -= 1
			steer(flee_dir(list))
			return
	hero.AimAtWorldPoint(aim_point)
	if dist <= MELEE_REACH:
		if hero.TryAttack() and style == "skirmish":
			swung = true
	steer(Vector3.ZERO if dist <= 1.5 else dir_to(t.global_position))

const SPACING_MIN := 1.6
const SPACING_MAX := 1.95
const SPACING_DANGER_PAD := 0.7
const SPACING_CROWD_RANGE := 2.5
# Удар по площади (AreaStrike): герой ближе радиуса + запас к центру ещё не ударившего круга — уходит из него,
# когда до удара осталось не больше времени на выход + SPACING_AREA_MARGIN с.
const SPACING_AREA_PAD := 0.8
const SPACING_AREA_MARGIN := 0.25
# Снаряд (Projectile с маской зоны героя): летит мимо героя ближе этого (по перпендикуляру к полёту, м)
# и долетит быстрее SPACING_ARROW_TIME с — щит лицом к снаряду.
const SPACING_ARROW_WIDTH := 1.1
const SPACING_ARROW_TIME := 0.6
# Рывок (DashState): ответ начинается за столько секунд до конца замаха и идёт весь бросок.
const SPACING_DASH_LEAD := 0.3
# Шаг в сторону от рывка: бросок прошёл мимо, если герой дальше этого от линии броска (полширины зоны 0,9 + тело).
const SPACING_DASH_CLEAR := 1.7
# Ответ на рывок: block — щит лицом к врагу, side — шаг в сторону с линии броска (--dash=…, только spacing).
# По замеру (5 зёрен, бесконечный режим и арена) block лучше: рывок даёт 15–16% урона против 26% у side.
var dash_mode := "block"
# Замах рывка: id врага → кадр физики, когда бот впервые увидел фазу Windup.
var dash_windup_seen := {}
# Удар по площади: id круга → кадр физики, когда бот его увидел (задержка удара отсчитывается от появления).
var strike_seen := {}
# Шаг в сторону: от какого врага и куда; щит против рывка — от какого врага (для счётчика).
var block_from := 0
var dodge_from := 0
var dodge_dir := Vector3.ZERO
var layer_hero_hurtbox := 1 << 3  # Layers.HeroHurtbox
# Счётчики ответов spacing за заход (пишутся в результат).
var spacing_counts := {"area": 0, "arrow": 0, "dash_side": 0, "dash_block": 0}
var spacing_flags := {}

# Стиль spacing: см. шапку. Фаза атаки врага: 0 — замах, 1 — удар, 2 — восстановление (EnemyAttackState.Phase).
func drive_spacing(list: Array, t: Node3D, dist: float, aim_point: Vector3) -> void:
	var strikes := hostile_strikes()
	# Рывок элиты и босса.
	if drive_dash_response(list, strikes, not inside_strike(hero.global_position, strikes, SPACING_AREA_PAD)):
		return
	var danger: Node3D = null
	var crowd := 0
	for e in list:
		var d: float = flat(e.global_position - hero.global_position).length()
		if d < SPACING_CROWD_RANGE:
			crowd += 1
		if not threatens(e) or is_dash(e):
			continue
		var st = e.StateMachine.Current
		var phase = st.get("Phase")
		var reach: float = st.get("Range") if st.get("Range") != null else 2.5
		if (phase == null or int(phase) != 2) and d < reach + SPACING_DANGER_PAD:
			danger = e
			break
	var can_block: bool = shield_ready() and not hero.Weapon.IsBusy
	# Удар по площади щит не принимает: из круга герой уходит сразу. Если рядом враг в замахе и щит готов — сначала
	# щит, а из круга со щитом лицом к врагу (вдвое медленнее), когда до удара осталось чуть больше, чем нужно на выход.
	var shielded: bool = danger != null and can_block
	if (not shielded and inside_strike(hero.global_position, strikes, SPACING_AREA_PAD)) or strike_escape_due(strikes, shielded):
		count_once("area", strikes)
		if danger != null and can_block:
			set_block(true)
			hero.AimAtWorldPoint(danger.global_position)
		else:
			set_block(false)
		steer(area_escape_dir(strikes, list))
		return
	if danger != null:
		if can_block:
			set_block(true)
			hero.AimAtWorldPoint(danger.global_position)
			steer(Vector3.ZERO)
		else:
			set_block(false)
			steer(flee_dir(list))
		return
	# 3. Снаряд, который скоро попадёт: щит лицом к нему (щит принимает любой удар спереди).
	var arrow := incoming_projectile()
	if arrow != null and hero.Shield.Available and not hero.Shield.IsBroken and not hero.Weapon.IsBusy:
		if not spacing_flags.has(arrow.get_instance_id()):
			spacing_flags[arrow.get_instance_id()] = true
			spacing_counts["arrow"] += 1
		set_block(true)
		hero.AimAtWorldPoint(arrow.global_position)
		steer(Vector3.ZERO)
		return
	set_block(false)
	hero.AimAtWorldPoint(aim_point)
	if dist <= MELEE_REACH:
		hero.TryAttack()
	if dist < SPACING_MIN or crowd >= 3:
		steer(flee_dir(list))
	elif dist > SPACING_MAX:
		steer(dir_to(t.global_position))
	else:
		steer(Vector3.ZERO)

func is_dash(e: Node) -> bool:
	var st = e.StateMachine.Current
	return st != null and st.get_script().resource_path.get_file() == "DashState.cs"

func shield_ready() -> bool:
	return hero.Shield.Available and not hero.Shield.IsBroken

# Удары по площади врагов, которые ещё не ударили: враги кладут их в текущую сцену (Enemy.AddToWorld),
# свои удары героя отсекаются по маске зоны (зона героя — слой 4).
func hostile_strikes() -> Array:
	var res := []
	for n in current_scene.get_children():
		if n.get("HasStruck") == null or n.HasStruck or n.is_queued_for_deletion():
			continue
		var hb := n.get_node_or_null("HitboxComponent")
		if hb != null and (hb.collision_mask & layer_hero_hurtbox) != 0:
			res.append(n)
			if not strike_seen.has(n.get_instance_id()):
				strike_seen[n.get_instance_id()] = Engine.get_physics_frames()
	return res

func inside_strike(p: Vector3, strikes: Array, pad: float) -> bool:
	for s in strikes:
		if flat(p - s.global_position).length() < float(s.Radius) + pad:
			return true
	return false

# Пора выходить из круга: герой в круге (с запасом), и до удара осталось не больше времени на выход + запас.
func strike_escape_due(strikes: Array, shielded: bool) -> bool:
	var now := Engine.get_physics_frames()
	var tps := float(Engine.physics_ticks_per_second)
	var speed := maxf(hero.Stats.GetStat(15), 1.0)  # StatId.MoveSpeed
	if shielded:
		speed *= hero.Shield.MoveSpeedFactor
	var due := false
	for s in strikes:
		var id: int = s.get_instance_id()
		var gap: float = float(s.Radius) + SPACING_AREA_PAD - flat(hero.global_position - s.global_position).length()
		if gap <= 0.0:
			continue
		var left: float = float(s.Delay) - (now - strike_seen[id]) / tps
		if left <= gap / speed + SPACING_AREA_MARGIN:
			due = true
	return due

func count_once(kind: String, nodes: Array) -> void:
	for n in nodes:
		var key := "%s:%d" % [kind, n.get_instance_id()]
		if not spacing_flags.has(key):
			spacing_flags[key] = true
			spacing_counts[kind] += 1

# Куда выйти из кругов: ближайшая точка сетки (16 направлений, 1,5–4,5 м) вне всех кругов, не вплотную к врагу.
func area_escape_dir(strikes: Array, list: Array) -> Vector3:
	var best := Vector3.ZERO
	var best_cost := 1e9
	for i in 16:
		var a := TAU * i / 16.0
		var dv := Vector3(cos(a), 0, sin(a))
		for r in [1.5, 2.5, 3.5, 4.5]:
			var p: Vector3 = NavigationServer3D.map_get_closest_point(nav_map, hero.global_position + dv * r)
			var moved := flat(p - hero.global_position).length()
			if moved < r * 0.7:
				break  # стена или край сетки
			if inside_strike(p, strikes, SPACING_AREA_PAD + 0.2):
				continue
			var cost := moved
			for e in list:
				if flat(p - e.global_position).length() < 1.5:
					cost += 2.0
			if cost < best_cost:
				best_cost = cost
				best = p
			break
	if best == Vector3.ZERO:
		return flee_dir(list)
	return flat(best - hero.global_position)

# Снаряд врага, который попадёт в героя быстрее SPACING_ARROW_TIME: летит к нему и проходит ближе SPACING_ARROW_WIDTH.
func incoming_projectile() -> Node3D:
	var best: Node3D = null
	var best_t := SPACING_ARROW_TIME
	for n in current_scene.get_children():
		var mask = n.get("TargetHurtboxMask")
		if mask == null or (int(mask) & layer_hero_hurtbox) == 0 or n.IsFinished:
			continue
		var dir := flat(n.Direction)
		var speed: float = n.Speed
		if dir.length() < 0.01 or speed <= 0.0:
			continue
		dir = dir.normalized()
		var to_hero := flat(hero.global_position - n.global_position)
		var along := to_hero.dot(dir)
		if along <= 0.0:
			continue
		var lateral := (to_hero - dir * along).length()
		var t := along / speed
		if lateral < SPACING_ARROW_WIDTH and t < best_t:
			best_t = t
			best = n
	return best

func dist_to_segment(p: Vector3, a: Vector3, b: Vector3) -> float:
	var ab := b - a
	var l2 := ab.length_squared()
	if l2 < 1e-6:
		return (p - a).length()
	var k := clampf((p - a).dot(ab) / l2, 0.0, 1.0)
	return (p - (a + ab * k)).length()

# Рывок элиты и босса (DashState: замах, бросок, пауза). Направление броска фиксируется в конце замаха — в точку,
# где тогда стоит герой. Ответ — за SPACING_DASH_LEAD с до конца замаха и весь бросок, пока герой у линии броска:
# side — шаг в сторону (бросок уходит в пустую точку), block — щит лицом к врагу. Возвращает true, если управлял.
func drive_dash_response(list: Array, strikes: Array, may_act: bool) -> bool:
	var now := Engine.get_physics_frames()
	var tps := float(Engine.physics_ticks_per_second)
	var threat: Node3D = null
	var line_from := Vector3.ZERO
	var line_to := Vector3.ZERO
	for e in list:
		var id: int = e.get_instance_id()
		if not is_dash(e):
			dash_windup_seen.erase(id)
			continue
		var st = e.StateMachine.Current
		var phase := int(st.Phase)
		if phase == 0:
			if not dash_windup_seen.has(id):
				dash_windup_seen[id] = now
			var left: float = float(e.Def.DashWindup) - (now - dash_windup_seen[id]) / tps
			if left <= SPACING_DASH_LEAD:
				threat = e
				line_from = flat(e.global_position)
				line_to = flat(hero.global_position)
				break
		else:
			dash_windup_seen.erase(id)
			if phase == 1:
				var a := flat(e.global_position)
				var b := flat(st.DashPoint)
				if dist_to_segment(flat(hero.global_position), a, b) < SPACING_DASH_CLEAR:
					threat = e
					line_from = a
					line_to = b
					break
	if threat == null:
		dodge_from = 0
		block_from = 0
		return false
	# Герой в ещё не ударившем круге: замах учтён (отсчёт выше), но управляет выход из круга.
	if not may_act:
		return false
	if dash_mode == "block" and shield_ready():
		if block_from != threat.get_instance_id():
			block_from = threat.get_instance_id()
			spacing_counts["dash_block"] += 1
		# Шаг вбок от этого рывка ещё не выбран: если щит пробьётся, направление считается заново по текущей линии.
		dodge_from = 0
		set_block(true)
		hero.AimAtWorldPoint(threat.global_position)
		steer(Vector3.ZERO)
		return true
	if dodge_from != threat.get_instance_id():
		dodge_from = threat.get_instance_id()
		dodge_dir = pick_dodge_dir(line_from, line_to, list, strikes)
		spacing_counts["dash_side"] += 1
	if dodge_dir == Vector3.ZERO:
		# Вбок некуда (стена с обеих сторон): щит, если есть, иначе прочь от врага.
		if shield_ready():
			set_block(true)
			hero.AimAtWorldPoint(threat.global_position)
			steer(Vector3.ZERO)
		else:
			set_block(false)
			steer(flee_dir(list))
		return true
	set_block(false)
	steer(dodge_dir)
	return true

# Перпендикуляр к линии броска в ту сторону, где сетка пускает дальше и меньше врагов и кругов.
func pick_dodge_dir(a: Vector3, b: Vector3, list: Array, strikes: Array) -> Vector3:
	var u := flat(b - a)
	if u.length() < 0.01:
		u = flat(hero.global_position - a)
	if u.length() < 0.01:
		u = Vector3.FORWARD
	u = u.normalized()
	var best := Vector3.ZERO
	var best_score := -1e9
	for side in [1.0, -1.0]:
		var perp: Vector3 = Vector3(u.z, 0.0, -u.x) * float(side)
		var p: Vector3 = NavigationServer3D.map_get_closest_point(nav_map, hero.global_position + perp * 3.0)
		var moved := flat(p - hero.global_position)
		var lateral := absf(moved.dot(perp))
		if lateral < 1.2:
			continue
		var score := lateral
		for e in list:
			if flat(p - e.global_position).length() < 1.8:
				score -= 1.5
		if inside_strike(p, strikes, SPACING_AREA_PAD):
			score -= 3.0
		if score > best_score:
			best_score = score
			best = perp
	return best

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

# ---------- Бесконечный режим: заход до смерти ----------

func run_endless() -> void:
	started_msec = Time.get_ticks_msec()
	var session = root.get_node("Session")
	if save_path == "":
		var tmp := OS.get_environment("CHECKS_TMP")
		save_path = (tmp if tmp != "" else OS.get_cache_dir()).path_join("balance_endless_save.json")
	session.SavePath = save_path
	var setup = load("res://app/probes/BalanceKitProbe.cs").new()
	if not setup.Apply(session, ProjectSettings.globalize_path(KITS), kit, 1):
		push_error("набор не применился: " + setup.Error)
		quit(2)
		return
	# Как лагерь: бесконечный режим выбран в Session, Main берёт уровень по SelectedLevelId.
	if not session.TrySelectRun(ENDLESS_LEVEL, 1):
		push_error("уровень %s не выбирается" % ENDLESS_LEVEL)
		quit(2)
		return
	print("набор ", kit, ": ", setup.Describe(session))

	var inst: Node = load(SCENE).instantiate()
	inst.get_node("Run").set("_abilitySeed", seed_value)
	inst.set("_lootSeed", seed_value)
	inst.set("_endlessSeed", seed_value * 1009 + 17)
	root.add_child(inst)
	current_scene = inst
	await physics_frame
	await physics_frame
	scene = inst
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	flow = rc.get_node("RoomFlow")
	loot = scene.get_node("LootController")
	ab = rc.Abilities
	enemies_root = scene.get_node("Enemies")
	pickups_root = scene.get_node("Pickups")
	nav_map = hero.get_world_3d().navigation_map
	if not rc.IsEndless or not flow.IsSetUp:
		push_error("заход не в бесконечном режиме: IsEndless %s, поток комнат %s" % [rc.IsEndless, flow.IsSetUp])
		quit(2)
		return

	var driver := Driver.new()
	driver.bot = self
	hero.add_child(driver)

	hero.get_node("HurtboxComponent").HitResolved.connect(_on_hit)
	hero.Health.Healed.connect(_on_healed)
	hero.DamageDealt.connect(_on_dealt)
	hero.Revived.connect(_on_revived)
	loot.HealthPotionPicked.connect(_on_potion_picked)
	rc.EnemySpawned.connect(_on_spawned)
	rc.WaveStarted.connect(_on_room_started)
	rc.WaveCleared.connect(_on_room_cleared)
	flow.RoomEntered.connect(_on_room_entered)
	# Первая комната могла начаться до подписки: враги появляются не раньше предупреждения, поэтому они не потеряны.
	if rc.State == 1 and not room_active:
		_on_room_started(rc.CurrentWave, 0)
	print("бесконечный режим: уровень %s, здоровье %.0f, броня %.1f, урон оружия %.1f" % [rc.Level.Id, real_max(),
		hero.Stats.GetStat(14), hero.Weapon.Damage])

	while true:
		await physics_frame
		total_frames += 1
		if rc.State == 4:
			end_reason = "death"
			break
		if rc.IsChoosingAbility:
			await choose_all()
			continue
		if rc.State == 1:
			room_frames += 1
			if room_frames > WAVE_TIME_LIMIT * 60 and r_timeout == 0:
				r_timeout = 1
				timeouts += 1
				for e in alive():
					timeout_left.append("к%d:%s@%.0fм" % [room_depth, e.Def.Id, flat(e.global_position - hero.global_position).length()])
				for e in alive():
					e.Health.TakeDamage(1e9)
		elif rc.State == 2:
			gap_frames += 1
			if flow.RoomsCleared >= max_depth:
				end_reason = "max_depth"
				break
		if total_frames > time_limit * 60.0:
			end_reason = "time_limit"
			break
	if end_reason == "death" and room_active:
		close_room(true)
	release_inputs()
	finish_endless()

func _on_revived(_lives_left: int) -> void:
	revives += 1

func _on_potion_picked(_fraction: float) -> void:
	r_potions += 1
	potions_picked += 1

func _on_room_entered(_depth: int, _entry: int) -> void:
	rooms_entered += 1

func _on_room_started(wave: int, _total: int) -> void:
	# Время между зачисткой прошлой комнаты и началом этой (выбор, путь к двери, затемнение, ожидание навигации).
	if rooms.size() > 0:
		rooms[rooms.size() - 1]["gap"] = snappedf(gap_frames / 60.0, 0.01)
	room_active = true
	room_depth = wave
	room_frames = 0
	gap_frames = 0
	gather_frames = 0
	exit_frames = 0
	r_pre = 0.0
	r_post = 0.0
	r_heal = 0.0
	r_potions = 0
	r_src = {}
	r_comp = {}
	r_timeout = 0
	r_hp_start = hero.Health.Current / hero.Health.MaxHealth

func _on_room_cleared(_wave: int, _total: int) -> void:
	close_room(false)

func close_room(died: bool) -> void:
	room_active = false
	var t := room_frames / 60.0
	var src := {}
	for k in r_src:
		src[k] = snappedf(r_src[k], 0.1)
	rooms.append({
		"depth": room_depth, "time": snappedf(t, 0.01), "gap": 0.0, "died": died,
		"dmg_pre": snappedf(r_pre, 0.1), "dmg_post": snappedf(r_post, 0.1), "heal": snappedf(r_heal, 0.1),
		"hp_start": snappedf(r_hp_start, 0.001), "hp_end": snappedf(maxf(hero.Health.Current, 0.0) / hero.Health.MaxHealth, 0.001),
		"max_hp": snappedf(hero.Health.MaxHealth, 0.1), "potions": r_potions, "comp": r_comp.duplicate(),
		"kills": kills_by_wave.get(room_depth, 0), "killed_hp": snappedf(killed_hp_by_wave.get(room_depth, 0.0), 0.1),
		"hero_dps": snappedf(w_hero_dmg / maxf(t, 0.01), 0.01), "src": src, "timeout": r_timeout,
	})
	w_hero_dmg = 0.0

func drive_intermission() -> void:
	set_block(false)
	if rc.IsChoosingAbility or flow.IsTransitioning or hero.IsInputLocked:
		steer(Vector3.ZERO)
		return
	var exits: Array = flow.OpenExits
	if exits.is_empty():
		steer(Vector3.ZERO)
		return
	# Зелья здоровья: при полном здоровье они не подбираются и пропадают при выходе.
	if hero.Health.Current < hero.Health.MaxHealth and gather_frames < POTION_GATHER_LIMIT * 60:
		var p := nearest_potion(1e9)
		if p != null:
			gather_frames += 1
			steer(dir_to(p.global_position))
			return
	exit_frames += 1
	var door: Node3D = nearest(exits)
	var center: Vector3 = flow.CurrentRoom.global_position
	var inward := flat(center - door.global_position).normalized()
	var inside: Vector3 = door.global_position + inward * 2.5
	var target: Vector3 = door.global_position + inward * 0.3
	if exit_frames > EXIT_TELEPORT_AFTER * 60:
		hero.global_position = Vector3(target.x, hero.global_position.y, target.z)
		teleports += 1
		exit_frames = 0
		return
	if flat(inside - hero.global_position).length() > 1.0 and flat(target - hero.global_position).length() > 2.5:
		steer(dir_to(inside))
	else:
		steer(target - hero.global_position)

func nearest_potion(max_dist: float) -> Node3D:
	var best: Node3D = null
	var bd := max_dist
	for p in pickups_root.get_children():
		if p.get("Kind") != 2 or p.is_queued_for_deletion():
			continue
		var d: float = flat(p.global_position - hero.global_position).length()
		if d < bd:
			bd = d
			best = p
	return best

# В бою: здоровья меньше 45% и зелье ближе 12 м — бот идёт к нему, целится и бьёт ближайшего, если тот в досягаемости.
func drive_to_potion_in_fight(t: Node3D, dist: float, aim_point: Vector3) -> bool:
	if hero.Health.Current >= POTION_FIGHT_HP * hero.Health.MaxHealth:
		return false
	var p := nearest_potion(POTION_FIGHT_RANGE)
	if p == null:
		return false
	set_block(false)
	hero.AimAtWorldPoint(aim_point)
	if dist <= (MELEE_REACH if weapon_kind == "melee" else hero.Weapon.Range * 0.9):
		hero.TryAttack()
	steer(dir_to(p.global_position))
	return true

func finish_endless() -> void:
	# Смерть последнего врага комнаты приходит уже после WaveCleared: убийства дописываются в конце.
	for r in rooms:
		r["kills"] = kills_by_wave.get(r["depth"], 0)
		r["killed_hp"] = snappedf(killed_hp_by_wave.get(r["depth"], 0.0), 0.1)
		r["hp_per_s"] = snappedf(r["killed_hp"] / maxf(r["time"], 0.01), 0.01)
	var cleared: int = flow.RoomsCleared
	var res := {
		"mode": "endless", "kit": kit, "style": style, "seed": seed_value, "weapon": weapon_kind,
		"death_depth": room_depth if end_reason == "death" else 0, "rooms_cleared": cleared, "end": end_reason,
		"max_depth": max_depth, "revives": revives, "potions_picked": potions_picked, "heal_total": snappedf(heal_total, 0.1),
		"extra_lives": int(hero.Stats.GetStat(22)), "abilities": taken, "rooms": rooms, "timeouts": timeouts,
		"timeout_left": timeout_left, "unstuck": unstuck_count, "teleports": teleports, "dmg_by_source": dmg_by_source,
		"dmg_by_state": dmg_by_state, "dmg_by_guard": dmg_by_guard,
		"game_s": snappedf(total_frames / 60.0, 0.1), "wall_s": snappedf((Time.get_ticks_msec() - started_msec) / 1000.0, 0.1),
	}
	if style == "spacing":
		res["spacing"] = spacing_counts
		res["dash_mode"] = dash_mode
	var line := JSON.stringify(res)
	print("РЕЗУЛЬТАТ ", line)
	if out_path != "":
		var f := FileAccess.open(out_path, FileAccess.READ_WRITE if FileAccess.file_exists(out_path) else FileAccess.WRITE)
		f.seek_end()
		f.store_line(line)
		f.close()
	if check_mode:
		var all_kills := true
		var got := 0.0
		for r in rooms:
			all_kills = all_kills and r["kills"] > 0
			got += r["dmg_post"]
		var checks := [
			[end_reason == "max_depth" and cleared == max_depth,
				"зачищено %d комнат из %d подряд (исход %s)" % [cleared, max_depth, end_reason]],
			[rooms_entered >= max_depth - 1 and teleports == 0,
				"герой сам прошёл в двери: переходов %d, переносов к двери %d" % [rooms_entered, teleports]],
			[timeouts == 0, "ни одна комната не упёрлась в предел %d с (тайм-аутов %d)" % [WAVE_TIME_LIMIT, timeouts]],
			[all_kills and rooms.size() == max_depth, "в каждой комнате есть убийства (комнат %d)" % rooms.size()],
			[got > 0.0, "урон по герою учтён (%.0f)" % got],
		]
		var fails := 0
		for c in checks:
			print(("PASS " if c[0] else "FAIL ") + c[1])
			if not c[0]:
				fails += 1
		print("ИТОГ: проверок %d, провалов %d" % [checks.size(), fails])
	hero = null
	quit(0)
