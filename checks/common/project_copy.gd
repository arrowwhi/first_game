extends RefCounted
## Копия проекта для сценариев админки: они пишут файлы `data/`, поэтому работают не в рабочей копии, а в её клоне
## внутри CHECKS_TMP. Внешний запуск сценария делает клон и гоняет в нём фазы отдельными процессами Godot.

const PHASE_LIMIT := 400  # секунд на один процесс внутри

var _tmp: String
var _root_dir: String
## Папка копии.
var proj: String

func _init(tmp: String) -> void:
	_tmp = tmp
	_root_dir = ProjectSettings.globalize_path("res://").trim_suffix("/")
	proj = tmp.path_join("proj")

## Команда оболочки: [код выхода, вывод]. Идёт через файл скрипта: строку из аргумента «bash -c» Godot на macOS
## передаёт дальше так, что кавычки и переменные в ней теряются.
func sh(cmd: String) -> Array:
	var path := _tmp.path_join("cmd.sh")
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(cmd + "\n")
	f.close()
	var out := []
	var code := OS.execute("bash", [path], out, true)
	return [code, "".join(out)]

## Клонирует проект (клон APFS, без .git, build и .claude). Пусто — готово, иначе текст ошибки.
func make() -> String:
	var r := sh("rm -rf '%s' && mkdir -p '%s' && cd '%s' && shopt -s dotglob && for f in *; do case \"$f\" in .git|build|.claude) continue;; esac; cp -cR \"$f\" '%s/' || exit 1; done" % [proj, proj, _root_dir, proj])
	if r[0] == 0 and FileAccess.file_exists(proj + "/project.godot"):
		return ""
	return "код %d: %s" % [r[0], str(r[1]).strip_edges()]

## Что git считает изменённым в данных и снимке рабочей копии: до и после сценария должно совпасть.
func data_status() -> String:
	return sh("cd '%s' && git status --porcelain -- data tests" % _root_dir)[1]

## Запуск Godot в копии с пределом времени (perl alarm: в macOS нет timeout). Вывод — в журнал раннера; строку ИТОГ
## внутреннего процесса раннер не видит. Возвращает [код выхода, строк PASS, строк FAIL].
func run_inside(title: String, args: String) -> Array:
	var cmd := "cd '%s' && perl -e 'alarm shift; exec @ARGV' %d '%s' --headless --path . --fixed-fps 60 %s 2>&1" % [
		proj, PHASE_LIMIT, OS.get_executable_path(), args]
	print("--- ", title)
	var r := sh(cmd)
	var passed := 0
	var failed := 0
	for line in String(r[1]).split("\n"):
		if line.begins_with("ИТОГ:"):
			print("  (внутри) ", line)
			continue
		print(line)
		if line.begins_with("PASS "): passed += 1
		elif line.begins_with("FAIL "): failed += 1
	return [r[0], passed, failed]
