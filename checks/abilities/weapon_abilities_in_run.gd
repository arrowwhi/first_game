extends SceneTree

# Шаг 8, пачка 2, в главной сцене: новые карточки на экране выбора (только под оружие героя: меч и лук),
# события оружия и щита идут из RunController, полный заход ботом (герой бьёт врагов сам, остальное добивается),
# сброс при перезапуске.
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const SCENE := "res://app/main.tscn"
const NEW_IDS := ["wide_swing", "knockback", "shield_thorns", "pierce", "ricochet", "magic_area", "chain_lightning"]
const PREFER := ["wide_swing", "knockback", "pierce", "ricochet", "shield_thorns", "split_arrow"]
var failures := 0
var checks := 0
var shots_dir := ""
var packed: PackedScene

func _initialize() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--shots="):
			shots_dir = arg.substr(8)
	run.call_deferred()

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func frames(n: int) -> void:
	for i in n:
		await physics_frame

func wait_until(cond: Callable, limit: int) -> bool:
	for i in limit:
		if cond.call():
			return true
		await physics_frame
	return cond.call()

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	img.save_png(path)
	print("  SHOT ", path)

var scene: Node
var rc: Node
var hud: Node
var hero: Node
var ab: Node
var helper: Node
var screen: Node
var keep_hero = null
var won := 0

func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead and keep_hero.Health.MaxHealth < 1e8:
		keep_hero.Health.SetMaxHealth(1e9)
		keep_hero.Health.Restore()
	return false

func bind() -> void:
	scene = current_scene
	rc = scene.get_node("Run")
	hud = scene.get_node("HudRoot")
	hero = scene.get_node("Hero")
	ab = rc.Abilities
	screen = hud.find_child("AbilityChoiceScreen", true, false)
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	helper.Watch(rc)
	helper.WatchShots(rc)
	scene.get_node("Pickups").process_mode = Node.PROCESS_MODE_DISABLED
	rc.RunWon.connect(func(): won += 1)

func load_main(ability_seed: int) -> void:
	var old := current_scene
	if old != null:
		old.queue_free()
		await process_frame
	var inst := packed.instantiate()
	inst.get_node("Run").set("_abilitySeed", ability_seed)
	inst.set("_lootSeed", 7)
	# set() молча ничего не делает, если поля нет: переименование поля должно уронить проверку.
	ok(inst.get_node("Run").get("_abilitySeed") == ability_seed and inst.get("_lootSeed") == 7, "зёрна способностей и добычи поставлены")
	root.add_child(inst)
	current_scene = inst
	await frames(5)
	bind()

var offered := {}
var shot_cards := false

func finish_choices() -> Array:
	var taken := []
	while rc.IsChoosingAbility:
		var ids := []
		for d in rc.CurrentChoice:
			ids.append(d.Id)
			offered[d.Id] = offered.get(d.Id, 0) + 1
		var new_here := ids.filter(func(i): return NEW_IDS.has(i))
		if not shot_cards and new_here.size() >= 1:
			shot_cards = true
			await frames(2)
			await shot("b2_choice_cards")
		var pick: String = ids[0]
		for p in PREFER:
			if ids.has(p):
				pick = p
				break
		if pick == "extra_life" and ids.size() > 1:
			pick = ids[1]
		rc.ChooseAbility(pick)
		taken.append(pick)
		await frames(1)
	return taken

func alive() -> Array:
	var res := []
	for e in scene.get_tree().get_nodes_in_group("enemies"):
		if not e.IsDead:
			res.append(e)
	return res

# Волна: герой сам бьёт ближайшего (меч вблизи, лук издали, смена раз в 3 с), через 12 с остальных добиваем.
func fight_wave() -> void:
	var t := 0
	while rc.State == 1 and t < 60 * 90:
		var list := alive()
		if t < 60 * 12 and list.size() > 0:
			var e = list[0]
			var best := 1e9
			for c in list:
				var d: float = (c.global_position - hero.global_position).length()
				if d < best:
					best = d
					e = c
			if t % 180 == 0:
				hero.SwapWeapon()
			if hero.Weapon.Def.Id == "sword" and best > 2.0:
				var away: Vector3 = hero.global_position - e.global_position
				away.y = 0
				hero.global_position = Vector3(e.global_position.x, 0, e.global_position.z) + away.normalized() * 1.7
			if not hero.Weapon.IsBusy:
				hero.AimAtWorldPoint(e.global_position + Vector3(0, 1, 0))
				hero.TryAttack()
		elif t >= 60 * 12:
			for e in list:
				e.Health.TakeDamage(1e7)
		await physics_frame
		t += 1
	await frames(2)

func run() -> void:
	root.size = Vector2i(1152, 648)
	packed = load(SCENE)
	await load_main(11)
	keep_hero = hero
	# Шаг 13: новый профиль — воин с мечом и щитом. Сценарий проверяет способности под меч и лук сразу:
	# лук ставится во второй слот героя напрямую (как оружие в тестовых сценах), профиль не меняется.
	hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
	ok(hero.GetWeapon(0).Def.Id == "sword" and hero.GetWeapon(1).Def.Id == "bow", "у героя меч и лук")
	var all_taken := []
	all_taken.append_array(await finish_choices())
	rc.StartNextWave()
	for wave in range(1, 11):
		await fight_wave()
		ok(rc.State == 2 or rc.State == 3, "волна %d пройдена (состояние %d)" % [wave, rc.State])
		if rc.State == 2:
			all_taken.append_array(await finish_choices())
			rc.StartNextWave()
			await frames(1)
	await frames(60)
	ok(won == 1 and rc.State == 3, "победа: RunWon %d" % won)
	print("  взято: ", all_taken)
	print("  предлагалось: ", offered)
	var melee_ranged := ["wide_swing", "knockback", "shield_thorns", "pierce", "ricochet"]
	ok(melee_ranged.filter(func(i): return offered.has(i)).size() >= 4, "новые карточки ближнего и дальнего боя предлагались")
	ok(not offered.has("magic_area") and not offered.has("chain_lightning"), "магические без посоха не предлагались")
	var new_taken := all_taken.filter(func(i): return NEW_IDS.has(i))
	ok(new_taken.size() >= 3, "взяты новые: %s" % [new_taken])
	ok(helper.WeaponHits > 20 and helper.Launched > 5 and helper.Shots > 5, "события захода из RunController: попаданий оружием %d, снарядов %d, выстрелов %d" % [helper.WeaponHits, helper.Launched, helper.Shots])
	if all_taken.has("knockback"):
		ok(helper.Number(ab, "knockback", "KnockCount") > 0, "отбрасывание сработало в заходе: %d" % helper.Number(ab, "knockback", "KnockCount"))
	if all_taken.has("wide_swing"):
		var sw = hero.GetWeapon(0)
		ok(sw.ArcScale > 1.0, "широкий замах на мече: ×%.2f" % sw.ArcScale)

	print("== Перезапуск")
	var old := scene
	hud.emit_signal("RestartRequested")
	await frames(5)
	ok(current_scene != old and not is_instance_valid(old), "сцена перезагружена")
	bind()
	var sum := 0
	for d in load("res://data/abilities/ability_pool.tres").Abilities:
		sum += ab.TimesTaken(d.Id)
	ok(sum == 0 and hero.GetWeapon(0).ArcScale == 1.0 and NEW_IDS.all(func(i): return helper.EffectType(ab, i) == ""), "взятий 0, эффектов нет, меч ×1")
	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	keep_hero = null
	quit(1 if failures > 0 else 0)
