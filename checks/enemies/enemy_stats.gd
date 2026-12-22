extends SceneTree
# Скорость бега, броня и здоровье каждого врага после переноса скорости в EnemyDef.
var fails := 0
var checks := 0
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		fails += 1
		print("FAIL ", m)
func _initialize() -> void:
	run.call_deferred()
func run() -> void:
	var expect := {
		"res://features/enemies/skeleton_minion/skeleton_minion.tscn": [5.0, 5.0, 40.0, 1.0],
		"res://features/enemies/warrior/skeleton_warrior.tscn": [3.0, 5.0, 140.0, 1.0],
		"res://features/enemies/archer/skeleton_archer.tscn": [5.0, 5.0, 30.0, 1.0],
		"res://features/enemies/mage/skeleton_mage.tscn": [3.5, 5.0, 20.0, 1.0],
		"res://features/enemies/elite/elite_warrior.tscn": [3.8, 5.0, 400.0, 1.0],
		"res://features/enemies/boss/skeleton_boss.tscn": [3.6, 10.0, 1400.0, 1.0],
	}
	var holder := Node3D.new()
	root.add_child(holder)
	for path in expect:
		var sc: PackedScene = load(path)
		var e = sc.instantiate()
		holder.add_child(e)
		await physics_frame
		var ex: Array = expect[path]
		var ms: float = e.Stats.GetStat(15)
		var ar: float = e.Stats.GetStat(14)
		ok(is_equal_approx(ms, ex[0]) and is_equal_approx(ar, ex[1]) and is_equal_approx(e.Health.MaxHealth, ex[2]) and is_equal_approx(e.Stats.GetStat(16), ex[3]) and is_equal_approx(e.MoveSpeed, ex[0]),
			"%s: скорость %.2f броня %.1f HP %.0f скорость атаки %.2f" % [path.get_file(), ms, ar, e.Health.MaxHealth, e.Stats.GetStat(16)])
		e.queue_free()
		await physics_frame
	print("ИТОГ: проверок %d, провалов %d" % [checks, fails])
	quit(1 if fails > 0 else 0)
