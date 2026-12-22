extends SceneTree
# Шаг 8, пачка 2: события оружия героя поднимаются в RunController (main.tscn). Стартовое оружие подцеплено
# к событиям боя захода сразу, до первой смены оружия: первый удар по врагу волны 1 даёт «попадание оружием»
# или «выпущен снаряд».
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s combat_events_relay.gd

var failures := 0
var checks := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var packed: PackedScene = load("res://app/main.tscn")
	var scene := packed.instantiate()
	root.add_child(scene)
	current_scene = scene
	for i in 5: await physics_frame
	var rc = scene.get_node("Run")
	var hero = scene.get_node("Hero")

	var probe = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(probe)
	probe.Watch(rc)
	print("оружие ", hero.Weapon.Def.Id)
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await physics_frame
	rc.StartNextWave()
	var got := false
	for i in 60 * 20:
		var en = null
		for c in scene.get_tree().get_nodes_in_group("enemies"):
			en = c
			break
		if en != null and not hero.Weapon.IsBusy:
			hero.global_position = en.global_position + Vector3(0, 0, 1.5)
			hero.AimAtWorldPoint(en.global_position)
			hero.TryAttack()
		if probe.WeaponHits > 0 or probe.Launched > 0:
			got = true
			break
		await physics_frame
	ok(got, "события стартового оружия дошли до RunController: попаданий %d, снарядов %d" % [probe.WeaponHits, probe.Launched])
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
