extends SceneTree

# Шаг 8, пачка 1, в главной сцене: второй выбор применяемой перед волной 4, клавиша E, HUD с двумя применяемыми,
# карточка усиления, сброс способностей, усилений и замедлений при перезапуске.
# Проба: features/dev_tools/probes/AbilityProbe.cs.
# godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]

const SCENE := "res://app/main.tscn"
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

func near(a: float, b: float, eps := 1e-3) -> bool:
	return abs(a - b) <= eps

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

func alive_enemies(s: Node) -> Array:
	var res := []
	for e in s.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

var scene: Node
var rc: Node
var hud: Node
var hero: Node
var ab: Node
var helper: Node
var screen: Node
var slots: Node

func def(id: String) -> Resource:
	return load("res://data/abilities/%s.tres" % id)

func bind() -> void:
	scene = current_scene
	rc = scene.get_node("Run")
	hud = scene.get_node("HudRoot")
	hero = scene.get_node("Hero")
	ab = rc.Abilities
	screen = hud.find_child("AbilityChoiceScreen", true, false)
	slots = hud.find_child("AbilitySlotsBar", true, false)
	helper = load("res://features/dev_tools/probes/AbilityProbe.cs").new()
	scene.add_child(helper)
	scene.get_node("Pickups").process_mode = Node.PROCESS_MODE_DISABLED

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

func choice_ids() -> Array:
	var ids := []
	for d in rc.CurrentChoice:
		ids.append(d.Id)
	return ids

func choose(prefer: Array) -> String:
	var ids := choice_ids()
	for p in prefer:
		if ids.has(p):
			rc.ChooseAbility(p)
			return p
	rc.ChooseAbility(ids[0])
	return ids[0]

func finish_choices(prefer: Array) -> Array:
	var taken := []
	while rc.IsChoosingAbility:
		taken.append(choose(prefer))
		await frames(1)
	return taken

func clear_wave_by_force() -> void:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		for e in alive_enemies(scene):
			e.get_node("HealthComponent").TakeDamage(1000000.0)
		await physics_frame
		guard += 1
	await frames(2)

func press_action(action: String) -> void:
	var ev := InputEventAction.new()
	ev.action = action
	ev.pressed = true
	Input.parse_input_event(ev)
	await process_frame
	var up := InputEventAction.new()
	up.action = action
	up.pressed = false
	Input.parse_input_event(up)
	await process_frame

var run_lost := 0

func run() -> void:
	root.size = Vector2i(1152, 648)
	packed = load(SCENE)
	await load_main(3)
	rc.connect("RunLost", func(): run_lost += 1)

	print("== Выбор применяемой перед волной 1")
	ok(rc.State == 2 and rc.CurrentWave == 0 and rc.IsChoosingAbility and rc.ChoiceKind == 1, "перерыв перед волной 1, выбор применяемой")
	var first_offer := choice_ids()
	ok(first_offer.size() == 3 and first_offer.all(func(id): return def(id).Kind == 2), "3 применяемых из 4: %s" % [first_offer])
	await frames(2)
	ok(screen.visible and screen.VisibleCardCount == 3, "экран выбора: карточек %d" % screen.VisibleCardCount)
	var first: String = choose(["whirlwind", "fireball", "heal", "ice_wave"])
	await frames(1)
	ok(ab.GetSlotDef(0).Id == first and ab.GetSlotDef(1) == null, "в Q «%s», E пуст" % first)
	ok(not rc.IsChoosingAbility and not screen.visible, "выбор окончен, экран скрыт")

	print("== Волны 1–3")
	var picks := []
	var ups_seen := []
	for w in [1, 2, 3]:
		rc.StartNextWave()
		await frames(2)
		ok(rc.State == 1 and rc.CurrentWave == w, "волна %d" % w)
		await clear_wave_by_force()
		ok(rc.State == 2 and rc.CurrentWave == w, "волна %d пройдена" % w)
		if w < 3:
			for id in choice_ids():
				if def(id).Kind == 3:
					ups_seen.append(id)
			picks.append_array(await finish_choices(["%s_damage" % first, "%s_power" % first]))
	print("   взято в перерывах: ", picks, ", усиления в предложениях: ", ups_seen)
	ok(ups_seen.all(func(id): return def(id).Upgrades == first), "в обычных выборах только усиления взятой применяемой")

	print("== Второй выбор применяемой перед волной 4")
	ok(rc.IsChoosingAbility and rc.ChoiceKind == 1, "после волны 3 первым идёт выбор применяемой")
	var second_offer := choice_ids()
	ok(second_offer.size() == 3 and not second_offer.has(first) and second_offer.all(func(id): return def(id).Kind == 2), "до трёх вариантов, взятой нет: %s" % [second_offer])
	await frames(2)
	ok(screen.visible and screen.VisibleCardCount == 3 and screen.Title == "Выберите способность (Q/E)", "экран: «%s», карточек %d" % [screen.Title, screen.VisibleCardCount])
	var titles := []
	for i in 3:
		titles.append(screen.GetCard(i).Title)
	print("   карточки: ", titles)
	await shot("b1_second_active_choice")
	var second: String = choose(["ice_wave", "whirlwind", "fireball"])
	await frames(1)
	ok(ab.GetSlotDef(0).Id == first and ab.GetSlotDef(1).Id == second, "Q «%s», E «%s»" % [first, second])
	ok(helper.ActiveOfferIds(ab).is_empty(), "больше применяемых не предлагается")

	print("== Обычный выбор после волны 3: карточка усиления")
	ok(rc.IsChoosingAbility and rc.ChoiceKind == 2, "следом обычный выбор")
	var regular := choice_ids()
	print("   варианты: ", regular)
	var up_card := -1
	for i in regular.size():
		if def(regular[i]).Kind == 3:
			up_card = i
	if up_card < 0:
		# Усиление не выпало в этом предложении: проверяем карточку на подменённом выборе тем же путём показа.
		print("   усиления в предложении нет — показ карточки проверяется напрямую")
		screen.GetCard(0).Display(def("ice_wave_duration"), 1, "Ледяная волна")
		up_card = 0
	await frames(2)
	var card = screen.GetCard(up_card)
	var up_def := def(card.AbilityId)
	var target_name: String = def(up_def.Upgrades).DisplayName
	ok(card.UpgradeText == "Усиление: %s" % target_name, "карточка «%s»: «%s»" % [card.Title, card.UpgradeText])
	ok(up_def.MaxTakes == 1 or card.TakenText.begins_with("Взято "), "счёт: «%s»" % card.TakenText)
	# Текст не вылезает за карточку: низ содержимого внутри кнопки.
	var content: Control = card.get_node("Content")
	ok(content.get_combined_minimum_size().y <= card.size.y - 24.0 + 0.5, "содержимое %.0f по высоте при карточке %.0f" % [content.get_combined_minimum_size().y, card.size.y])
	await shot("b1_upgrade_card")
	await finish_choices(["%s_area" % second, "%s_damage" % second])

	print("== HUD и клавиша E")
	await frames(2)
	ok(slots.GetSlotName(0) == def(first).DisplayName and slots.GetSlotName(1) == def(second).DisplayName, "HUD: Q «%s», E «%s»" % [slots.GetSlotName(0), slots.GetSlotName(1)])
	rc.StartNextWave()
	await frames(2)
	ok(rc.State == 1 and rc.CurrentWave == 4, "волна 4")
	await wait_until(func(): return alive_enemies(scene).size() > 0, 900)
	var enemy = alive_enemies(scene)[0]
	hero.Health.InvulnerableFor(3.0)
	hero.global_position = enemy.global_position + Vector3(2.5, 0, 0)
	await frames(2)
	enemy = alive_enemies(scene)[0]
	hero.Mana.Refill()
	var m0: float = hero.Mana.Current
	var cost: float = ab.GetManaCost(1)
	hero.AimAtWorldPoint(enemy.global_position)
	await press_action("ability_2")
	ok(abs(m0 - hero.Mana.Current - cost) < 0.2 and ab.GetCooldownLeft(1) > 0.0, "E применила «%s»: мана −%.2f (цена %.2f), перезарядка %.2f" % [second, m0 - hero.Mana.Current, cost, ab.GetCooldownLeft(1)])
	await frames(3)
	await shot("b1_hud_two_actives")
	m0 = hero.Mana.Current
	await press_action("ability_2")
	ok(hero.Mana.Current <= m0 + 0.5 and ab.GetCooldownLeft(1) > 0.0, "повторное E в перезарядке не тратит ману")
	if second == "ice_wave":
		await frames(3)
		var slowed := 0
		for e in alive_enemies(scene):
			slowed += helper.SlowCount(e.Stats)
		ok(slowed >= 1, "в заходе волна замедлила врагов: %d" % slowed)

	print("== Перезапуск сбрасывает способности, усиления и замедления")
	await wait_until(func(): return not hero.Health.IsInvulnerable, 400)
	hero.Health.TakeDamage(hero.Health.Current + 1.0)
	await frames(2)
	ok(hero.IsDead and run_lost == 1 and rc.State == 4, "поражение")
	var old := scene
	hud.emit_signal("RestartRequested")
	await frames(5)
	ok(current_scene != old and not is_instance_valid(old), "сцена перезагружена")
	bind()
	var pool = load("res://data/abilities/ability_pool.tres")
	var sum := 0
	for d in pool.Abilities:
		sum += ab.TimesTaken(d.Id)
	ok(sum == 0 and ab.GetSlotDef(0) == null and ab.GetSlotDef(1) == null, "взятий 0, слоты пусты")
	ok(helper.EffectType(ab, first) == "" and helper.EffectType(ab, second) == "", "эффектов нет")
	var any_slow := 0
	for e in scene.get_node("Enemies").get_children():
		any_slow += helper.SlowCount(e.Stats)
	ok(any_slow == 0 and scene.get_node("Enemies").get_child_count() == 0, "врагов и замедлений нет")
	ok(rc.IsChoosingAbility and rc.ChoiceKind == 1 and choice_ids().size() == 3, "снова выбор применяемой перед волной 1: %s" % [choice_ids()])

	print("== Испорченный Param числового усиления (ревью PR #64)")
	# Ресурсы из load() общие: подменяем Param до перезагрузки сцены, чтобы его увидела и проверка набора при Setup.
	var broken := ["whirlwind_damage", "whirlwind_area", "whirlwind_cooldown"]
	var saved := {}
	for id in broken:
		saved[id] = def(id).Param
		def(id).Param = 6
	print("   ОЖИДАЕМЫЕ ERROR ниже: 3 при загрузке набора (Param = 6) и 1 на взятие испорченного усиления")
	await load_main(3)
	ok(choose(["whirlwind"]) == "whirlwind", "взят вихрь")
	await frames(1)
	var broken_taken := ""
	for w in range(1, 10):
		if broken_taken != "":
			break
		rc.StartNextWave()
		await frames(2)
		await clear_wave_by_force()
		while rc.IsChoosingAbility:
			await frames(2)
			var ids := choice_ids()
			var pick := -1
			for i in ids.size():
				if broken.has(ids[i]) and broken_taken == "":
					pick = i
			if pick >= 0:
				broken_taken = ids[pick]
				var before_wave: int = rc.CurrentWave
				screen.GetCard(pick).emit_signal("Clicked", broken_taken)
				await frames(2)
				ok(ab.TimesTaken(broken_taken) == 1, "%s (Param = 6) взят щелчком карточки: %d" % [broken_taken, ab.TimesTaken(broken_taken)])
				ok(helper.UpgradeEntries(ab, "whirlwind") == 0 and near(helper.ManaCost(ab, "whirlwind"), 15.0) and near(helper.Cooldown(ab, "whirlwind"), 3.5), "усиление не действует: долей %d, цена %.2f, КД %.2f" % [helper.UpgradeEntries(ab, "whirlwind"), helper.ManaCost(ab, "whirlwind"), helper.Cooldown(ab, "whirlwind")])
				ok(rc.CurrentWave == before_wave and (not rc.IsChoosingAbility or rc.ChoiceKind == 1), "выбор не завис: идёт дальше (выбор %s, экран %s)" % [rc.IsChoosingAbility, screen.visible])
			else:
				choose(["crit_chance", "armor"])
				await frames(1)
	ok(broken_taken != "", "испорченное усиление выпало в предложении после волны %d: %s" % [rc.CurrentWave, broken_taken])
	await finish_choices(["ice_wave", "heal", "fireball", "crit_chance"])
	if rc.State == 2:
		rc.StartNextWave()
		await frames(2)
		ok(rc.State == 1, "следующая волна началась")
	for id in broken:
		def(id).Param = saved[id]

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)
