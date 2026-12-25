extends SceneTree

# Сводка заходов бесконечного режима (шаг 14): читает строки JSON бота (combat_bot.gd --mode=endless) из
# <папка>/res/*.jsonl и пишет таблицы Markdown: глубина смерти по наборам и зёрнам, затем урон и время комнат
# по отрезкам глубины.
#
# Запуск из корня (HOME подменён, как у всех запусков Godot в checks/balance):
#   HOME=/tmp/balance_home godot-mono --headless --path . -s res://checks/balance/summarize_endless.gd -- \
#     --in=/путь/endless --out=/путь/endless.md
# Без --in — самопроверка для checks/run.sh (см. self_test).
#
# «Глубина смерти» — номер комнаты, в которой герой погиб (дополнительные жизни сгорели). Заход, упёршийся в предел
# глубины или времени, пишется как «≥N» (N — зачищено комнат) и входит в среднее числом N: это нижняя оценка, поэтому
# у такого набора среднее со знаком «≥». «Урон за комнату» — урон по герою после брони и щита в долях его максимума
# здоровья; «время» — бой комнаты (от начала волны до зачистки), «переход» — от зачистки до начала следующей.

const KIT_ORDER := ["start", "n3", "n5", "n8", "t3", "t5"]
const WEAPON_ORDER := ["sword", "bow", "staff"]
const RANGES := [[1, 5], [6, 10], [11, 15], [16, 20], [21, 25], [26, 30], [31, 40], [41, 1000]]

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
	var text := summarize(load_runs())
	print(text)
	if out_path != "":
		var f := FileAccess.open(out_path, FileAccess.WRITE)
		f.store_string(text)
		f.close()
	quit(0)

# Без --in — сценарий раннера checks/run.sh: три выдуманных захода одного набора (две смерти и один упор в предел)
# дают строку таблицы с верными зёрнами, средним и разбросом, а наборы идут в порядке start, t3, t5.
func self_test() -> void:
	var runs := []
	for spec in [["bow_start", 1, 8, "death"], ["bow_start", 2, 10, "death"], ["bow_start", 3, 12, "max_depth"],
			["bow_t5", 1, 30, "death"], ["bow_t3", 1, 20, "death"]]:
		var depth: int = spec[2]
		var died: bool = spec[3] == "death"
		var rooms := []
		for d in range(1, depth + 1):
			if d == depth and not died:
				break
			rooms.append({"depth": d, "time": 20.0, "gap": 4.0, "dmg_post": 50.0, "max_hp": 100.0, "potions": 0, "died": died and d == depth})
		runs.append({"mode": "endless", "kit": spec[0], "style": "kite", "seed": spec[1], "weapon": "bow",
			"death_depth": depth if died else 0, "rooms_cleared": depth - 1 if died else depth - 1, "end": spec[3],
			"revives": 0, "potions_picked": 2, "timeouts": 0, "teleports": 0, "rooms": rooms})
	# Третий заход: зачищено 11 комнат и упор в предел — «≥11», в среднее идёт 11: (8 + 10 + 11) / 3 = 9,67.
	var text := summarize(runs)
	var row := "| bow | kite | start | 3 | 8 / 10 / ≥11 | ≥9.7 ± 1.5 | 8 | ≥11 |"
	var ok_row := text.contains(row)
	print(("PASS " if ok_row else "FAIL ") + "сводка трёх заходов: строка «%s»" % row)
	var at := []
	for kit in ["start", "t3", "t5"]:
		at.append(text.find("| bow | kite | %s |" % kit))
	var ok_order: bool = at[0] >= 0 and at[0] < at[1] and at[1] < at[2]
	print(("PASS " if ok_order else "FAIL ") + "наборы в таблице по порядку start, t3, t5: позиции %s" % str(at))
	var ok_range := text.contains("| bow | kite | start | 1–5 | 15 | 0.50 | 20.0 | 4.0 |")
	print(("PASS " if ok_range else "FAIL ") + "отрезок глубины 1–5: 15 комнат, урон 0,50 максимума, бой 20 с, переход 4 с")
	var fails := int(not ok_row) + int(not ok_order) + int(not ok_range)
	print("ИТОГ: проверок 3, провалов %d" % fails)

func load_runs() -> Array:
	var runs := []
	var dir := DirAccess.open(in_dir.path_join("res"))
	if dir == null:
		push_error("нет папки " + in_dir.path_join("res"))
		return runs
	for name in dir.get_files():
		if not name.ends_with(".jsonl"):
			continue
		var f := FileAccess.open(in_dir.path_join("res").path_join(name), FileAccess.READ)
		while not f.eof_reached():
			var line := f.get_line().strip_edges()
			if line != "":
				var r = JSON.parse_string(line)
				if r is Dictionary and r.get("mode", "") == "endless":
					runs.append(r)
	return runs

func mean(xs: Array) -> float:
	if xs.is_empty():
		return 0.0
	var s := 0.0
	for x in xs:
		s += x
	return s / xs.size()

func sd(xs: Array) -> float:
	if xs.size() < 2:
		return 0.0
	var m := mean(xs)
	var s := 0.0
	for x in xs:
		s += (x - m) * (x - m)
	return sqrt(s / (xs.size() - 1))

func kit_weapon(kit: String) -> String:
	return kit.get_slice("_", 0)

func kit_stage(kit: String) -> String:
	return kit.substr(kit.find("_") + 1)

func order_of(r: Dictionary) -> int:
	var w := WEAPON_ORDER.find(kit_weapon(r["kit"]))
	var k := KIT_ORDER.find(kit_stage(r["kit"]))
	return (w if w >= 0 else 9) * 100 + (k if k >= 0 else 99)

# Глубина захода: комната смерти или (упор в предел) число зачищенных со знаком «≥».
func depth_of(r: Dictionary) -> int:
	return int(r["death_depth"]) if r["end"] == "death" else int(r["rooms_cleared"])

func depth_text(r: Dictionary) -> String:
	return str(depth_of(r)) if r["end"] == "death" else "≥%d" % depth_of(r)

func groups(runs: Array) -> Array:
	var by := {}
	for r in runs:
		var key: String = "%s|%s" % [r["kit"], r["style"]]
		if not by.has(key):
			by[key] = []
		by[key].append(r)
	var keys := by.keys()
	keys.sort_custom(func(a, b):
		var ra: Dictionary = by[a][0]
		var rb: Dictionary = by[b][0]
		return order_of(ra) < order_of(rb) or (order_of(ra) == order_of(rb) and String(ra["style"]) < String(rb["style"])))
	var out := []
	for k in keys:
		var list: Array = by[k]
		list.sort_custom(func(a, b): return int(a["seed"]) < int(b["seed"]))
		out.append(list)
	return out

func summarize(runs: Array) -> String:
	var t := "# Бесконечный режим: заходы бота до смерти\n\n"
	t += "Заходов: %d.\n\n" % runs.size()
	t += "| Оружие | Стиль | Набор | Заходов | Глубина по зёрнам | Среднее ± σ | Мин | Макс | Бой комнаты, с | Урон за комнату | Зелий за заход | Воскрешений | Тайм-аутов / переносов |\n"
	t += "|---|---|---|---|---|---|---|---|---|---|---|---|---|\n"
	for list in groups(runs):
		var r0: Dictionary = list[0]
		var depths := []
		var texts := []
		var capped := false
		var times := []
		var dmg := []
		var potions := []
		var revives := []
		var timeouts := 0
		var teleports := 0
		for r in list:
			depths.append(float(depth_of(r)))
			texts.append(depth_text(r))
			capped = capped or r["end"] != "death"
			potions.append(float(r.get("potions_picked", 0)))
			revives.append(float(r.get("revives", 0)))
			timeouts += int(r.get("timeouts", 0))
			teleports += int(r.get("teleports", 0))
			for room in r["rooms"]:
				times.append(float(room["time"]))
				dmg.append(float(room["dmg_post"]) / maxf(float(room["max_hp"]), 1.0))
		var lo := 1e9
		var hi := -1e9
		var lo_t := ""
		var hi_t := ""
		for i in list.size():
			if depths[i] < lo:
				lo = depths[i]
				lo_t = texts[i]
			if depths[i] > hi or (depths[i] == hi and texts[i].begins_with("≥")):
				hi = depths[i]
				hi_t = texts[i]
		var pre := "≥" if capped else ""
		t += "| %s | %s | %s | %d | %s | %s%.1f ± %.1f | %s | %s | %.1f | %.2f | %.1f | %.1f | %d / %d |\n" % [
			kit_weapon(r0["kit"]), r0["style"], kit_stage(r0["kit"]), list.size(), " / ".join(texts), pre, mean(depths),
			sd(depths), lo_t, hi_t, mean(times), mean(dmg), mean(potions), mean(revives), timeouts, teleports]

	t += "\n## Комнаты по отрезкам глубины\n\n"
	t += "Среднее по всем комнатам отрезка всех зёрен набора, включая комнату смерти. Урон — в долях максимума здоровья героя.\n\n"
	t += "| Оружие | Стиль | Набор | Глубина | Комнат | Урон за комнату | Бой, с | Переход, с |\n"
	t += "|---|---|---|---|---|---|---|---|\n"
	for list in groups(runs):
		var r0: Dictionary = list[0]
		for rg in RANGES:
			var n := 0
			var dmg := []
			var times := []
			var gaps := []
			for r in list:
				for room in r["rooms"]:
					var d: int = room["depth"]
					if d >= rg[0] and d <= rg[1]:
						n += 1
						dmg.append(float(room["dmg_post"]) / maxf(float(room["max_hp"]), 1.0))
						times.append(float(room["time"]))
						if not room.get("died", false):
							gaps.append(float(room.get("gap", 0.0)))
			if n == 0:
				continue
			var label: String = "%d–%d" % [rg[0], rg[1]] if rg[1] < 1000 else "%d+" % rg[0]
			t += "| %s | %s | %s | %s | %d | %.2f | %.1f | %.1f |\n" % [kit_weapon(r0["kit"]), r0["style"], kit_stage(r0["kit"]),
				label, n, mean(dmg), mean(times), mean(gaps)]
	return t
