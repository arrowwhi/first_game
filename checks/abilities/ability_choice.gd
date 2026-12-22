extends SceneTree

# Шаг 8: выбор способностей в главной сцене, Q в бою, полный заход, перезапуск.
# godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл> [-- --shots=<папка>]
const Mouse := preload("res://checks/common/mouse.gd")

const SCENE := "res://app/main.tscn"
var failures := 0
var checks := 0
var shots_dir := ""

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

func shot(name: String) -> void:
	if shots_dir == "":
		return
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	var path := shots_dir.path_join(name + ".png")
	img.save_png(path)
	print("  SHOT ", path)

func action(name: String) -> void:
	var ev := InputEventAction.new()
	ev.action = name
	ev.pressed = true
	Input.parse_input_event(ev)
	await process_frame
	var up := InputEventAction.new()
	up.action = name
	up.pressed = false
	Input.parse_input_event(up)
	await process_frame

func click_at(pos: Vector2) -> void:
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		ev.position = Mouse.to_window(root, pos)
		ev.global_position = ev.position
		Input.parse_input_event(ev)
		await process_frame
		await physics_frame

func inside_viewport(c: Control) -> bool:
	return root.get_visible_rect().encloses(c.get_global_rect())

func alive_enemies(s: Node) -> Array:
	var res := []
	for e in s.get_node("Enemies").get_children():
		var h = e.get_node_or_null("HealthComponent")
		if h != null and not h.IsDead:
			res.append(e)
	return res

func kill_alive(s: Node) -> void:
	for e in alive_enemies(s):
		e.get_node("HealthComponent").TakeDamage(1000000.0)

var swings := 0
func on_swing() -> void:
	swings += 1

var scene: Node
var rc: Node
var hud: Node
var hero: Node
var ab: Node
var screen: Node

func bind() -> void:
	scene = current_scene
	rc = scene.get_node("Run")
	hud = scene.get_node("HudRoot")
	hero = scene.get_node("Hero")
	ab = rc.Abilities
	screen = hud.get_node("%AbilityChoiceScreen")

func choice_ids() -> Array:
	var ids := []
	for d in rc.CurrentChoice:
		ids.append(d.Id)
	return ids

func card_ids() -> Array:
	var ids := []
	for i in 3:
		var c = screen.GetCard(i)
		if c.visible:
			ids.append(c.AbilityId)
	return ids

# Проходит текущую волну: добивает врагов, пока волна идёт.
func clear_wave() -> void:
	var guard := 0
	while rc.State == 1 and guard < 3600:
		kill_alive(scene)
		await physics_frame
		guard += 1
	await frames(2)

func run() -> void:
	root.size = Vector2i(1152, 648)
	# Шаг 8, этап 2: набор вырос; сценарий проверяет выбор на прежних трёх способностях — набор из них подменяется
	# до входа сцены в дерево (до StartRun). После перезапуска сцена грузится с настоящим набором.
	var packed: PackedScene = load(SCENE)
	var inst := packed.instantiate()
	var legacy = load("res://data/abilities/ability_pool.tres").duplicate()
	var arr = legacy.Abilities.duplicate()
	arr.clear()
	for id in ["fireball", "crit_chance", "split_arrow"]:
		arr.append(load("res://data/abilities/%s.tres" % id))
	legacy.Abilities = arr
	inst.get_node("Run/Abilities").set("_pool", legacy)
	root.add_child(inst)
	current_scene = inst
	await frames(5)
	bind()
	hero.Health.SetMaxHealth(1000000.0)
	hero.Health.Restore()
	# Шаг 13: новый профиль — воин с мечом и щитом, лука в нём нет. Выбор проверяется на паре «меч и лук»:
	# лук ставится во второй слот героя напрямую, как дальше в сценарии посох.
	hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
	var inter: Control = hud.get_node("%IntermissionPanel")
	var next_btn: Button = hud.get_node("%NextWaveButton")
	var wave_label: Label = hud.get_node("%WaveLabel")

	# ---------- Раскладка HUD ----------
	print("== Раскладка HUD")
	var mana_bar: Control = hud.get_node("%ManaBar")
	var slots_bar: Control = hud.get_node("%AbilitySlotsBar")
	var rects := {
		"HP": hud.get_node("%HealthBar").get_global_rect(),
		"Щит": hud.get_node("%ShieldBar").get_global_rect(),
		"Оружие": hud.get_node("%WeaponSlotsBar").get_global_rect(),
		"Волна": hud.get_node("%WaveCounter").get_global_rect(),
		"Мана": mana_bar.get_global_rect(),
		"Q/E": slots_bar.get_global_rect(),
	}
	ok(mana_bar.visible and slots_bar.visible and inside_viewport(mana_bar) and inside_viewport(slots_bar), "полоска маны и Q/E видны и в окне: %s, %s" % [rects["Мана"], rects["Q/E"]])
	var overlaps := []
	for a in ["Мана", "Q/E"]:
		for b in rects.keys():
			if a != b and rects[a].intersects(rects[b]):
				overlaps.append(a + "×" + b)
	ok(overlaps.is_empty(), "новые виджеты ни с чем не пересекаются %s" % [overlaps])

	# ---------- Выбор перед волной 1 ----------
	print("== Перед волной 1: выбор применяемой")
	ok(rc.State == 2 and rc.CurrentWave == 0, "старт: перерыв перед волной 1 (State %d, волна %d)" % [rc.State, rc.CurrentWave])
	ok(rc.IsChoosingAbility and rc.ChoiceKind == 1, "идёт выбор применяемой")
	ok(choice_ids() == ["fireball"], "варианты: %s" % [choice_ids()])
	ok(screen.visible and screen.Title == "Выберите способность (Q/E)" and screen.VisibleCardCount == 1, "экран: «%s», карточек %d" % [screen.Title, screen.VisibleCardCount])
	ok(screen.GetCard(0).Title == "Огненный шар", "карточка: " + screen.GetCard(0).Title)
	ok(not inter.visible, "панели «Дальше» нет")
	ok(not wave_label.visible, "строка волны скрыта до волны 1")
	ok(scene.get_node("Enemies").get_child_count() == 0, "врагов нет")
	await frames(2)
	await shot("01_choice_active")
	rc.StartNextWave()
	next_btn.pressed.emit()
	await frames(2)
	ok(rc.State == 2 and rc.CurrentWave == 0, "«Дальше» во время выбора не начинает волну")
	# Щелчок мимо карточки (по затемнению) в игру не проходит.
	hero.Weapon.AttackStarted.connect(on_swing)
	swings = 0
	await click_at(Vector2(60, 400))
	await frames(2)
	ok(swings == 0, "щелчок по затемнению не даёт взмаха")
	# Мышью по карточке.
	var card0: Button = screen.GetCard(0)
	ok(inside_viewport(card0), "карточка в окне: %s" % card0.get_global_rect())
	var clicked := [0]
	card0.pressed.connect(func(): clicked[0] += 1)
	await click_at(card0.get_global_rect().get_center())
	await frames(2)
	ok(clicked[0] == 1, "щелчок мышью нажал карточку")
	ok(swings == 0 and not hero.Weapon.IsBusy, "щелчок по карточке не даёт взмаха")
	ok(ab.TimesTaken("fireball") == 1 and ab.GetSlotDef(0) != null and ab.GetSlotDef(0).Id == "fireball", "огненный шар в слоте Q")
	ok(not rc.IsChoosingAbility and not screen.visible, "выбор окончен, экран скрыт")
	ok(inter.visible and next_btn.has_focus(), "панель «Дальше» видна, кнопка в фокусе")
	ok(slots_bar.GetSlotName(0) == "Огненный шар" and slots_bar.GetSlotName(1) == "пусто", "значки: %s / %s" % [slots_bar.GetSlotName(0), slots_bar.GetSlotName(1)])
	await action("ui_accept")
	await frames(2)
	ok(rc.State == 1 and rc.CurrentWave == 1, "Enter → волна 1")

	# ---------- Q в бою ----------
	print("== Q в бою")
	var mana0: float = hero.Mana.Current
	var fb = load("res://data/abilities/fireball.tres")
	await action("ability_1")
	await frames(1)
	ok(is_equal_approx(hero.Mana.Current, mana0 - fb.ManaCost) or abs(hero.Mana.Current - (mana0 - fb.ManaCost)) < 0.1, "Q: мана %s → %s" % [mana0, hero.Mana.Current])
	ok(ab.GetCooldownLeft(0) > 0.0, "Q: перезарядка %s" % ab.GetCooldownLeft(0))
	var m1: float = hero.Mana.Current
	await action("ability_1")
	ok(hero.Mana.Current >= m1, "второй Q в перезарядке ману не тратит")
	await action("ability_2")
	ok(hero.Mana.Current >= m1, "E (пустой слот) ничего не делает")
	await frames(20)
	await shot("02_wave_fireball")

	# ---------- После волны 1: обычный выбор, клавиатура ----------
	print("== После волны 1: обычный выбор")
	await clear_wave()
	ok(rc.State == 2 and rc.CurrentWave == 1 and rc.IsChoosingAbility and rc.ChoiceKind == 2, "перерыв, обычный выбор")
	var ids := choice_ids()
	ids.sort()
	ok(ids == ["crit_chance", "split_arrow"], "меч и лук: варианты %s" % [ids])
	ok(screen.visible and screen.Title == "Выберите способность" and card_ids() == choice_ids(), "экран: «%s», карточки %s" % [screen.Title, card_ids()])
	ok(not inter.visible, "панели «Дальше» нет")
	await frames(2)
	await shot("03_choice_regular")
	# Фокус на первой карточке; стрелка вправо переводит его на вторую. Порядок карточек случайный, поэтому
	# стрелки нажимаются всегда, а к карточке крита фокус возвращается стрелкой влево, если крит первый:
	# число проверок от порядка не зависит.
	ok(screen.GetCard(0).has_focus(), "фокус на первой карточке")
	await action("ui_right")
	ok(screen.GetCard(1).has_focus(), "стрелка вправо: фокус на второй карточке")
	var crit_card := 0 if screen.GetCard(0).AbilityId == "crit_chance" else 1
	if crit_card == 0:
		await action("ui_left")
	ok(screen.GetCard(crit_card).has_focus(), "фокус на карточке крита (%d)" % crit_card)
	await action("ui_accept")
	await frames(2)
	ok(ab.TimesTaken("crit_chance") == 1 and ab.TimesTaken("split_arrow") == 0, "Enter взял крит")
	ok(rc.State == 2 and rc.CurrentWave == 1, "Enter выбора не начал волну")
	ok(inter.visible and next_btn.has_focus(), "панель «Дальше» после выбора")
	await action("ui_accept")
	await frames(2)
	ok(rc.State == 1 and rc.CurrentWave == 2, "Enter → волна 2")

	# ---------- Без лука раздвоение не предлагается ----------
	print("== Посох вместо лука")
	hero.SetWeaponInSlot(1, load("res://data/weapons/staff.tres"))
	await clear_wave()
	ok(rc.IsChoosingAbility and choice_ids() == ["crit_chance"], "меч и посох: варианты %s" % [choice_ids()])
	ok(screen.GetCard(0).TakenText == "Взято 1 из 3", "карточка: " + screen.GetCard(0).TakenText)
	ok(rc.ChooseAbility("crit_chance"), "крит 2")
	ok(not rc.ChooseAbility("crit_chance"), "повторный ChooseAbility вне выбора отклонён")
	rc.StartNextWave()
	await frames(2)
	await clear_wave()
	ok(rc.IsChoosingAbility and choice_ids() == ["crit_chance"], "после волны 3: %s" % [choice_ids()])
	ok(rc.ChooseAbility("crit_chance"), "крит 3")
	var crit_base: float = load("res://data/stats/hero_stat_rules.tres").Rules.filter(func(r): return r.Stat == 17)[0].Base
	ok(abs(hero.Stats.GetStat(17) - (crit_base + 0.15)) < 1e-5, "CritChance %s" % hero.Stats.GetStat(17))
	# Перед волной 4: применяемых больше нет, крит исчерпан, раздвоения без лука нет — выборов нет.
	ok(not rc.IsChoosingAbility and inter.visible, "перед волной 4 выбор пропущен (нечего предлагать), «Дальше» видна")
	rc.StartNextWave()
	await frames(2)
	ok(rc.CurrentWave == 4, "волна 4")
	hero.SetWeaponInSlot(1, load("res://data/weapons/bow.tres"))
	await clear_wave()
	ok(rc.IsChoosingAbility and choice_ids() == ["split_arrow"], "лук вернулся, крит до предела не предлагается: %s" % [choice_ids()])
	ok(rc.ChooseAbility("split_arrow"), "взято раздвоение")
	rc.StartNextWave()
	await frames(2)

	# ---------- До победы ----------
	print("== До победы")
	while rc.State == 1:
		await clear_wave()
		if rc.State == 2:
			ok(not rc.IsChoosingAbility, "после волны %d выбирать нечего" % rc.CurrentWave)
			rc.StartNextWave()
			await frames(2)
	ok(rc.State == 3 and rc.CurrentWave == 10, "победа после волны 10")
	ok(not ab.Enabled and not ab.TryUseSlot(0), "после победы Q не применяется")

	# ---------- Перезапуск ----------
	print("== Перезапуск")
	var old := scene
	await action("ui_accept")
	await frames(5)
	bind()
	ok(scene != old and not is_instance_valid(old), "сцена перезагружена")
	ok(rc.State == 2 and rc.CurrentWave == 0 and rc.IsChoosingAbility and rc.ChoiceKind == 1, "снова выбор применяемой перед волной 1")
	# Правка под пачку 1 шага 8: применяемых четыре, предлагаются до трёх разных из них (какие — не проверяется).
	var restart_ids := choice_ids()
	var actives := ["fireball", "whirlwind", "heal", "ice_wave"]
	var all_active := restart_ids.size() >= 1 and restart_ids.size() <= 3
	for id in restart_ids:
		all_active = all_active and id in actives and restart_ids.count(id) == 1
	ok(screen.visible and all_active, "экран выбора с применяемыми из четырёх: %s" % [restart_ids])
	ok(ab.GetSlotDef(0) == null and ab.GetSlotDef(1) == null and ab.TimesTaken("crit_chance") == 0 and ab.TimesTaken("fireball") == 0, "способностей нет")
	ok(abs(hero.Stats.GetStat(17) - crit_base) < 1e-6, "модификаторов крита нет: %s" % hero.Stats.GetStat(17))
	ok(hero.Mana.Current == hero.Mana.Max and hero.Mana.Max > 0.0, "мана полная: %s / %s" % [hero.Mana.Current, hero.Mana.Max])

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	# Сцену выгрузить до выхода: иначе при выходе посреди кадра движок пишет об утечках RID и ссылок.
	if current_scene != null:
		current_scene.queue_free()
	for i in 5:
		await process_frame
	quit(1 if failures > 0 else 0)
