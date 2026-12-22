extends SceneTree

# Сводка замеров боя (шаг 11): читает строки JSON бота (checks/balance/combat_bot.gd) из <папка>/res/*.jsonl
# и пишет таблицы Markdown: по точкам «оружие × стиль × набор × ступень» и по волнам.
#
# Запуск из корня (HOME подменён, как у всех запусков Godot в checks/balance):
#   HOME=/tmp/balance_home godot-mono --headless --path . -s res://checks/balance/summarize_combat.gd -- \
#     --in=/путь/grid --out=/путь/combat.md
# Без --in — самопроверка для checks/run.sh (см. self_test).
#
# «С зельями» — второй счёт бота: выпавшие зелья здоровья засчитаны сразу (верхняя оценка их пользы).
# «Первая смерть» — волна первой «смерти» виртуального здоровья (11 — смертей не было), «смертей» — за заход,
# «время» — сумма времени волн, «здоровья врагов/с» — убитое здоровье врагов (с множителем ступени) за секунду волны,
# «запас на боссе» — доля здоровья в конце волны 10 и смертей на ней.

var in_dir := ""
var out_path := ""

func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--in="):
			in_dir = a.substr(5)
		elif a.begins_with("--out="):
			out_path = a.substr(6)
	if in_dir == "":
		self_test()
		quit(0)
		return
	var runs := load_runs()
	var text := summarize(runs)
	print(text)
	if out_path != "":
		var f := FileAccess.open(out_path, FileAccess.WRITE)
		f.store_string(text)
		f.close()
	quit(0)

# Без --in — сценарий раннера checks/run.sh: сводка двух выдуманных заходов одной точки даёт строку таблицы
# с верными средними (первая смерть, смертей, время). Так сводка не ломается молча при правке формата бота.
func self_test() -> void:
	var runs := []
	# Набор start — два захода (среднее и разброс), наборы n8, n5, n3 — по одному, нарочно не по порядку.
	for kit_seed in [["bow_start", 1], ["bow_start", 2], ["bow_n8", 1], ["bow_n5", 1], ["bow_n3", 1]]:
		var i: int = kit_seed[1] - 1
		var ws := []
		for w in range(1, 11):
			ws.append({"wave": w, "time": 10.0, "hero_dps": 20.0, "dmg_pre": 50.0, "dmg_post": 40.0, "hp_end": 0.5,
				"deaths": (1 if w == 5 + i else 0), "killed_hp": 100.0})
		runs.append({"kit": kit_seed[0], "style": "kite", "tier": 1, "seed": kit_seed[1], "first_death_wave": 5 + i,
			"deaths": 1, "first_death_wave_potions": 0, "deaths_potions": 0, "extra_lives": 0, "timeouts": 0,
			"abilities": ["fireball"], "waves": ws})
	var text := summarize(runs)
	var row := "| 1 | bow | kite | start | 2 | 5.5 ± 0.7 | 1.0 ± 0.0 | 11.0 / 0.0 | 0.0 | 100.0 ± 0.0 |"
	var ok_row := text.contains(row)
	print(("PASS " if ok_row else "FAIL ") + "сводка двух заходов: строка «%s»" % row)
	var at := []
	for kit in ["start", "n3", "n5", "n8"]:
		at.append(text.find("| 1 | bow | kite | %s |" % kit))
	var ok_order: bool = at[0] >= 0 and at[0] < at[1] and at[1] < at[2] and at[2] < at[3]
	print(("PASS " if ok_order else "FAIL ") + "наборы в таблице по порядку start, n3, n5, n8: позиции %s" % str(at))
	if not (ok_row and ok_order):
		print(text)
	print("ИТОГ: проверок 2, провалов %d" % ((0 if ok_row else 1) + (0 if ok_order else 1)))

func load_runs() -> Array:
	var runs := []
	var dir := in_dir.path_join("res")
	for name in DirAccess.get_files_at(dir):
		if not name.ends_with(".jsonl"):
			continue
		for line in FileAccess.get_file_as_string(dir.path_join(name)).split("\n", false):
			var r = JSON.parse_string(line)
			if r is Dictionary:
				runs.append(r)
	return runs

func stat(xs: Array) -> String:
	if xs.is_empty():
		return "—"
	var m := 0.0
	for x in xs:
		m += x
	m /= xs.size()
	var v := 0.0
	for x in xs:
		v += (x - m) * (x - m)
	var sd := sqrt(v / maxi(1, xs.size() - 1))
	return "%.1f ± %.1f" % [m, sd] if xs.size() > 1 else "%.1f" % m

func mean(xs: Array) -> float:
	var m := 0.0
	for x in xs:
		m += x
	return m / maxi(1, xs.size())

func key_of(r: Dictionary) -> String:
	var parts: PackedStringArray = r["kit"].split("_")
	return "%s|%s|%s|%d" % [parts[0], r["style"], parts[1], int(r["tier"])]

func summarize(runs: Array) -> String:
	var groups := {}
	for r in runs:
		var k := key_of(r)
		if not groups.has(k):
			groups[k] = []
		groups[k].append(r)
	var keys := groups.keys()
	# Неизвестный набор (новое N в kits.json) встаёт в конец, а не роняет сортировку.
	var kit_order := {"start": 0, "n3": 1, "n5": 2, "n8": 3}
	keys.sort_custom(func(a, b):
		var pa: PackedStringArray = a.split("|")
		var pb: PackedStringArray = b.split("|")
		if pa[3] != pb[3]: return int(pa[3]) < int(pb[3])
		if pa[0] != pb[0]: return pa[0] > pb[0]
		if pa[1] != pb[1]: return pa[1] > pb[1]
		return kit_order.get(pa[2], 99) < kit_order.get(pb[2], 99))

	var s := "# Замеры боя ботом\n\nПрогонов: %d.\n\n" % runs.size()
	s += "| Ступень | Оружие | Стиль | Набор | Прогонов | Первая смерть (волна) | Смертей за заход | То же с зельями: первая / смертей | Доп. жизней | Время захода, с | Здоровья врагов/с | Урон героя/с (оружие) | Получено до щита / после | Запас на боссе | Тайм-ауты |\n"
	s += "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n"
	for k in keys:
		var g: Array = groups[k]
		var p: PackedStringArray = k.split("|")
		var first := []
		var deaths := []
		var first2 := []
		var deaths2 := []
		var lives := []
		var time := []
		var hps := []
		var dps := []
		var pre := []
		var post := []
		var boss_hp := []
		var boss_d := []
		var to := 0
		for r in g:
			first.append(float(r["first_death_wave"]) if r["first_death_wave"] > 0 else 11.0)
			deaths.append(float(r["deaths"]))
			first2.append(float(r["first_death_wave_potions"]) if r["first_death_wave_potions"] > 0 else 11.0)
			deaths2.append(float(r["deaths_potions"]))
			lives.append(float(r["extra_lives"]))
			to += int(r["timeouts"])
			var t := 0.0
			var hp := 0.0
			var hd := 0.0
			var a := 0.0
			var b := 0.0
			for w in r["waves"]:
				t += w["time"]
				hp += w["killed_hp"]
				hd += w["hero_dps"] * w["time"]
				a += w["dmg_pre"]
				b += w["dmg_post"]
				if int(w["wave"]) == 10:
					boss_hp.append(float(w["hp_end"]))
					boss_d.append(float(w["deaths"]))
			time.append(t)
			hps.append(hp / maxf(t, 0.01))
			dps.append(hd / maxf(t, 0.01))
			pre.append(a)
			post.append(b)
		s += "| %s | %s | %s | %s | %d | %s | %s | %.1f / %.1f | %.1f | %s | %s | %s | %.0f / %.0f | %.2f, смертей %.1f | %d |\n" % [
			p[3], p[0], p[1], p[2], g.size(), stat(first), stat(deaths), mean(first2), mean(deaths2), mean(lives), stat(time), stat(hps), stat(dps),
			mean(pre), mean(post), mean(boss_hp), mean(boss_d), to]

	s += "\n## По волнам: смертей, получено после щита, время (среднее по прогонам точки)\n\n"
	for k in keys:
		var g: Array = groups[k]
		var p: PackedStringArray = k.split("|")
		if p[2] == "n3" and int(p[3]) > 2:
			continue
		var cells := []
		for wave in range(1, 11):
			var d := []
			var post := []
			var t := []
			for r in g:
				for w in r["waves"]:
					if int(w["wave"]) == wave:
						d.append(float(w["deaths"]))
						post.append(float(w["dmg_post"]))
						t.append(float(w["time"]))
			cells.append("%.1f / %.0f / %.0f" % [mean(d), mean(post), mean(t)])
		s += "- ст. %s, %s %s, %s: %s\n" % [p[3], p[0], p[1], p[2], " | ".join(cells)]

	var abil := {}
	for r in runs:
		for id in r["abilities"]:
			abil[id] = abil.get(id, 0) + 1
	s += "\n## Взятые способности (все прогоны)\n\n" + str(abil) + "\n"
	return s
