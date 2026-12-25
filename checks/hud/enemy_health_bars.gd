extends SceneTree
# Полоски здоровья над ранеными врагами (features/hud/EnemyHealthBars) и галочка «Полоски здоровья врагов».
# Заходы через SceneRouter, как у игрока:
#   ступень 1 — до урона полоски нет, после урона есть и доля верна; над головой, цифра урона над полоской;
#               смена максимума (SetMaxHealth) и лечение до полного (полоска остаётся); за краем экрана и позади
#               камеры не рисуется; призванный врагом (просьба о призыве, спаунер) — как все; элита — крупнее и
#               в своей рамке; у босса над головой полоски нет; на паузе полоски стоят на месте; после смерти нет,
#               после удаления узла ссылок и ошибок нет; галочка из паузы прячет и возвращает, пишется в файл;
#   ступень 2 — файл перечитан (как перезапуск): галочка выключена и в новом заходе полосок нет; включить из паузы —
#               доля от умноженного максимума; 60 раненых: все видимые нарисованы, замер времени кадра;
#               толпа смешанных врагов (с элитой) вокруг героя, раненые, цифры урона и «Блок» — снимки в окне.
# Без окна размер холста — root.size; с ключом window — размер окна (1152×648 и 1280×960, холст 1152×864) и снимки
# в CHECKS_TMP/enemy_health_bars/shots. Пробы: app/probes/SettingsProbe.cs, app/probes/TierProbe.cs.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s enemy_health_bars.gd -- [window]
var checks := 0
var failures := 0
var window := false
var shots_dir := ""
var keep_hero = null

const MINION := "res://features/enemies/skeleton_minion/skeleton_minion.tscn"
const WARRIOR := "res://features/enemies/warrior/skeleton_warrior.tscn"
const ARCHER := "res://features/enemies/archer/skeleton_archer.tscn"
const MAGE := "res://features/enemies/mage/skeleton_mage.tscn"
const ELITE := "res://features/enemies/elite/elite_warrior.tscn"
const BOSS := "res://features/enemies/boss/skeleton_boss.tscn"
var scenes := {}

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond: print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

# Временная папка прогона: CHECKS_TMP от раннера, иначе подпапка системной временной папки.
func checks_tmp(sub: String) -> String:
	var d := OS.get_environment("CHECKS_TMP")
	if d == "":
		d = OS.get_cache_dir().path_join("game_checks")
	d = d.path_join(sub)
	DirAccess.make_dir_recursive_absolute(d)
	return d

func frames(n: int) -> void:
	for i in n: await process_frame

# Бессмертный герой: здоровье возвращается каждый кадр (переживает способности max_health и extra_life).
func _physics_process(_delta: float) -> bool:
	if keep_hero != null and is_instance_valid(keep_hero) and not keep_hero.IsDead:
		if keep_hero.Health.MaxHealth < 1e5: keep_hero.Health.SetMaxHealth(1e6)
		keep_hero.Health.Restore()
	return false

func key_event(code: int, pressed: bool) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.pressed = pressed
	Input.parse_input_event(e)

func tap_key(code: int) -> void:
	key_event(code, true)
	await frames(2)
	key_event(code, false)
	await frames(2)

func file_text(path: String) -> String:
	return FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""

func finish_choices() -> void:
	while rc.IsChoosingAbility:
		rc.ChooseAbility(rc.CurrentChoice[0].Id)
		await frames(1)

# Снимок после отрисовки кадра; окно, которое macOS не рисует, не держит сценарий дольше 60 кадров.
var drawn := false
func _on_drawn() -> void:
	drawn = true

func shot(name: String) -> void:
	if not window: return
	RenderingServer.force_draw()
	drawn = false
	if not RenderingServer.frame_post_draw.is_connected(_on_drawn):
		RenderingServer.frame_post_draw.connect(_on_drawn)
	var waited := 0
	while not drawn and waited < 60:
		await process_frame
		waited += 1
	if not drawn: print("  снимок %s устарел: окно не рисуется" % name)
	DirAccess.make_dir_recursive_absolute(shots_dir)
	root.get_texture().get_image().save_png(shots_dir + "/" + name + ".png")
	print("  снимок ", shots_dir + "/" + name + ".png")

var session: Node
var router: Node
var probe: Node
var tier_probe
var cfg := ""
var scene: Node
var rc: Node
var hero: Node3D
var hud: Node
var bars: Control
var fb: Node
var pm: Node
var cam: Camera3D
var spawned := []

func on_spawned(e) -> void:
	# Враги волны и призванные стоят: сценарий сам ставит их, куда нужно, и они не бьют героя.
	e.set_physics_process(false)
	spawned.append(e)

func start_run(tier: int) -> void:
	ok(tier_probe.Unlock(session, tier) and session.SelectedTier == tier, "выбрана ступень %d" % tier)
	router.GoToRun()
	await frames(8)
	scene = current_scene
	rc = scene.get_node("Run")
	hero = scene.get_node("Hero")
	hud = scene.get_node("HudRoot")
	bars = hud.EnemyHealthBars
	fb = hud.HitFeedback
	pm = scene.get_node("PauseMenu")
	cam = scene.get_node("FollowCamera")
	keep_hero = hero
	hero.set("_aimDeadZone", 100000)
	hero.rotation = Vector3.ZERO
	spawned = []
	rc.connect("EnemySpawned", on_spawned)

# Волна 1: её врагов — далеко за край экрана (за ними полоски следят, но они не ранены).
func start_wave() -> void:
	await finish_choices()
	rc.StartNextWave()
	var g := 0
	while spawned.size() < 4 and g < 1200:
		await physics_frame
		g += 1
	for i in spawned.size():
		park(spawned[i], i)

func park(e: Node3D, i: int) -> void:
	e.global_position = hero.global_position + Vector3(60 + 2 * i, 0, 0)

# Свой враг перед героем: стоит (физика выключена), появляется в HUD тем же сигналом заход → HUD, что враги волны.
func add_enemy(path: String, offset: Vector3) -> Node3D:
	var e: Node3D = scenes[path].instantiate()
	scene.get_node("Enemies").add_child(e)
	e.global_position = hero.global_position + offset
	rc.emit_signal("EnemySpawned", e)
	return e

# Камера догоняет героя плавно: прямоугольник полоски из прошлого кадра сравнивается с проекцией этого кадра,
# поэтому проверки положения ждут, пока камера встанет.
func settle_camera() -> void:
	var last: Vector3 = cam.global_position
	for i in 600:
		await process_frame
		if cam.global_position.distance_to(last) < 1e-4: break
		last = cam.global_position
	await frames(2)

# Среднее время кадра по часам, мс: без окна с --fixed-fps кадры идут без ожидания, время кадра — работа движка.
func frame_ms(n: int) -> float:
	var t0 := Time.get_ticks_usec()
	for i in n: await process_frame
	return float(Time.get_ticks_usec() - t0) / 1000.0 / n

func hit(e: Node3D, dmg: float) -> void:
	e.get_node("HurtboxComponent").TakeHit(dmg, hero.global_position)

func frac(e: Node3D) -> float:
	return e.Health.Current / e.Health.MaxHealth

# Точка над головой, как у виджета, в координатах холста.
func head_screen(e: Node3D) -> Vector2:
	return cam.unproject_position(e.global_position + Vector3.UP * (e.BodyTopHeight + float(bars.get("_headOffset"))))

func on_screen(e: Node3D) -> bool:
	var p: Vector3 = e.global_position + Vector3.UP * (e.BodyTopHeight + float(bars.get("_headOffset")))
	return not cam.is_position_behind(p) and root.get_visible_rect().has_point(cam.unproject_position(p))

func newest_number() -> Label3D:
	var newest: Label3D = null
	for c in fb.get_children():
		if c is Label3D and not c.is_queued_for_deletion() and (newest == null or c.Age < newest.Age): newest = c
	return newest

# Пауза → Настройки → галочка «Полоски здоровья врагов» → Назад → снять паузу.
func set_toggle(on: bool) -> void:
	await tap_key(KEY_ESCAPE)
	pm.get_node("Root/Center/Panel/Buttons/Settings").pressed.emit()
	await frames(2)
	var ss: Control = pm.get_node("SettingsScreen")
	var cb: CheckBox = ss.get_node("Center/Panel/Box/Columns/Left/EnemyHealthBars")
	ok(cb.text == "Полоски здоровья врагов" and cb.button_pressed != on, "галочка «%s» была %s" % [cb.text, not on])
	var panel: Control = ss.get_node("Center/Panel")
	ok(root.get_visible_rect().encloses(panel.get_global_rect()), "панель настроек с новой галочкой на экране: %s в %s"
		% [panel.get_global_rect(), root.get_visible_rect().size])
	cb.button_pressed = on
	await frames(2)
	ok(bars.Enabled == on and bars.visible == on, "на паузе применено сразу: полоски %s" % bars.Enabled)
	await tap_key(KEY_ESCAPE)
	await tap_key(KEY_ESCAPE)
	ok(not paused and not pm.IsOpen, "пауза снята")

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var args := OS.get_cmdline_user_args()
	window = args.has("window")
	var dir := checks_tmp("enemy_health_bars")
	shots_dir = dir.path_join("shots")
	cfg = dir + "/settings.cfg"
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	if window: DisplayServer.window_set_size(Vector2i(1152, 648))
	else: root.size = Vector2i(1152, 648)
	for p in [MINION, WARRIOR, ARCHER, MAGE, ELITE, BOSS]: scenes[p] = load(p)
	probe = load("res://app/probes/SettingsProbe.cs").new()
	root.add_child(probe)
	probe.SetPath(cfg)
	tier_probe = load("res://app/probes/TierProbe.cs").new()
	session = root.get_node("Session")
	router = root.get_node("SceneRouter")
	session.SavePath = dir + "/save.json"
	session.NewGame("warrior")  # воин: щит для подписи «Блок»

	print("== Ступень 1")
	await start_run(1)
	ok(probe.EnemyHealthBars() and bars.Enabled, "галочка по умолчанию включена, Main передал её HUD")
	await start_wave()
	ok(spawned.size() >= 4, "враги волны 1 пришли в HUD: %d" % spawned.size())
	ok(bars.TrackedCount == spawned.size() and bars.WoundedCount == 0 and bars.VisibleBarCount == 0,
		"за врагами волны следит, раненых нет, полосок нет: %d/%d/%d" % [bars.TrackedCount, bars.WoundedCount, bars.VisibleBarCount])

	var a := add_enemy(MINION, Vector3(-2.5, 0, -2))
	var b := add_enemy(MINION, Vector3(2.5, 0, -2))
	a.Health.SetMaxHealth(1000.0)
	a.Health.Restore()
	await settle_camera()
	ok(bars.IsTracked(a) and bars.IsTracked(b), "свои враги в списке")
	ok(not bars.IsBarVisible(a) and not bars.IsBarVisible(b) and bars.FractionOf(a) < 0.0, "до урона полоски нет")

	print("== Урон")
	hit(a, 100.0)
	await frames(2)
	ok(a.Health.Current < 1000.0 and bars.IsBarVisible(a), "после урона полоска есть: здоровье %.1f / %.1f" % [a.Health.Current, a.Health.MaxHealth])
	ok(absf(bars.FractionOf(a) - frac(a)) < 1e-4 and bars.FractionOf(a) < 1.0, "доля %.4f = здоровье / максимум %.4f" % [bars.FractionOf(a), frac(a)])
	ok(not bars.IsBarVisible(b) and bars.VisibleBarCount == 1 and bars.WoundedCount == 1, "нетронутый без полоски, нарисована одна")
	var r: Rect2 = bars.BarRectOf(a)
	var head: Vector2 = cam.unproject_position(a.global_position + Vector3.UP * a.BodyTopHeight)
	ok(r.end.y <= head.y and absf(r.get_center().x - head.x) < 1.0 and root.get_visible_rect().encloses(r),
		"полоска над головой (верх тела %.2f м): %s, макушка %s" % [a.BodyTopHeight, r, head])
	ok(not bars.IsEliteBar(a) and absf(r.size.x - 40.0) < 0.01 and absf(r.size.y - 7.0) < 0.01, "обычная полоска 38×5 с рамкой 1: %s" % r.size)
	# Цифра урона появляется над полоской, а не на ней: нижний край надписи (с «выскакиванием» ×1,4) выше полоски.
	# Десять ударов: место надписи случайно разбросано, проверяется худший.
	var gap := 1000.0
	var nums := 0
	for i in 10:
		hit(a, 5.0)
		var num := newest_number()
		if num == null: continue
		nums += 1
		var half: float = num.font_size * num.pixel_size * 0.5 * float(num.get("_popScale"))
		var bottom: Vector2 = cam.unproject_position(num.global_position - cam.global_basis.y * half)
		gap = minf(gap, r.position.y - bottom.y)
	ok(nums == 10 and gap >= 0.0, "цифра урона над полоской: надписей %d, наименьший зазор %.1f px" % [nums, gap])

	print("== Максимум и лечение")
	a.Health.SetMaxHealth(2000.0)
	await frames(2)
	ok(absf(bars.FractionOf(a) - frac(a)) < 1e-4 and is_equal_approx(a.Health.MaxHealth, 2000.0), "максимум вырос: доля %.4f от нового максимума" % bars.FractionOf(a))
	a.Health.SetMaxHealth(500.0)
	await frames(2)
	ok(absf(bars.FractionOf(a) - frac(a)) < 1e-4, "максимум упал: доля %.4f" % bars.FractionOf(a))
	a.Health.Heal(1e6)
	await frames(2)
	ok(is_equal_approx(a.Health.Current, a.Health.MaxHealth) and bars.IsBarVisible(a) and is_equal_approx(bars.FractionOf(a), 1.0),
		"вылечен до полного: полоска остаётся, доля %.2f" % bars.FractionOf(a))
	hit(a, 100.0)

	print("== За краем экрана и позади камеры")
	hit(b, 5.0)
	await frames(2)
	ok(bars.IsBarVisible(b), "второй ранен — его полоска есть")
	var home: Vector3 = b.global_position
	b.global_position = hero.global_position + Vector3(40, 0, 0)
	await frames(2)
	ok(not bars.IsBarVisible(b) and bars.IsTracked(b) and bars.WoundedCount == 2, "за краем экрана не рисуется, но помнится")
	b.global_position = cam.global_position + cam.global_basis.z * 3.0
	await frames(2)
	var behind: bool = cam.is_position_behind(b.global_position + Vector3.UP * 2.3)
	ok(behind and not bars.IsBarVisible(b), "позади камеры не рисуется (за камерой: %s)" % behind)
	b.global_position = home
	await frames(2)
	ok(bars.IsBarVisible(b), "вернулся в кадр — полоска снова есть")

	print("== Призванные")
	var before := spawned.size()
	spawned[0].RequestSummon(scenes[MINION], 2, hero.global_position + Vector3(0, 0, 2.5), 1.5)
	var g := 0
	while spawned.size() < before + 2 and g < 120:
		await physics_frame
		g += 1
	ok(spawned.size() == before + 2, "спаунер создал призванных: %d" % (spawned.size() - before))
	var summoned: Array = spawned.slice(before)
	var spawner: Node = null
	for ch in rc.get_children():
		if ch.has_method("IsSummoned"): spawner = ch
	var all_tracked := spawner != null
	for s in summoned:
		all_tracked = all_tracked and bars.IsTracked(s) and spawner.IsSummoned(s)
		s.global_position = hero.global_position + Vector3(-1 + 2 * summoned.find(s), 0, 2.5)
	ok(all_tracked, "призванные (WaveSpawner.IsSummoned) в списке")
	hit(summoned[0], 5.0)
	await frames(2)
	ok(bars.IsBarVisible(summoned[0]) and not bars.IsBarVisible(summoned[1]), "раненый призванный с полоской, нетронутый без")

	print("== Элита и босс")
	var elite := add_enemy(ELITE, Vector3(0, 0, -4.5))
	var boss := add_enemy(BOSS, Vector3(6, 0, 1))
	await frames(2)
	ok(bars.IsTracked(elite) and bars.IsEliteBar(elite), "элита в списке, вид элиты (EnemyDef.IsElite)")
	ok(not bars.IsTracked(boss), "босс не в списке")
	hit(elite, 20.0)
	hit(boss, 20.0)
	await frames(2)
	var er: Rect2 = bars.BarRectOf(elite)
	ok(bars.IsBarVisible(elite) and er.size.x > r.size.x and er.size.y > r.size.y, "полоска элиты крупнее: %s против %s" % [er.size, r.size])
	ok(absf(bars.FractionOf(elite) - frac(elite)) < 1e-4, "доля элиты %.4f" % bars.FractionOf(elite))
	ok(boss.Health.Current < boss.Health.MaxHealth and not bars.IsBarVisible(boss) and hud.get_node("BossHealthBar").visible,
		"у раненого босса над головой нет, полоска сверху экрана есть")

	print("== Пауза")
	await settle_camera()
	var shown_before: int = bars.VisibleBarCount
	var ra: Rect2 = bars.BarRectOf(a)
	await tap_key(KEY_ESCAPE)
	ok(paused and pm.IsOpen, "пауза открыта")
	await frames(10)
	ok(bars.VisibleBarCount == shown_before and bars.BarRectOf(a) == ra and bars.visible, "на паузе полоски на месте: %d" % bars.VisibleBarCount)
	await tap_key(KEY_ESCAPE)
	ok(not paused, "пауза снята")

	print("== Смерть и удаление")
	var tracked0: int = bars.TrackedCount
	b.Health.TakeDamage(1e9)
	await frames(1)
	ok(b.IsDead and not bars.IsTracked(b) and not bars.IsBarVisible(b) and bars.TrackedCount == tracked0 - 1, "после смерти полоски нет, врага нет в списке")
	var gone := 0
	while is_instance_valid(b) and gone < 600:
		await process_frame
		gone += 1
	await frames(2)
	ok(not is_instance_valid(b) and bars.TrackedCount == tracked0 - 1, "узел удалён (%d кадров), список не изменился" % gone)
	# Враг удалён живым (без смерти): уходит из списка в ближайшем кадре.
	var c := add_enemy(MINION, Vector3(0, 0, 3))
	hit(c, 5.0)
	await frames(2)
	ok(bars.IsBarVisible(c), "раненый перед удалением с полоской")
	c.queue_free()
	await frames(2)
	ok(bars.TrackedCount == tracked0 - 1, "удалён живым — ушёл из списка: %d" % bars.TrackedCount)

	print("== Галочка")
	await set_toggle(false)
	ok(bars.VisibleBarCount == 0 and file_text(cfg).contains("enemy_health_bars=false"), "полосок нет, в файле [game] enemy_health_bars=false")
	await set_toggle(true)
	await frames(2)
	ok(bars.IsBarVisible(a) and bars.IsBarVisible(elite), "включена — раненые снова с полосками (раненых помнит)")
	ok(file_text(cfg).contains("enemy_health_bars=true"), "в файле enemy_health_bars=true")
	await set_toggle(false)

	print("== Ступень 2, файл перечитан")
	probe.LoadSettings()
	ok(not probe.EnemyHealthBars() and probe.LastLoadError() == "", "файл прочитан заново: галочка выключена")
	await start_run(2)
	ok(not bars.Enabled and not bars.visible, "в новом заходе полоски выключены")
	ok(rc.EnemyHealthMultiplier > 1.0, "здоровье врагов ×%s" % rc.EnemyHealthMultiplier)
	await start_wave()
	# Враг волны: множитель ступени ему поставил спаунер (свои враги сценария его не получают).
	var t: Node3D = spawned[0]
	t.global_position = hero.global_position + Vector3(0, 0, -2)
	await settle_camera()
	var max2: float = t.Health.MaxHealth
	hit(t, 10.0)
	await frames(2)
	ok(bars.VisibleBarCount == 0 and bars.WoundedCount == 1, "раненый есть, полосок нет")
	await set_toggle(true)
	await frames(2)
	ok(t.HealthMultiplier > 1.0 and max2 > 1.0 and bars.IsBarVisible(t), "включена: полоска есть, максимум %.1f (×%.2f)" % [max2, t.HealthMultiplier])
	ok(absf(bars.FractionOf(t) - t.Health.Current / max2) < 1e-4, "доля %.4f от умноженного максимума (%.1f / %.1f)" % [bars.FractionOf(t), t.Health.Current, max2])

	print("== 60 раненых")
	t.Health.TakeDamage(1e9)
	var grid := []
	for i in 60:
		# Сетка мимо героя: ближайший к нему враг в 1,1 м, тела не толкают героя и камеру.
		var x := -11.0 + 2.2 * (i % 11) + 1.1
		var z := -5.0 + 1.6 * int(i / 11)
		var e := add_enemy(MINION, Vector3(x, 0, z))
		e.set_physics_process(false)
		grid.append(e)
	await frames(2)
	for e in grid: hit(e, 3.0)
	await settle_camera()
	var expect := 0
	for e in grid:
		if on_screen(e): expect += 1
	ok(bars.WoundedCount == 60 and bars.VisibleBarCount == expect and expect >= 40,
		"раненых %d, нарисовано %d, в кадре %d" % [bars.WoundedCount, bars.VisibleBarCount, expect])
	# Замер: прямой вызов обработки виджета и среднее время обработки кадра с полосками и без.
	var t0 := Time.get_ticks_usec()
	for i in 300: bars._process(0.016)
	var per_call := float(Time.get_ticks_usec() - t0) / 300.0
	var shown60: int = bars.VisibleBarCount
	# Время кадра с полосками и без, дважды вперемежку: разница — обработка и отрисовка полосок вместе.
	var on_ms := 0.0
	var off_ms := 0.0
	for k in 2:
		on_ms += await frame_ms(120) / 2.0
		bars.Enabled = false
		off_ms += await frame_ms(120) / 2.0
		bars.Enabled = true
	print("  замер: обработка виджета %.1f мкс за кадр (60 раненых, %d полосок в кадре); кадр %.3f мс с полосками, %.3f мс без"
		% [per_call, shown60, on_ms, off_ms])
	ok(per_call < 1000.0, "обработка 60 полосок меньше 1 мс: %.1f мкс" % per_call)
	await frames(2)
	await shot("grid_60")
	# Сетка стояла без физики (вспышка попадания у такого врага не гаснет): убираем узлы сразу.
	var tracked60: int = bars.TrackedCount
	for e in grid: e.queue_free()
	await frames(3)
	ok(bars.TrackedCount == tracked60 - 60 and bars.VisibleBarCount == 0, "сетка удалена: в списке %d, полосок %d" % [bars.TrackedCount, bars.VisibleBarCount])

	print("== Толпа")
	var sizes := [Vector2i(1152, 648), Vector2i(1280, 960)] if window else [Vector2i(1152, 648), Vector2i(1152, 864)]
	var kinds := [MINION, MINION, WARRIOR, ARCHER, MINION, MAGE]
	var crowd := []
	for i in 40:
		var ang := TAU * i / 40.0
		var rad := 5.0 + 3.0 * (i % 3)
		var e := add_enemy(kinds[i % kinds.size()], Vector3(cos(ang) * rad, 0, sin(ang) * rad * 0.7))
		crowd.append(e)
	var elite2 := add_enemy(ELITE, Vector3(-3.5, 0, -2.5))
	crowd.append(elite2)
	for e in crowd:
		e.set_physics_process(true)
		e.Setup(hero)
	await frames(100)
	for s in sizes:
		if window: DisplayServer.window_set_size(s)
		else: root.size = s
		await frames(4)
		var wounded := 0
		for i in crowd.size():
			var e: Node3D = crowd[i]
			if is_instance_valid(e) and not e.IsDead and (i % 3 == 0 or e == elite2):
				hit(e, 6.0)
				wounded += 1
		# «Блок»: удар спереди по поднятому щиту героя.
		hero.rotation = Vector3.ZERO
		hero.Shield.Raise()
		hero.get_node("HurtboxComponent").TakeHit(15.0, hero.global_position - hero.global_basis.z * 2.0)
		# Вспышка попадания (0,12 с) прошла, цифры урона (0,8 с) ещё видны.
		await frames(12)
		var drawn_in: bool = true
		for i in crowd.size():
			var e: Node3D = crowd[i]
			if bars.IsBarVisible(e) and not root.get_visible_rect().encloses(bars.BarRectOf(e).grow(-1.0)):
				drawn_in = false
		ok(bars.VisibleBarCount >= 5 and bars.IsEliteBar(elite2) and drawn_in,
			"%s: раненых в толпе %d, полосок %d, все внутри холста %s" % [s, wounded, bars.VisibleBarCount, root.get_visible_rect().size])
		await shot("crowd_%dx%d" % [s.x, s.y])
		hero.Shield.Lower()
		await frames(40)
	if window: DisplayServer.window_set_size(Vector2i(1152, 648))
	else: root.size = Vector2i(1152, 648)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	keep_hero = null
	for f in ["settings.cfg", "save.json"]:
		if FileAccess.file_exists(dir + "/" + f): DirAccess.remove_absolute(dir + "/" + f)
	probe.queue_free()
	quit(1 if failures > 0 else 0)
