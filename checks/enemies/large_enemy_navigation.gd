extends SceneTree
# Навигация крупных врагов на arena_01: цель переставляется по точкам за препятствиями, враг должен дойти.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s large_enemy_navigation.gd [-- --enemy=elite|boss|warrior]
const ARENA := "res://features/arenas/arena_01.tscn"
const SCENES := {
	"minion": "res://features/enemies/skeleton_minion/skeleton_minion.tscn",
	"warrior": "res://features/enemies/warrior/skeleton_warrior.tscn",
	"elite": "res://features/enemies/elite/elite_warrior.tscn",
	"boss": "res://features/enemies/boss/skeleton_boss.tscn",
}
const START := Vector3(0, 0, -14)
const POINTS := [
	Vector3(0, 0, -6.5), Vector3(-8, 0, -9), Vector3(-8, 0, -2.5), Vector3(-14, 0, 2), Vector3(-8, 0, 12.5),
	Vector3(-8, 0, 5.5), Vector3(0, 0, 13.5), Vector3(0, 0, 6.5), Vector3(8, 0, 12.5), Vector3(8, 0, 5.5),
	Vector3(14, 0, 2), Vector3(8, 0, 2), Vector3(9, 0, -10.5), Vector3(9, 0, -3.5), Vector3(19, 0, -19),
	Vector3(-19, 0, 19), Vector3(19, 0, 19), Vector3(-19, 0, -19), Vector3(0, 0, 0),
]
const LEG_LIMIT := 25.0   # с на один отрезок
const STUCK_WINDOW := 60  # кадров без сдвига
const STUCK_EPS := 0.2    # м за окно
var fails := 0
var checks := 0
var arena_scene: PackedScene
var bake_radius := 0.0
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		fails += 1
		print("FAIL ", m)
func _initialize() -> void:
	run.call_deferred()
func hdist(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()
func run() -> void:
	var which := []
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--enemy="): which.append(a.substr(8))
		if a.begins_with("--bake="): bake_radius = float(a.substr(7))
	if which.is_empty(): which = ["warrior", "elite", "boss"]
	arena_scene = load(ARENA)
	for kind in which:
		await test_enemy(kind)
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
func test_enemy(kind: String) -> void:
	var holder := Node3D.new()
	root.add_child(holder)
	var arena = arena_scene.instantiate()
	holder.add_child(arena)
	if bake_radius > 0.0:
		var reg: NavigationRegion3D = arena.get_node("NavigationRegion3D")
		var nm: NavigationMesh = reg.navigation_mesh.duplicate()
		nm.agent_radius = bake_radius
		reg.navigation_mesh = nm
		reg.bake_navigation_mesh(false)
		print("  перепечено под радиус ", bake_radius, ", вершин ", nm.get_vertices().size())
		for k in 3: await physics_frame
	var target := Node3D.new()
	target.name = "Target"
	holder.add_child(target)
	target.global_position = POINTS[0]
	var sc: PackedScene = load(SCENES[kind])
	var e = sc.instantiate()
	e.position = START
	e.Setup(target)
	holder.add_child(e)
	var reach: float = e.Def.AttackRange + 0.6
	var worst_stuck := 0
	var stuck_total := 0
	var legs_failed := 0
	var hist := []
	for i in POINTS.size():
		target.global_position = POINTS[i]
		var t := 0
		var arrived := false
		var run_stuck := 0
		while t < int(LEG_LIMIT * 60):
			await physics_frame
			t += 1
			var p: Vector3 = e.global_position
			hist.append(p)
			if hist.size() > STUCK_WINDOW: hist.pop_front()
			if hdist(p, target.global_position) <= reach:
				arrived = true
				break
			var st: String = e.StateMachine.Current.name
			var chasing := st == "Chase" or st == "DashChase" or st == "BossChase"
			if chasing and hist.size() == STUCK_WINDOW and hdist(hist[0], p) < STUCK_EPS:
				run_stuck += 1
				stuck_total += 1
				worst_stuck = max(worst_stuck, run_stuck)
			else:
				run_stuck = 0
		if not arrived:
			legs_failed += 1
			print("  %s: отрезок %d → %s НЕ дошёл, стоит в %s, состояние %s" % [kind, i, POINTS[i], e.global_position, e.StateMachine.Current.name])
		else:
			print("  %s: отрезок %d → %s дошёл за %.1f с" % [kind, i, POINTS[i], t / 60.0])
		# Отдышаться: выйти из атаки рядом с целью, чтобы следующий отрезок начинался с погони.
		target.global_position = e.global_position + Vector3(0, 0, 0.01)
		for k in 30: await physics_frame
	ok(legs_failed == 0, "%s: дошёл до всех %d точек (не дошёл до %d)" % [kind, POINTS.size(), legs_failed])
	ok(worst_stuck < 120, "%s: дольше всего стоял в погоне без сдвига %.1f с (порог 2 с), всего %.1f с" % [kind, (worst_stuck + STUCK_WINDOW) / 60.0 if worst_stuck > 0 else 0.0, stuck_total / 60.0])
	holder.queue_free()
	await physics_frame
	await physics_frame
