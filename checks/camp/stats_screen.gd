extends SceneTree

# Проверка экрана характеристик (features/camp/stats) на тестовой сцене features/dev_tools/stats_screen_test.tscn.
# Запуск: godot-mono [--headless] --path . --fixed-fps 60 -s <этот файл>
# Проба: features/dev_tools/probes/StatsScreenProbe.cs.
const Mouse := preload("res://checks/common/mouse.gd")

var out_dir := checks_tmp("shots") + "/"
const SCENE := "res://features/dev_tools/stats_screen_test.tscn"

const STR := 1
const AGI := 2
const INT := 3
const END := 4
const PRIMARIES := [1, 2, 3, 4]
# Профиль тестовой сцены — класса по умолчанию из profile_rules.tres, воин: прочности барьера (24) у него нет
# (ClassStatRelevance; по классам подробно — checks/camp/class_stats.gd).
const DERIVED := [10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23]
const HIDDEN_DERIVED := [24]
const SHIELD_DUR := 21
const ARROW := " → "

var t
var screen
var probe
var theme: Theme
var passed := 0
var failed := 0
var applied_signals := []
var windowed := false

func _initialize():
	call_deferred("_start")

func ok(cond: bool, msg: String):
	if cond:
		passed += 1
		print("PASS ", msg)
	else:
		failed += 1
		print("FAIL ", msg)

func frames(n := 2):
	for i in n:
		await process_frame

func shot(name: String):
	if not windowed:
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir + name)
	print("shot: ", out_dir + name)

func click(btn: Control) -> void:
	var pos: Vector2 = btn.get_global_rect().get_center()
	ok(root.get_visible_rect().encloses(btn.get_global_rect()), "кнопка «%s» внутри окна: %s" % [btn.text, btn.get_global_rect()])
	var m := InputEventMouseMotion.new()
	m.position = Mouse.to_window(root, pos)
	m.global_position = m.position
	Input.parse_input_event(m)
	for pressed in [true, false]:
		var e := InputEventMouseButton.new()
		e.button_index = MOUSE_BUTTON_LEFT
		e.pressed = pressed
		e.position = Mouse.to_window(root, pos)
		e.global_position = e.position
		if pressed:
			e.button_mask = MOUSE_BUTTON_MASK_LEFT
		Input.parse_input_event(e)
		await process_frame
	await frames(1)

func plus(stat: int) -> Button:
	return screen.PrimaryRow(stat).PlusButton

func minus(stat: int) -> Button:
	return screen.PrimaryRow(stat).MinusButton

func value_label(row) -> Label:
	return row.get_node("Value") if row.has_node("Value") else row.get_node("StatRow/Value")

func color_of(label: Label) -> Color:
	return label.get_theme_color("font_color")

# Проверяет все строки: текст «сейчас» или «сейчас → потом» и цвет по знаку разницы.
# real — итоги профиля, expected — независимый расчёт предпросмотра.
func check_rows(tag: String, expected: Dictionary):
	var default_color: Color = theme.get_color("font_color", "Label")
	for stat in PRIMARIES + DERIVED:
		var real: float = t.StatValue(stat)
		var exp: float = expected[stat]
		var now: String = probe.Format(stat, real)
		var next: String = probe.Format(stat, exp)
		var want := now if now == next else now + ARROW + next
		var row = screen.PrimaryRow(stat) if stat in PRIMARIES else screen.DerivedRow(stat)
		var text: String = row.ValueText if stat in PRIMARIES else row.Value
		ok(text == want, "%s: %s показывает «%s», ждали «%s»" % [tag, probe.Name(stat), text, want])
		var col := color_of(value_label(row))
		if now == next:
			ok(col == default_color, "%s: %s без выделения" % [tag, probe.Name(stat)])
		else:
			var key := "better" if probe.Sign(stat, exp - real) > 0 else "worse"
			ok(col == theme.get_color(key, "ItemColors"), "%s: %s выделено цветом %s" % [tag, probe.Name(stat), key])

func expected() -> Dictionary:
	return probe.Expected(t)

func real_equals_expected(tag: String, exp: Dictionary):
	for stat in PRIMARIES + DERIVED:
		ok(abs(t.StatValue(stat) - exp[stat]) < 0.001, "%s: итог %s = %s, расчёт %s" % [tag, probe.Name(stat), t.StatValue(stat), exp[stat]])

func pending_total() -> int:
	var s := 0
	for p in PRIMARIES:
		s += screen.PendingTo(p)
	return s

func _start():
	windowed = DisplayServer.get_name() != "headless"
	root.size = Vector2i(1152, 648)
	change_scene_to_file(SCENE)
	await frames(5)
	t = current_scene
	screen = t.Screen
	theme = load("res://shared/ui/ui_theme.tres")
	probe = load("res://features/dev_tools/probes/StatsScreenProbe.cs").new()
	screen.connect("AllocationApplied", func(points): applied_signals.append(points))
	print("надето: ", probe.Equipped(t))

	# --- Начальное состояние ---
	ok(screen.theme == theme, "теме экрана назначена ui_theme.tres")
	ok(t.Level == 3 and t.UnspentPoints == 5 and t.AllocatedTo(END) == 1, "старт: уровень 3, 5 свободных, 1 очко в Выносливости")
	ok(screen.Remaining == 5, "Remaining 5")
	ok(probe.ShieldActive(t), "щит активен (меч в руках)")
	ok(screen.ApplyButton.disabled and screen.ResetButton.disabled, "без черновика «Применить» и «Сбросить» выключены")
	for p in PRIMARIES:
		ok(not plus(p).disabled and minus(p).disabled, "старт: у %s «+» включён, «−» выключен" % probe.Name(p))
	ok(screen.ExperienceBar.value == 0 and screen.ExperienceBar.max_value == 400, "полоска опыта 0 / 400")
	var level_label: Label = screen.get_node("Margin/Columns/HeroPanel/Box/Level")
	var exp_label: Label = screen.get_node("Margin/Columns/HeroPanel/Box/Experience")
	var points_label: Label = screen.get_node("Margin/Columns/HeroPanel/Box/Points")
	ok(level_label.text == "Уровень 3", "надпись уровня: " + level_label.text)
	ok(exp_label.text == "Опыт: 0 / 400", "надпись опыта: " + exp_label.text)
	ok(points_label.text == "Свободные очки: 5", "надпись очков: " + points_label.text)
	var e0 := expected()
	real_equals_expected("старт", e0)
	check_rows("старт", e0)
	# Предметы действительно меняют итоги: без них Сила была бы 10.
	ok(t.StatValue(STR) != 10.0 or t.StatValue(14) > 0.0, "модификаторы предметов видны в итогах")
	await shot("01_start.png")

	# --- «+» и «−» мышью ---
	var before_profile := {}
	for s in PRIMARIES + DERIVED:
		before_profile[s] = t.StatValue(s)
	await click(plus(STR))
	await click(plus(STR))
	await click(plus(END))
	ok(screen.PendingTo(STR) == 2 and screen.PendingTo(END) == 1, "щелчки «+»: Сила 2, Выносливость 1 в черновике")
	ok(screen.Remaining == 2, "Remaining 2 после трёх «+»")
	ok(t.UnspentPoints == 5 and t.AllocatedTo(STR) == 0 and t.AllocatedTo(END) == 1, "профиль не изменился от черновика")
	var unchanged := true
	for s in before_profile:
		if t.StatValue(s) != before_profile[s]:
			unchanged = false
	ok(unchanged, "итоги профиля не изменились от черновика")
	ok(not screen.ApplyButton.disabled and not screen.ResetButton.disabled, "с черновиком «Применить» и «Сбросить» включены")
	ok(points_label.text == "Свободные очки: 2", "надпись очков с черновиком: " + points_label.text)
	ok(not minus(STR).disabled and not minus(END).disabled and minus(AGI).disabled, "«−» включён только там, где есть черновик")
	check_rows("черновик", expected())
	ok(screen.PrimaryRow(STR).ValueText.contains(ARROW), "у Силы показано «сейчас → потом»")
	ok(screen.DerivedRow(SHIELD_DUR).Value.contains(ARROW), "у прочности щита показано «сейчас → потом»")
	await shot("02_draft.png")

	await click(minus(STR))
	ok(screen.PendingTo(STR) == 1 and screen.Remaining == 3, "щелчок «−»: Сила 1, Remaining 3")
	await click(minus(AGI))
	ok(screen.PendingTo(AGI) == 0 and screen.Remaining == 3, "«−» у Ловкости без черновика ничего не меняет")
	await click(minus(END))
	ok(screen.PendingTo(END) == 0 and t.AllocatedTo(END) == 1, "«−» снял только очко черновика, применённое осталось")
	ok(minus(END).disabled, "у Выносливости «−» выключен: применённое очко не снимается")
	await click(minus(END))
	ok(t.AllocatedTo(END) == 1 and screen.PendingTo(END) == 0, "щелчок по выключенному «−» ничего не меняет")
	check_rows("после «−»", expected())

	# --- Больше свободных очков нельзя ---
	for i in 4:
		await click(plus(AGI))
	ok(screen.Remaining == 0 and pending_total() == 5, "все 5 очков в черновике")
	for p in PRIMARIES:
		ok(plus(p).disabled, "без свободных очков «+» у %s выключен" % probe.Name(p))
	await click(plus(INT))
	ok(screen.PendingTo(INT) == 0 and pending_total() == 5, "щелчок по выключенному «+» не тратит лишнее очко")
	ok(points_label.text == "Свободные очки: 0", "надпись очков: " + points_label.text)
	check_rows("все очки", expected())
	await shot("03_all_points.png")

	# --- Сбросить ---
	await click(screen.ResetButton)
	ok(pending_total() == 0 and screen.Remaining == 5, "«Сбросить» очистил черновик")
	ok(t.UnspentPoints == 5 and t.AllocatedTo(STR) == 0, "«Сбросить» профиль не трогает")
	ok(screen.ApplyButton.disabled and screen.ResetButton.disabled, "после сброса кнопки выключены")
	ok(applied_signals.is_empty(), "сброс не шлёт AllocationApplied")
	check_rows("после сброса", expected())

	# --- Применить ---
	await click(plus(STR))
	await click(plus(STR))
	await click(plus(INT))
	await click(plus(END))
	var preview := expected()
	check_rows("перед применением", preview)
	await click(screen.ApplyButton)
	ok(applied_signals == [4], "AllocationApplied(4) пришёл один раз: %s" % [applied_signals])
	ok(t.AppliedCount == 1 and t.LastAppliedPoints == 4, "сцена получила сигнал")
	ok(t.AllocatedTo(STR) == 2 and t.AllocatedTo(INT) == 1 and t.AllocatedTo(END) == 2 and t.AllocatedTo(AGI) == 0,
		"Allocated в профиле: Сила 2, Интеллект 1, Выносливость 2")
	ok(t.UnspentPoints == 1 and screen.Remaining == 1, "UnspentPoints 1")
	ok(pending_total() == 0, "черновик пуст после применения")
	real_equals_expected("после применения (предпросмотр = профиль)", preview)
	check_rows("после применения", expected())
	for p in PRIMARIES:
		ok(minus(p).disabled, "после применения «−» у %s выключен" % probe.Name(p))
	ok(screen.ApplyButton.disabled, "после применения «Применить» выключена")

	# --- Щит выключается: экран перерисовывается по StatBlock.Changed ---
	await click(plus(STR))
	probe.SetActiveWeapon(t, 2) # Weapon2 пуст: в руках ничего, щит выключен
	await frames(1)
	ok(not probe.ShieldActive(t), "щит выключен")
	check_rows("щит выключен, черновик", expected())
	probe.SetActiveWeapon(t, 1)
	await frames(1)
	ok(probe.ShieldActive(t), "щит снова включён")
	check_rows("щит включён, черновик", expected())
	await click(screen.ResetButton)

	# --- Опыт ---
	var give_exp: Button = t.get_node("DevBar/GiveExperience")
	var give_level: Button = t.get_node("DevBar/GiveLevel")
	await click(give_exp)
	ok(t.Level == 3 and t.Experience == 250, "+250: уровень 3, опыт 250")
	ok(screen.ExperienceBar.value == 250 and screen.ExperienceBar.max_value == 400, "полоска 250 / 400")
	ok(exp_label.text == "Опыт: 250 / 400", "надпись опыта: " + exp_label.text)
	await click(give_exp)
	ok(t.Level == 4 and t.Experience == 100 and t.ExperienceToNext == 550, "ещё +250: уровень 4, опыт 100 / 550")
	ok(t.UnspentPoints == 4 and screen.Remaining == 4, "новый уровень дал 3 очка: свободных 4")
	ok(level_label.text == "Уровень 4", "надпись уровня: " + level_label.text)
	ok(points_label.text == "Свободные очки: 4", "надпись очков: " + points_label.text)
	ok(screen.ExperienceBar.value == 100 and screen.ExperienceBar.max_value == 550, "полоска 100 / 550")
	ok(exp_label.text == "Опыт: 100 / 550", "надпись опыта: " + exp_label.text)

	# Черновик переживает новый уровень, свободных становится больше.
	await click(plus(AGI))
	await click(give_level)
	ok(t.Level == 5 and t.Experience == 0, "«Дать уровень»: уровень 5, опыт 0")
	ok(screen.PendingTo(AGI) == 1 and screen.Remaining == 6 and t.UnspentPoints == 7, "черновик сохранился, Remaining 6")
	ok(level_label.text == "Уровень 5" and screen.ExperienceBar.value == 0 and screen.ExperienceBar.max_value == 700, "уровень 5, полоска 0 / 700")
	check_rows("после уровня", expected())
	await shot("04_level_up.png")

	# --- Отписка в _ExitTree и подписка при возвращении ---
	t.remove_child(screen)
	t.GiveLevel()
	ok(level_label.text == "Уровень 5", "вне дерева экран не перерисовывается (отписан)")
	t.add_child(screen)
	await frames(2)
	ok(level_label.text == "Уровень 6", "после возвращения в дерево экран снова показывает модель: " + level_label.text)
	await click(plus(INT))
	ok(screen.PendingTo(INT) == 1, "после возвращения «+» работает")
	await click(give_exp)
	ok(exp_label.text == "Опыт: 250 / 850", "после возвращения события снова приходят: " + exp_label.text)

	# --- Черновик живёт, пока жив узел; DiscardDraft очищает ---
	ok(screen.PendingTo(INT) == 1, "черновик перед скрытием: Интеллект 1")
	screen.visible = false
	await frames(1)
	screen.visible = true
	await frames(1)
	ok(screen.PendingTo(INT) == 1, "скрытие экрана черновик не очищает")
	t.remove_child(screen)
	t.add_child(screen)
	await frames(1)
	ok(screen.PendingTo(INT) == 1, "выход из дерева и возвращение черновик не очищают")
	var unspent_before: int = t.UnspentPoints
	var int_alloc: int = t.AllocatedTo(INT)
	screen.DiscardDraft()
	await frames(1)
	ok(pending_total() == 0 and screen.Remaining == unspent_before, "DiscardDraft очистил черновик")
	ok(t.UnspentPoints == unspent_before and t.AllocatedTo(INT) == int_alloc, "DiscardDraft профиль не трогает")
	ok(screen.ApplyButton.disabled and screen.ResetButton.disabled, "после DiscardDraft кнопки выключены")
	ok(applied_signals == [4], "DiscardDraft не шлёт AllocationApplied")
	check_rows("после DiscardDraft", expected())

	# --- Полнота списка производных: все производные StatId, кроме ненужных воину ---
	ok(screen.DerivedRowCount == DERIVED.size(), "строк производных %d, нужных воину %d" % [screen.DerivedRowCount, DERIVED.size()])
	ok(DERIVED.size() + HIDDEN_DERIVED.size() == probe.DerivedCount(), "списки DERIVED и HIDDEN_DERIVED сценария вместе полны")
	for d in DERIVED:
		ok(screen.DerivedRow(d) != null, "есть строка %s" % probe.Name(d))
	for d in HIDDEN_DERIVED:
		ok(screen.DerivedRow(d) == null, "нет строки %s: воину не нужна" % probe.Name(d))

	# --- Обрезанный текст ---
	for p in PRIMARIES:
		var row = screen.PrimaryRow(p)
		for lbl in [row.get_node("StatRow/Caption"), row.get_node("StatRow/Value")]:
			ok(lbl.get_minimum_size().x <= lbl.size.x + 0.5, "текст «%s» влезает" % lbl.text)
	for d in DERIVED:
		var row = screen.DerivedRow(d)
		for lbl in [row.get_node("Caption"), row.get_node("Value")]:
			ok(lbl.get_minimum_size().x <= lbl.size.x + 0.5, "текст «%s» влезает" % lbl.text)
	var hero_panel: Control = screen.get_node("Margin/Columns/HeroPanel")
	var derived_panel: Control = screen.get_node("Margin/Columns/DerivedPanel")
	ok(root.get_visible_rect().encloses(hero_panel.get_global_rect()), "панель «Герой» внутри окна")
	ok(root.get_visible_rect().encloses(derived_panel.get_global_rect()), "панель «Производные» внутри окна")
	ok(not hero_panel.get_global_rect().intersects(t.get_node("DevBar").get_global_rect()), "панели не наезжают на кнопки сцены")
	await shot("05_end.png")

	print("ИТОГ: проверок %d, провалов %d" % [passed + failed, failed])
	quit(1 if failed > 0 else 0)

# Временная папка прогона: CHECKS_TMP от раннера (checks/run.sh), иначе подпапка системной временной папки.
static func checks_tmp(sub: String) -> String:
	var dir := OS.get_environment("CHECKS_TMP")
	if dir == "":
		dir = OS.get_cache_dir().path_join("game_checks")
	dir = dir.path_join(sub)
	DirAccess.make_dir_recursive_absolute(dir)
	return dir
