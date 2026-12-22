extends SceneTree
# Смерть героя в каждой фазе атаки каждого врага: враг сразу уходит в Idle, дальше нет новых снарядов, кругов,
# рывков и призывов, зоны удара выключены, урона по телу нет. Обработка врагов НЕ выключается (как без заморозки в Main).
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s idle_after_hero_death.gd [-- --enemy=boss]
const ARENA := "res://features/arenas/arena_01.tscn"
const HERO := "res://features/player/hero.tscn"
const CASES := {
	"minion": ["res://features/enemies/skeleton_minion/skeleton_minion.tscn", [["Chase", -1], ["MeleeAttack", 0], ["MeleeAttack", 1], ["MeleeAttack", 2]]],
	"warrior": ["res://features/enemies/warrior/skeleton_warrior.tscn", [["Chase", -1], ["MeleeAttack", 0], ["MeleeAttack", 1], ["MeleeAttack", 2]]],
	"archer": ["res://features/enemies/archer/skeleton_archer.tscn", [["KeepDistance", -1], ["RangedAttack", 0], ["RangedAttack", 1], ["RangedAttack", 2]]],
	"mage": ["res://features/enemies/mage/skeleton_mage.tscn", [["KeepDistance", -1], ["AreaAttack", 0], ["AreaAttack", 1], ["AreaAttack", 2]]],
	"elite": ["res://features/enemies/elite/elite_warrior.tscn", [["DashChase", -1], ["MeleeAttack", 0], ["MeleeAttack", 1], ["MeleeAttack", 2], ["Dash", 0], ["Dash", 1], ["Dash", 2]]],
	"boss": ["res://features/enemies/boss/skeleton_boss.tscn", [["BossChase", -1], ["MeleeAttack", 0], ["MeleeAttack", 1], ["MeleeAttack", 2], ["Dash", 0], ["Dash", 1], ["Dash", 2], ["AreaAttack", 0], ["AreaAttack", 1], ["AreaAttack", 2], ["Summon", 0], ["Summon", 1]]],
}
# Расстояния, на которые герой переставляется по кругу, пока враг не войдёт в нужную фазу.
const DISTANCES := [1.6, 6.5, 9.0, 3.0]
var fails := 0
var checks := 0
var arena_scene: PackedScene
var hero_scene: PackedScene
var enemy_scenes := {}
var summons := 0
var hits_after := 0
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		fails += 1
		print("FAIL ", m)
func _initialize() -> void:
	run.call_deferred()
func on_summon(_s, _c, _p, _r) -> void:
	summons += 1
func on_hit(_d, _p) -> void:
	hits_after += 1
func run() -> void:
	var which := []
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--enemy="): which.append(a.substr(8))
	if which.is_empty(): which = CASES.keys()
	arena_scene = load(ARENA)
	hero_scene = load(HERO)
	for k in which:
		enemy_scenes[k] = load(CASES[k][0])
	for k in which:
		for c in CASES[k][1]:
			await one_case(k, c[0], c[1])
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
func phase_of(e) -> int:
	var st = e.StateMachine.Current
	if st == null: return -2
	if "Phase" in st: return int(st.Phase)
	return -1
func one_case(kind: String, state: String, phase: int) -> void:
	var label := "%s %s/%d" % [kind, state, phase]
	var holder := Node3D.new()
	root.add_child(holder)
	holder.add_child(arena_scene.instantiate())
	var hero = hero_scene.instantiate()
	holder.add_child(hero)
	hero.set("_aimDeadZone", 100000)
	hero.global_position = Vector3(0, 0, 4)
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	var e = enemy_scenes[kind].instantiate()
	e.position = Vector3(0, 0, -2)
	e.Setup(hero)
	holder.add_child(e)
	summons = 0
	e.SummonRequested.connect(on_summon)
	# Ждём нужное состояние и фазу, переставляя героя.
	var found := false
	var dir := Vector3(0, 0, 1)
	for f in 60 * 60:
		if f % 150 == 0:
			var d: float = DISTANCES[(f / 150) % DISTANCES.size()]
			var p: Vector3 = e.global_position + dir * d
			p.x = clamp(p.x, -17, 17); p.z = clamp(p.z, -17, 17)
			hero.global_position = p
			hero.velocity = Vector3.ZERO
		await physics_frame
		var cur = e.StateMachine.Current
		if cur != null and String(cur.name) == state and (phase < 0 or phase_of(e) == phase):
			found = true
			break
	ok(found, "%s: враг вошёл в фазу" % label)
	if not found:
		holder.queue_free()
		await physics_frame
		return
	var summon_state = e.StateMachine.get_node_or_null("Summon")
	var summons_requested_before: int = summon_state.SummonsRequested if summon_state != null else 0
	# Снимок мира: всё, что враг положит в мир после смерти героя, — новые дети корня.
	var before := {}
	for n in root.get_children(): before[n] = true
	hero.Health.TakeDamage(1e12)
	ok(hero.IsDead, "%s: герой мёртв" % label)
	hits_after = 0
	hero.get_node("HurtboxComponent").HitTaken.connect(on_hit)
	await physics_frame
	await physics_frame
	ok(String(e.StateMachine.Current.name) == "Idle", "%s: враг в Idle (%s)" % [label, e.StateMachine.Current.name])
	var hitbox_on := false
	var dash_on := false
	var in_dash := 0
	var non_idle := 0
	var pos0: Vector3 = e.global_position
	for f in 300:
		await physics_frame
		if e.Hitbox.monitoring: hitbox_on = true
		var dh = e.get_node_or_null("DashHitbox")
		if dh != null and dh.monitoring: dash_on = true
		if String(e.StateMachine.Current.name) != "Idle": non_idle += 1
	var new_nodes := []
	for n in root.get_children():
		if not before.has(n): new_nodes.append(String(n.name))
	ok(non_idle == 0, "%s: 5 с только Idle (кадров не в Idle: %d)" % [label, non_idle])
	ok(new_nodes.is_empty(), "%s: новых снарядов и кругов нет (%s)" % [label, ", ".join(new_nodes)])
	ok(not hitbox_on and not dash_on, "%s: зоны удара и рывка выключены" % [label])
	var sreq: int = summon_state.SummonsRequested if summon_state != null else 0
	ok(summons == 0 or sreq == summons_requested_before, "%s: призывов после смерти нет (сигналов %d, просьб %d→%d)" % [label, summons, summons_requested_before, sreq])
	ok(e.global_position.distance_to(pos0) < 0.3, "%s: враг стоит (сдвиг %.2f м)" % [label, e.global_position.distance_to(pos0)])
	print("   урон по герою после смерти (попаданий в зону): %d" % hits_after)
	holder.queue_free()
	await physics_frame
	await physics_frame
