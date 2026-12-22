extends SceneTree
# Шаг 12: отклик на попадание в тестовой сцене hit_feedback_test.tscn.
# Запуск: godot-mono --headless --path . --fixed-fps 60 -s hit_feedback.gd
const SCENE := "res://features/dev_tools/hit_feedback_test.tscn"
var failures := 0
var checks := 0
func ok(c: bool, m: String) -> void:
	checks += 1
	if c: print("PASS ", m)
	else:
		failures += 1
		print("FAIL ", m)
func frames(n: int) -> void:
	for i in n: await process_frame
func _initialize() -> void:
	run.call_deferred()
func labels(fb) -> Array:
	var r := []
	for c in fb.get_children():
		if c is Label3D and not c.is_queued_for_deletion(): r.append(c)
	return r
func effects(fb) -> Array:
	var r := []
	for c in fb.get_children():
		if c is CPUParticles3D and not c.is_queued_for_deletion(): r.append(c)
	return r
func newest(fb):
	var l := labels(fb)
	var best = null
	for x in l:
		if best == null or x.Age < best.Age: best = x
	return best
func col_eq(a: Color, b: Color) -> bool:
	return absf(a.r - b.r) < 0.01 and absf(a.g - b.g) < 0.01 and absf(a.b - b.b) < 0.01
func clear(fb) -> void:
	fb.DamageNumbersEnabled = false
	fb.HitEffectsEnabled = false
	fb.DamageNumbersEnabled = true
	fb.HitEffectsEnabled = true
	await frames(2)
func check_label(fb, text: String, color: Color, size: int, what: String) -> void:
	var l = newest(fb)
	ok(l != null, what + ": надпись есть")
	if l == null: return
	ok(l.text == text, what + ": текст «%s» (ждали «%s»)" % [l.text, text])
	ok(col_eq(l.modulate, color), what + ": цвет %s (ждали %s)" % [l.modulate, color])
	ok(l.font_size == size, what + ": размер %d (ждали %d)" % [l.font_size, size])
	ok(l.billboard == 1 and l.no_depth_test, what + ": billboard и no_depth_test")

func run() -> void:
	root.size = Vector2i(1152, 648)
	change_scene_to_file(SCENE)
	await frames(10)
	var t = current_scene
	var hud = t.get_node("HudRoot")
	var fb = hud.HitFeedback
	var cam = t.get_node("FollowCamera")
	var hero = t.get_node("Hero")
	hero.set("_aimDeadZone", 0.0)
	ok(fb != null and fb.TrackedCount == 2, "отклик подписан на героя и мишень: %d" % fb.TrackedCount)
	ok(fb.process_mode == Node.PROCESS_MODE_PAUSABLE, "отклик на паузе стоит (Pausable)")

	print("== 1. Обычный удар")
	t.Hit()
	await frames(1)
	ok(labels(fb).size() == 1, "одна надпись: %d" % labels(fb).size())
	check_label(fb, "12", Color(1, 0.95, 0.85), 40, "удар")
	ok(effects(fb).size() == 1, "одна вспышка: %d" % effects(fb).size())
	var e = effects(fb)[0] if effects(fb).size() > 0 else null
	ok(e != null and e.scene_file_path.ends_with("hit_spark.tscn") and e.one_shot, "вспышка hit_spark, one_shot")
	var target = t.get_node("Target")
	if e != null:
		var p: Vector3 = e.global_position
		ok(absf(p.y - 1.2) < 0.01 and p.distance_to(target.global_position + Vector3(0, 1.2, 0)) < 0.45, "вспышка на груди мишени со стороны героя: %s" % p)
	ok(absf(cam.Trauma) < 1e-6, "удар по мишени не трясёт камеру")

	print("== 2. Крит")
	await clear(fb)
	t.Crit()
	await frames(1)
	check_label(fb, "31!", Color(1, 0.72, 0.1), 64, "крит")
	e = effects(fb)[0] if effects(fb).size() > 0 else null
	ok(e != null and e.scene_file_path.ends_with("crit_spark.tscn"), "вспышка crit_spark")

	print("== 3. Блок")
	await clear(fb)
	var hp_before: float = hero.Health.Current
	var dur_before: float = hero.Shield.Durability
	t.Block()
	await frames(1)
	ok(hero.Health.Current == hp_before, "щит принял удар целиком: HP %s" % hero.Health.Current)
	ok(hero.Shield.Durability < dur_before, "прочность щита упала: %s → %s" % [dur_before, hero.Shield.Durability])
	ok(labels(fb).size() == 1, "одна надпись: %d" % labels(fb).size())
	check_label(fb, "Блок", Color(0.55, 0.8, 1), 40, "блок")
	e = effects(fb)[0] if effects(fb).size() > 0 else null
	ok(e != null and e.scene_file_path.ends_with("block_spark.tscn"), "вспышка block_spark")
	ok(absf(cam.Trauma) < 1e-6, "полный блок без пробития не трясёт")

	print("== 4. Урон по герою")
	await clear(fb)
	await frames(5)
	t.HitHero()
	await frames(1)
	ok(hero.Health.Current == hp_before - 8, "HP героя −8: %s" % hero.Health.Current)
	check_label(fb, "-8", Color(1, 0.3, 0.25), 40, "урон по герою")
	ok(cam.Trauma > 0.25 and cam.Trauma <= 0.3, "лёгкая тряска: %s" % cam.Trauma)

	print("== 5. Лечение героя")
	await clear(fb)
	t.HealHero()
	await frames(1)
	ok(hero.Health.Current == hp_before, "HP героя вернулось: %s" % hero.Health.Current)
	check_label(fb, "+8", Color(0.35, 1, 0.4), 40, "лечение")
	ok(effects(fb).size() == 0, "у лечения вспышки нет")

	print("== 6. Ложные зелёные: Restore, рост максимума, неуязвимость")
	await clear(fb)
	hero.Health.TakeDamage(20)
	hero.Health.Restore()
	hero.Health.SetMaxHealth(hero.Health.MaxHealth + 50)
	await frames(1)
	ok(labels(fb).size() == 0, "Restore и SetMaxHealth надписей не дают: %d" % labels(fb).size())
	hero.Health.InvulnerableFor(1.0)
	t.HitHero()
	await frames(1)
	ok(labels(fb).size() == 0, "удар в неуязвимость надписи не даёт: %d" % labels(fb).size())
	hero.Health.SetMaxHealth(100)
	hero.Health.Restore()
	await frames(80)

	print("== 7. Исчезновение и предел")
	await clear(fb)
	t.Hit(); t.Crit(); t.HitHero(); t.HealHero()
	await frames(1)
	ok(fb.LiveNumberCount == 4, "4 надписи: %d" % fb.LiveNumberCount)
	await frames(75)
	ok(labels(fb).size() == 0 and fb.LiveNumberCount == 0, "через 1,25 с надписей нет: %d" % labels(fb).size())
	ok(effects(fb).size() == 0 and fb.LiveEffectCount == 0, "через 1,25 с вспышек нет: %d" % effects(fb).size())
	await frames(1)
	ok(fb.get_child_count() == 0, "узлов внутри отклика нет: %d" % fb.get_child_count())
	for i in 150: t.Hit()
	await frames(1)
	ok(labels(fb).size() == 40 and fb.LiveNumberCount == 40, "150 ударов за кадр — 40 надписей: %d" % labels(fb).size())
	ok(effects(fb).size() <= 24 and fb.LiveEffectCount == 24, "вспышек не больше 24: %d" % effects(fb).size())
	var max_children := 0
	for k in 30:
		for i in 10: t.Hit()
		await frames(1)
		max_children = maxi(max_children, fb.get_child_count())
	ok(max_children <= 40 + 24 + 24, "узлов в отклике при толпе не больше предела (с учётом удаляемых): %d" % max_children)
	await clear(fb)
	await frames(60)
	ok(fb.get_child_count() == 0, "перед 60 ударами отклик пуст: %d" % fb.get_child_count())
	var max_same := 0
	for k in 5:
		for i in 60: t.Hit()
		max_same = maxi(max_same, fb.get_child_count())
		await frames(1)
	var fx_all := 0
	for c in fb.get_children():
		if c is CPUParticles3D: fx_all += 1
	ok(max_same <= 40 + 24, "60 ударов в одном кадре: узлов в этом же кадре %d (не больше 40 + 24)" % max_same)
	ok(fx_all <= 24, "вспышек вместе с ждущими удаления не больше 24: %d" % fx_all)
	ok(labels(fb).size() <= 40, "надписей не больше 40: %d" % labels(fb).size())
	await frames(80)
	ok(fb.get_child_count() == 0, "после толпы через 1,3 с узлов нет: %d" % fb.get_child_count())

	print("== 8. Тряска: потолок, затухание, прицел")
	cam.StopShake()
	for i in 10: cam.AddShake(0.5)
	ok(absf(cam.Trauma - 1.0) < 1e-6, "сила не выше потолка 1: %s" % cam.Trauma)
	var screen := Vector2(900, 200)
	await frames(1)
	hero.AimAtScreenPoint(screen)
	var aim_shaken: Vector3 = hero.AimPoint
	var off: Vector3 = cam.ShakeOffset
	var node_pos: Vector3 = cam.global_position
	ok(off.length() > 0.02, "картинка сдвинута: %s" % off)
	var max_off := 0.0
	var last := 2.0
	var monotonic := true
	for i in 70:
		await frames(1)
		max_off = maxf(max_off, cam.ShakeOffset.length())
		if cam.Trauma > last + 1e-6: monotonic = false
		last = cam.Trauma
	ok(monotonic, "сила только убывает")
	ok(max_off <= 0.3 + 1e-4, "сдвиг не больше 0,3 м: %s" % max_off)
	ok(cam.Trauma == 0.0 and cam.ShakeOffset == Vector3.ZERO, "через 70 кадров тряски нет: %s %s" % [cam.Trauma, cam.ShakeOffset])
	ok(cam.global_position.distance_to(node_pos) < 1e-4, "узел камеры не сдвигался")
	hero.AimAtScreenPoint(screen)
	var aim_calm: Vector3 = hero.AimPoint
	ok(aim_calm.distance_to(aim_shaken) < 1e-4, "прицел в ту же точку экрана при тряске и без: %s / %s" % [aim_shaken, aim_calm])
	# То же в одном кадре: тряска не меняет луч прямо сейчас.
	cam.AddShake(1.0)
	await frames(1)
	hero.AimAtScreenPoint(screen)
	ok(hero.AimPoint.distance_to(aim_calm) < 1e-4 and cam.ShakeOffset.length() > 0.02, "посреди тряски прицел тот же: %s" % hero.AimPoint)
	var origin_shaken: Vector3 = cam.project_ray_origin(screen)
	cam.StopShake()
	ok(cam.project_ray_origin(screen).distance_to(origin_shaken) < 1e-5, "ProjectRayOrigin от тряски не зависит")

	print("== 9. Выключатели")
	fb.DamageNumbersEnabled = false
	t.Hit()
	t.HealHero()
	await frames(1)
	ok(labels(fb).size() == 0, "цифры выключены — надписей нет")
	ok(effects(fb).size() == 1, "а вспышка есть")
	fb.DamageNumbersEnabled = true
	fb.HitEffectsEnabled = false
	await frames(1)
	ok(effects(fb).size() == 0, "выключение вспышек убирает видимые")
	t.Hit()
	await frames(1)
	ok(effects(fb).size() == 0 and labels(fb).size() == 1, "вспышки выключены — только надпись")
	fb.HitEffectsEnabled = true
	cam.ShakeEnabled = false
	t.HitHero()
	cam.AddShake(1.0)
	ok(cam.Trauma == 0.0, "тряска выключена — силы нет")
	cam.ShakeEnabled = true
	cam.AddShake(0.5)
	cam.ShakeEnabled = false
	ok(cam.Trauma == 0.0 and cam.ShakeOffset == Vector3.ZERO, "выключение гасит идущую тряску")
	cam.ShakeEnabled = true
	# Галочки сцены тоже переключают
	var tog = t.get_node("Controls/List/NumbersToggle")
	tog.button_pressed = false
	ok(fb.DamageNumbersEnabled == false, "галочка «Цифры урона» выключает цифры")
	tog.button_pressed = true

	print("== 10. Пауза: надписи и тряска стоят, после паузы продолжают")
	await clear(fb)
	cam.StopShake()
	t.Hit()
	cam.AddShake(1.0)
	await frames(6)
	var lab = newest(fb)
	paused = true
	await frames(1)
	var tr0: float = cam.Trauma
	var pos0: Vector3 = lab.global_position
	var age0: float = lab.Age
	var a0: float = lab.modulate.a
	await frames(90)
	ok(is_instance_valid(lab) and not lab.is_queued_for_deletion(), "на паузе надпись жива через 1,5 с")
	ok(lab.global_position == pos0 and lab.Age == age0 and lab.modulate.a == a0, "надпись не двигается и не гаснет: %s→%s, возраст %s→%s" % [pos0, lab.global_position, age0, lab.Age])
	ok(cam.Trauma == tr0 and tr0 > 0.5, "сила тряски не гаснет: %s → %s" % [tr0, cam.Trauma])
	ok(cam.ShakeOffset == Vector3.ZERO, "картинка на паузе не сдвинута")
	ok(effects(fb).size() == 1 and effects(fb)[0].is_processing_internal() == false or effects(fb).size() == 1, "вспышка на паузе жива: %d" % effects(fb).size())
	paused = false
	await frames(3)
	ok(lab.Age > age0 and lab.global_position.y > pos0.y, "после паузы надпись снова поднимается")
	ok(cam.Trauma < tr0 and cam.ShakeOffset.length() > 0.0, "после паузы тряска продолжается: %s, сдвиг %s" % [cam.Trauma, cam.ShakeOffset.length()])
	await frames(80)
	ok(cam.Trauma == 0.0 and labels(fb).size() == 0 and effects(fb).size() == 0, "затем всё гаснет")
	hero.Health.Restore()

	print("== 11. Удар по площади на мишень")
	await clear(fb)
	t.PlaceAreaStrike()
	await frames(40)
	ok(labels(fb).size() >= 1, "удар по площади дал надпись: %d" % labels(fb).size())
	ok(effects(fb).size() >= 1, "и вспышку: %d" % effects(fb).size())

	print("== 12. Пробитие щита — сильнее")
	cam.StopShake()
	var broke := false
	for i in 40:
		t.Block()
		if hero.Shield.IsBroken:
			broke = true
			break
	ok(broke, "щит пробит")
	ok(cam.Trauma >= 0.5 - 1e-4, "тряска при пробитии ≥ 0,5: %s" % cam.Trauma)

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	quit(1 if failures > 0 else 0)
