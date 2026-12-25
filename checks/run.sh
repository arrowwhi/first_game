#!/usr/bin/env bash
# Проверочные сценарии проекта: сборка, тесты Core, импорт, запуск сцен, сценарии -s, утечки при сборке мусора.
# Подробности: ./checks/run.sh --help и docs/Архитектура/Проверочные сценарии.md.
# Пишется под bash 3.2 (стоит в macOS): без ассоциативных массивов и mapfile.

set -u

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CHECKS="$ROOT/checks"
SELF="$CHECKS/run.sh"
MANIFEST="$CHECKS/scenarios.txt"
export PATH="/usr/local/share/dotnet:$PATH"
export DOTNET_CLI_UI_LANGUAGE=en
GODOT="${GODOT:-godot-mono}"

# Таймаут сценария: CHECKS_SCENARIO_TIMEOUT, если задан, иначе втрое больше примерного времени из манифеста,
# но не меньше 180 с. Таймаут сцены и импорта — CHECKS_SCENE_TIMEOUT или 180 с.
SCENARIO_TIMEOUT="${CHECKS_SCENARIO_TIMEOUT:-}"
SCENE_TIMEOUT="${CHECKS_SCENE_TIMEOUT:-180}"

# Каталог user:// проекта называется по config/name из project.godot.
PROJECT_NAME=$(sed -n 's/^config\/name="\(.*\)"$/\1/p' "$ROOT/project.godot" | head -1)
PROJECT_NAME="${PROJECT_NAME:-[unnamed project]}"
# Где лежит user:// при заданном HOME (macOS и Linux).
userdir_of_home() {
	if [ "$(uname)" = "Darwin" ]; then
		echo "$1/Library/Application Support/Godot/app_userdata/$PROJECT_NAME"
	else
		echo "$1/.local/share/godot/app_userdata/$PROJECT_NAME"
	fi
}

# Строки журнала Godot, которые считаются сбоем, если допуск сценария их не разрешает.
PROBLEM_RE='^(ERROR|WARNING|SCRIPT ERROR|SCRIPT WARNING|USER ERROR|USER WARNING)|leaked at exit|Leaked unsafe|ObjectDB instances|Handle is not initialized|recursive_mutex|libc\+\+'

# Главные сцены захода: каждая запускается без окна, как сцены *_test.tscn, и гоняется --gc раз
# с DOTNET_GCgen0size=0x4000. Список через пробел; новая главная сцена — одно слово здесь.
MAIN_SCENES="res://app/main.tscn res://app/main_endless.tscn"

usage() {
	cat <<'EOF'
Использование: checks/run.sh [ключи] [имя ...]

Без имён и групп — полный прогон:
  1. dotnet build Game.csproj --no-incremental (0 ошибок и 0 предупреждений обязательно);
  2. dotnet test tests/Game.Core.Tests.csproj;
  3. godot-mono --headless --path . --import;
  4. параллельно: стартовая сцена проекта (меню), главные сцены и все *_test.tscn, *_sandbox.tscn,
     *_check.tscn с --quit-after 300; каждая главная сцена N раз с DOTNET_GCgen0size=0x4000 (нет «leak»,
     «ERROR», «libc++»); все сценарии из checks/scenarios.txt через -s с --fixed-fps 60.
Главные сцены перечислены одним списком MAIN_SCENES в начале раннера (сейчас res://app/main.tscn
и res://app/main_endless.tscn).
Каждый Godot запускается с HOME=<папка прогона>/home/<запуск>: user:// (сохранение, настройки, журналы)
уезжает туда, настоящий каталог пользователя игра не читает и не пишет. dotnet build и test идут с настоящим
HOME. Запуск, записавший user://save.json или user://settings.cfg в своём HOME, — провал.
До и после прогона сравниваются настоящие save.json и settings.cfg этого проекта (контрольная сумма и время
изменения), список файлов его каталога user:// и вывод git status: любое изменение — провал.
Код выхода 1 при любом провале.

С именами или --group — сборка, импорт и только выбранные сценарии (без тестов, сцен и прогонов GC).
Имя — как в --list (camp/camp_cycle, items/named_items:one), без папки (named_items:one), без режима
(items/named_items, named_items — все режимы).

Один прогон на все рабочие копии репозитория. Прогон (полный и по именам) берёт замок — каталог
checks-run.lock в общем каталоге git (git rev-parse --git-common-dir), внутри файл pid с номером процесса
и временем его запуска. Занят — раннер пишет «жду прогон pid N» и ждёт; замок, чей процесс уже не жив,
снимает сам. Свой замок снимает при выходе, в том числе по Ctrl+C и kill (INT, TERM): тогда же
останавливает свои запуски Godot. --help, --list и --check-out замок не берут.

Ключи:
  --group <имя>   сценарии одной папки checks/<имя>/ (можно повторять)
  --quick         без долгих заходов (метка long в scenarios.txt) и без прогонов GC
  --window        добавить сценарии с меткой window: они открывают настоящее окно (снимки, полный экран,
                  растяжение интерфейса) и мешают работать, поэтому по умолчанию не запускаются
  --list          показать сценарии: имя, примерное время, метки, аргументы
  --jobs <N>      сколько Godot запускать одновременно (по умолчанию 7)
  --gc <N>        сколько раз гонять каждую главную сцену с DOTNET_GCgen0size=0x4000 (по умолчанию 5)
  --no-wait       не ждать чужой прогон: если замок занят живым процессом, выйти с кодом 3
  --check-out     только проверить папку прогона и сказать, что с ней будет (clean, empty, new), без запуска
  --out <папка>   папка прогона: логи, итоги, временные файлы сценариев, подменённые HOME. По умолчанию
                  $CHECKS_OUT или ${TMPDIR:-/tmp}/game_checks/<имя папки репозитория>. Чистится перед
                  прогоном, только если её создал раннер (лежит метка .checks_run) или она пуста
  -h, --help      эта справка

Переменные окружения: GODOT (команда Godot, по умолчанию godot-mono), CHECKS_SCENARIO_TIMEOUT (секунды
на сценарий; по умолчанию втрое больше времени из манифеста, не меньше 180) и CHECKS_SCENE_TIMEOUT (на сцену
и импорт, по умолчанию 180). Строка SCRIPT ERROR, не разрешённая допуском, сразу останавливает Godot: после
await ошибка скрипта не завершает процесс, и без этого провал был бы виден только по таймауту.

Сценарий получает CHECKS_TMP — свою временную папку внутри папки прогона. Ожидаемые строки ERROR/WARNING
сценария разрешаются файлом <сценарий>.allow рядом с .gd: по шаблону grep -E на строку, «#» — комментарий.

Метки сценария в checks/scenarios.txt — через запятую без пробелов, «-» — меток нет:
  long            долгий заход: пропускается с --quick
  window          настоящее окно: только с --window
  env:ИМЯ=ЗНАЧЕНИЕ  переменная окружения для Godot этого сценария, например env:DOTNET_GCgen0size=0x4000;
                  меток env может быть несколько. Неизвестная метка — провал прогона.
Пример: long,env:DOTNET_GCgen0size=0x4000.
EOF
}

# ---------- Манифест ----------

# Строки манифеста без комментариев: «имя файл секунд метки [аргументы...]».
manifest_lines() {
	grep -vE '^[[:space:]]*(#|$)' "$MANIFEST"
}

manifest_get() { # $1 имя → строка манифеста
	manifest_lines | awk -v n="$1" '$1 == n { print; exit }'
}

# Метки сценария — четвёртая колонка манифеста, через запятую. has_tag <метки> <метка>: есть ли метка в списке.
has_tag() {
	case ",$1," in
		*",$2,"*) return 0 ;;
	esac
	return 1
}

# Переменные окружения из меток env:ИМЯ=ЗНАЧЕНИЕ, по одной на строку («ИМЯ=ЗНАЧЕНИЕ»).
tag_envs() {
	echo "$1" | tr ',' '\n' | sed -n 's/^env://p'
}

# Неверные метки списка $1 по одной на строку; пусто — все верны. «-» — меток нет.
bad_tags() {
	[ "$1" = "-" ] && return 0
	echo "$1" | tr ',' '\n' | while read -r t; do
		case "$t" in
			long|window) ;;
			env:*) echo "${t#env:}" | grep -qE '^[A-Za-z_][A-Za-z0-9_]*=[^[:space:]]+$' || echo "«$t»" ;;
			*) echo "«$t»" ;;
		esac
	done
}

safe_name() { # имя сценария → имя файла журнала
	echo "$1" | tr '/:' '__'
}

# ---------- Один запуск (вызывается из xargs как run.sh --job ...) ----------

# Проблемные строки журнала минус допуски из файла $2 (если есть).
problems() {
	grep -E "$PROBLEM_RE" "$1" | allowed "${2:-}"
}

# Запуск Godot: свой HOME, ограничение по времени и остановка на первой SCRIPT ERROR.
# run_godot <имя запуска> <секунд> <журнал> <файл допусков или ""> <аргументы Godot...>
# Ставит GODOT_CODE (код выхода) и GODOT_STOP (почему остановлен раннером, пусто — вышел сам).
# Godot не падает на ошибке скрипта: после await сценарий просто не дойдёт до quit(). Поэтому журнал
# проверяется раз в секунду, а процесс останавливается сразу.
run_godot() {
	local name="$1" limit="$2" log="$3" allow="$4" home pid start
	shift 4
	home="$OUT/home/$(safe_name "$name")"
	rm -rf "$home"
	mkdir -p "$home"
	(cd "$ROOT" && HOME="$home" exec "$GODOT" "$@") > "$log" 2>&1 &
	pid=$!
	start=$SECONDS
	GODOT_STOP=""
	while kill -0 "$pid" 2>/dev/null; do
		if [ $((SECONDS - start)) -ge "$limit" ]; then
			GODOT_STOP="таймаут $limit с"
		elif [ -n "$(grep '^SCRIPT ERROR' "$log" | allowed "$allow")" ]; then
			GODOT_STOP="остановлен на SCRIPT ERROR"
		fi
		if [ -n "$GODOT_STOP" ]; then
			kill -TERM "$pid" 2>/dev/null
			sleep 3
			kill -KILL "$pid" 2>/dev/null
			break
		fi
		sleep 1
	done
	# stderr у wait закрыт: иначе bash печатает «Terminated: 15 (…)» об остановленном процессе в живой вывод.
	wait "$pid" 2>/dev/null
	GODOT_CODE=$?
	GODOT_WROTE=""
	local f ud
	ud=$(userdir_of_home "$home")
	for f in save.json settings.cfg; do
		[ -e "$ud/$f" ] && GODOT_WROTE="$GODOT_WROTE user://$f"
	done
	return 0
}

# Строки со stdin минус допуски из файла $1 (если он есть и не пуст).
allowed() {
	if [ -n "${1:-}" ] && [ -f "$1" ] && grep -qvE '^[[:space:]]*(#|$)' "$1"; then
		grep -vE -f <(grep -vE '^[[:space:]]*(#|$)' "$1")
	else
		cat
	fi
}

# Общая часть итога запуска: остановка раннером и запись в user:// подменённого HOME — провал.
# Меняет переменные status и note вызывающей функции: в bash область видимости local динамическая.
godot_verdict() {
	if [ -n "$GODOT_STOP" ]; then
		status=fail
		note="$note, $GODOT_STOP"
	fi
	if [ -n "$GODOT_WROTE" ]; then
		status=fail
		note="$note, записан$GODOT_WROTE"
	fi
}

result() { # вид имя статус проверок провалов лишних секунд журнал примечание
	printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$@" > "$OUT/results/$(safe_name "$2").tsv"
	local mark="ok  "
	[ "$3" = "ok" ] || mark="FAIL"
	printf '[%s] %-48s %4ss  %s\n' "$mark" "$2" "$7" "$9"
}

job_scene() { # $1 — res://путь или «menu» (стартовая сцена проекта)
	local name="scene:${1#res://}" log start code n note status
	log="$OUT/logs/$(safe_name "$name").log"
	start=$SECONDS
	if [ "$1" = "menu" ]; then
		run_godot "$name" "$SCENE_TIMEOUT" "$log" "" --headless --path . --quit-after 300
	else
		run_godot "$name" "$SCENE_TIMEOUT" "$log" "" --headless --path . "$1" --quit-after 300
	fi
	code=$GODOT_CODE
	n=$(problems "$log" | wc -l | tr -d ' ')
	status=ok
	note="код $code"
	[ "$code" -eq 0 ] || status=fail
	[ "$n" -eq 0 ] || status=fail
	if grep -q 'ItemDataCheck:' "$log" && ! grep -q 'ItemDataCheck: OK' "$log"; then
		status=fail
		note="$note, $(grep -o 'ItemDataCheck:.*' "$log" | head -1)"
	fi
	godot_verdict
	result scene "$name" "$status" - - "$n" $((SECONDS - start)) "$log" "$note"
}

job_gc() { # $1 — «res://главная_сцена.tscn#номер прогона»
	local scene="${1%#*}" k="${1##*#}" name log start code n status note
	# Имя запуска по файлу сцены: gc:main#1 для res://app/main.tscn.
	name="gc:$(basename "$scene" .tscn)#$k"
	log="$OUT/logs/$(safe_name "$name").log"
	start=$SECONDS
	# Каждый запуск — отдельный процесс xargs, поэтому export не задевает другие запуски.
	export DOTNET_GCgen0size=0x4000
	run_godot "$name" "$SCENE_TIMEOUT" "$log" "" --headless --path . "$scene" --quit-after 300
	code=$GODOT_CODE
	n=$(grep -ciE 'leak|ERROR|libc\+\+' "$log")
	status=ok
	note="код $code"
	[ "$code" -eq 0 ] && [ "$n" -eq 0 ] || status=fail
	godot_verdict
	result gc "$name" "$status" - - "$n" $((SECONDS - start)) "$log" "$note"
}

job_scenario() { # $1 — имя из манифеста
	local line file secs tags head limit args log tmp allow start code total fails failed_lines n status note envs kv
	line=$(manifest_get "$1")
	file=$(echo "$line" | awk '{ print $2 }')
	secs=$(echo "$line" | awk '{ print $3 }')
	tags=$(echo "$line" | awk '{ print $4 }')
	# Сценарии с меткой window идут в настоящем окне (без --headless): снимки, полный экран, растяжение.
	# Звука нет и в окне: --headless даёт драйвер Dummy, окну он задаётся явно (игра с шага 12 звучит, а раннер
	# идёт, пока пользователь за машиной).
	head="--headless"
	has_tag "$tags" window && head="--audio-driver Dummy"
	limit="$SCENARIO_TIMEOUT"
	if [ -z "$limit" ]; then
		limit=$((secs * 3))
		[ "$limit" -ge 180 ] || limit=180
	fi
	args=$(echo "$line" | awk '{ for (i = 5; i <= NF; i++) printf "%s%s", $i, (i < NF ? " " : "") }')
	log="$OUT/logs/$(safe_name "$1").log"
	tmp="$OUT/tmp/$(safe_name "$1")"
	allow="$CHECKS/${file%.gd}.allow"
	mkdir -p "$tmp"
	export CHECKS_TMP="$tmp"
	# Метки env:ИМЯ=ЗНАЧЕНИЕ — окружение Godot этого сценария. Задание — свой процесс xargs, export других не задевает.
	envs=$(tag_envs "$tags")
	while IFS= read -r kv; do
		[ -n "$kv" ] && export "$kv"
	done <<EOF_ENVS
$envs
EOF_ENVS
	start=$SECONDS
	if [ -n "$args" ]; then
		# Аргументы манифеста не содержат пробелов внутри, поэтому разбиение по словам здесь намеренное.
		# shellcheck disable=SC2086
		run_godot "$1" "$limit" "$log" "$allow" $head --path . --fixed-fps 60 -s "$CHECKS/$file" -- $args
	else
		# shellcheck disable=SC2086
		run_godot "$1" "$limit" "$log" "$allow" $head --path . --fixed-fps 60 -s "$CHECKS/$file"
	fi
	code=$GODOT_CODE
	total=$(sed -n 's/^ИТОГ: проверок \([0-9]*\), провалов \([0-9]*\).*/\1/p' "$log" | tail -1)
	fails=$(sed -n 's/^ИТОГ: проверок \([0-9]*\), провалов \([0-9]*\).*/\2/p' "$log" | tail -1)
	failed_lines=$(grep -c '^FAIL ' "$log")
	n=$(problems "$log" "$allow" | wc -l | tr -d ' ')
	status=ok
	note="код $code"
	if [ -z "$total" ]; then
		status=fail
		total=-
		fails=-
		note="$note, нет строки ИТОГ"
	elif [ "$fails" -ne 0 ] || [ "$failed_lines" -ne 0 ]; then
		status=fail
	fi
	[ "$code" -eq 0 ] || status=fail
	[ "$n" -eq 0 ] || status=fail
	[ "$failed_lines" -eq 0 ] || note="$note, строк FAIL: $failed_lines"
	[ -z "$envs" ] || note="$note, env $(echo $envs)"
	godot_verdict
	result scenario "$1" "$status" "$total" "$fails" "$n" $((SECONDS - start)) "$log" "$note"
}

if [ "${1:-}" = "--job" ]; then
	: "${OUT:?OUT задаёт основной прогон}"
	kind="${2%%|*}"
	arg="${2#*|}"
	case "$kind" in
		scene) job_scene "$arg" ;;
		gc) job_gc "$arg" ;;
		scenario) job_scenario "$arg" ;;
	esac
	exit 0
fi

# ---------- Разбор ключей ----------

JOBS=7
GC_RUNS=5
QUICK=0
LIST=0
CHECK_OUT_ONLY=0
WINDOW=0
NO_WAIT=0
SEL_GROUPS=""
SEL_NAMES=""
TMP_ROOT="${TMPDIR:-/tmp}"
OUT="${CHECKS_OUT:-${TMP_ROOT%/}/game_checks/$(basename "$ROOT")}"
while [ $# -gt 0 ]; do
	case "$1" in
		-h|--help) usage; exit 0 ;;
		--group) SEL_GROUPS="$SEL_GROUPS $2"; shift ;;
		--quick) QUICK=1 ;;
		--window) WINDOW=1 ;;
		--list) LIST=1 ;;
		--jobs) JOBS="$2"; shift ;;
		--gc) GC_RUNS="$2"; shift ;;
		--out) OUT="$2"; shift ;;
		--check-out) CHECK_OUT_ONLY=1 ;;
		--no-wait) NO_WAIT=1 ;;
		-*) echo "Неизвестный ключ: $1" >&2; usage >&2; exit 2 ;;
		*) SEL_NAMES="$SEL_NAMES $1" ;;
	esac
	shift
done
# Пустой --out и корень диска («/», «//») отвергаются до любых преобразований пути.
case "$OUT" in
	""|*[!/]*) ;;
	*) echo "Папка прогона «$OUT» не подходит: корень диска." >&2; exit 2 ;;
esac
if [ -z "$OUT" ]; then
	echo "Папка прогона не задана (пустой --out)." >&2
	exit 2
fi
while [ "${OUT%/}" != "$OUT" ]; do
	OUT="${OUT%/}"
done
# Относительный --out — от текущей папки, а не от корня репозитория: переводим в абсолютный сразу.
case "$OUT" in
	/*) ;;
	*) OUT="$PWD/$OUT" ;;
esac

# Проверка папки прогона. Ставит OUT (без символических ссылок в родителях) и OUT_ACTION: clean — папка
# создана раннером (лежит метка), её можно удалить; empty — пустая папка; new — папки нет. Иначе выход с отказом.
MARK=".checks_run"
refuse_out() {
	echo "Папка прогона $OUT не подходит: $1. Укажите другую через --out." >&2
	exit 2
}
# Правила отказа для пути $1 (абсолютного): корень, HOME, репозиторий, их родители, папки внутри репозитория.
out_rules() {
	local p="$1" root_real home_real
	root_real="$(cd "$ROOT" && pwd -P)"
	home_real="$(cd "$HOME" && pwd -P)"
	case "$(basename "$p")" in
		""|.|..|/) refuse_out "пустое имя, корень или . / .." ;;
	esac
	for r in "$ROOT" "$root_real"; do
		case "$p" in "$r") refuse_out "это репозиторий" ;; esac
		case "$r/" in "$p/"*) refuse_out "внутри неё лежит репозиторий" ;; esac
		case "$p/" in "$r/"*) refuse_out "она внутри репозитория (прогон изменил бы git status)" ;; esac
	done
	for r in "$HOME" "$home_real"; do
		case "$p" in "$r") refuse_out "это HOME" ;; esac
		case "$r/" in "$p/"*) refuse_out "внутри неё лежит HOME" ;; esac
	done
}
check_out() {
	# Сначала правила для пути как он задан, и только потом создание родителя: отказ ничего не создаёт.
	out_rules "$OUT"
	mkdir -p "$(dirname "$OUT")" || refuse_out "нельзя создать родительскую папку"
	OUT="$(cd "$(dirname "$OUT")" && pwd -P)/$(basename "$OUT")"
	out_rules "$OUT"
	OUT_ACTION=new
	if [ -e "$OUT" ] || [ -L "$OUT" ]; then
		if [ -d "$OUT" ] && [ ! -L "$OUT" ] && [ -f "$OUT/$MARK" ]; then
			OUT_ACTION=clean
		elif [ -d "$OUT" ] && [ ! -L "$OUT" ] && [ -z "$(ls -A "$OUT")" ]; then
			OUT_ACTION=empty
		else
			refuse_out "она уже есть, не пуста и не создана раннером (нет метки $MARK). Если это папка прогона от прежней версии раннера, удалите её один раз руками: rm -r '$OUT'"
		fi
	fi
}
if [ "$LIST" -eq 1 ]; then
	printf '%-40s %6s  %-8s %s\n' "name" "sec" "tags" "args"
	manifest_lines | awk '{ a = ""; for (i = 5; i <= NF; i++) a = a $i " "; printf "%-40s %6s  %-8s %s\n", $1, $3, $4, a }'
	exit 0
fi

check_out
if [ "$CHECK_OUT_ONLY" -eq 1 ]; then
	echo "$OUT_ACTION $OUT"
	exit 0
fi

# Отбор сценариев: имена, группы, --quick. Порядок — по убыванию примерного времени.
selected() {
	manifest_lines | while read -r name file secs tags rest; do
		local take=1 base="${name%%:*}" g
		if [ -n "$SEL_NAMES$SEL_GROUPS" ]; then
			take=0
			for g in $SEL_GROUPS; do
				[ "${name%%/*}" = "$g" ] && take=1
			done
			for g in $SEL_NAMES; do
				if [ "$name" = "$g" ] || [ "${name#*/}" = "$g" ] || [ "$base" = "$g" ] || [ "${base##*/}" = "$g" ]; then
					take=1
				fi
			done
		fi
		if [ "$QUICK" -eq 1 ] && has_tag "$tags" long; then
			take=0
		fi
		# Оконные сценарии открывают окно поверх работы пользователя: только по ключу --window.
		if has_tag "$tags" window && [ "$WINDOW" -eq 0 ]; then
			take=0
		fi
		[ "$take" -eq 1 ] && echo "$secs $name"
	done | sort -rn | awk '{ print $2 }'
}

FULL=1
[ -n "$SEL_NAMES$SEL_GROUPS" ] && FULL=0
SCENARIOS=$(selected)
if [ -z "$SCENARIOS" ]; then
	echo "Не выбран ни один сценарий. Список: checks/run.sh --list" >&2
	exit 2
fi
for g in $SEL_NAMES; do
	if ! manifest_lines | awk -v n="$g" '{ b = $1; sub(/:.*/, "", b); s = b; sub(/.*\//, "", s); m = $1; sub(/^[^\/]*\//, "", m); if ($1 == n || m == n || b == n || s == n) f = 1 } END { exit !f }'; then
		echo "Нет такого сценария: $g. Список: checks/run.sh --list" >&2
		exit 2
	fi
done

# ---------- Замок прогона ----------

# Один прогон на все рабочие копии репозитория: прогон держит до --jobs Godot одновременно, и два прогона сразу
# уводят долгие заходы в таймаут. Замок — каталог checks-run.lock в общем каталоге git (git rev-parse
# --git-common-dir), он один у всех рабочих копий (git worktree).
#
# В каталоге замка всегда ровно одна отметка:
#   pid       — держатель: номер процесса раннера, время его запуска (по нему номер, доставшийся другому
#               процессу, не сойдёт за живой прогон), рабочая копия и время взятия замка;
#   reap.<N>  — тот же файл, который ждущий N забрал себе, чтобы снять замок мёртвого держателя.
# Правила, на которых держится замок:
#   1. Каталог замка появляется сразу с файлом pid: раннер готовит рядом свой каталог и переименовывает его
#      в checks-run.lock (rename(2) атомарен; занятое имя не перезаписывается — непустой каталог не заменить).
#      Замка без отметки, который создатель ещё не успел подписать, не бывает.
#   2. Снять мёртвый замок можно, только забрав его отметку переименованием (pid → reap.$$): из нескольких
#      ждущих это удаётся одному. Забравший сверяет содержимое с тем, что видел мёртвым; не совпало — отметка
#      чужая (замок успел смениться), её возвращают на место, каталог не трогают.
#   3. Каталог замка переименовывают в сторону и удаляют только держатель и ждущий, забравший отметку
#      мёртвого держателя. Живой замок никто, кроме держателя, не удаляет.
lock_path() {
	local common
	common=$(cd "$ROOT" && git rev-parse --git-common-dir 2>/dev/null)
	if [ -n "$common" ] && common=$(cd "$ROOT" && cd "$common" 2>/dev/null && pwd -P); then
		echo "$common/checks-run.lock"
	else
		echo "${TMP_ROOT%/}/game_checks/checks-run.lock"
	fi
}
LOCK=$(lock_path)
LOCK_OWNED=0

# pid → время запуска процесса (пусто — процесса нет). LC_ALL=C: формат lstart на macOS зависит от локали,
# а раннеры двух рабочих копий могут идти с разными LC_ALL и LC_TIME.
proc_start() {
	LC_ALL=C ps -o lstart= -p "$1" 2>/dev/null | sed 's/^ *//; s/ *$//'
}
MY_START=$(proc_start $$)

holder_alive() { # pid время_запуска → жив ли тот же процесс
	[ -n "$1" ] && [ -n "$2" ] && [ "$(proc_start "$1")" = "$2" ]
}

# Пытается взять замок (правило 1). Код 0 — замок наш и подписан нашим pid.
try_acquire() {
	local new="$LOCK.new.$$" nested
	nested="$LOCK/$(basename "$new")"
	rm -rf "$new"
	mkdir "$new" 2>/dev/null || return 1
	if ! printf '%s\n%s\n%s\n%s\n' "$$" "$MY_START" "$ROOT" "$(date '+%Y-%m-%d %H:%M:%S')" > "$new/pid"; then
		rm -rf "$new"
		return 1
	fi
	# Имя свободно — mv делает rename(2). Занято — rename не проходит (каталог непустой), и mv кладёт наш
	# каталог внутрь чужого замка: тогда забрать его оттуда.
	if ! mv "$new" "$LOCK" 2>/dev/null; then
		rm -rf "$new"
		return 1
	fi
	if [ -d "$nested" ]; then
		rm -rf "$nested"
		return 1
	fi
	# Запись проверяется, а не принимается на веру: замок наш, только если в нём наша подпись.
	[ "$(sed -n 1p "$LOCK/pid" 2>/dev/null)" = "$$" ] && [ "$(sed -n 2p "$LOCK/pid" 2>/dev/null)" = "$MY_START" ]
}

# Снимает замок мёртвого держателя (правила 2 и 3). $1 — имя отметки (pid или reap.<N>), $2 и $3 — номер
# и время запуска держателя, каким его видел ждущий; для reap.<N> пусто: сверяется то, что внутри.
reap_lock() {
	local mark="$LOCK/reap.$$" trash="$LOCK.stale.$$" pid start
	mv "$LOCK/$1" "$mark" 2>/dev/null || return 0
	pid=$(sed -n 1p "$mark" 2>/dev/null)
	start=$(sed -n 2p "$mark" 2>/dev/null)
	if { [ -n "$2" ] && { [ "$pid" != "$2" ] || [ "$start" != "$3" ]; }; } || holder_alive "$pid" "$start"; then
		# Отметка чужая или держатель жив: вернуть её на место и ничего не удалять.
		mv "$mark" "$LOCK/pid" 2>/dev/null
		return 0
	fi
	# Отметка в каталоге наша, держатель мёртв: каталог больше никто не тронет (правило 3).
	rm -rf "$trash"
	mv "$LOCK" "$trash" && rm -rf "$trash"
	echo "Снят замок прогона, чей процесс уже не жив (pid ${pid:-не записан}): $LOCK"
}

# Каталоги и файлы рядом с замком, которые оставил раннер, убитый посреди взятия, снятия или освобождения
# (checks-run.lock.new.<N>, .stale.<N>, .released.<N>, .dead.<N>). Удаляются, только если процесса N уже нет.
clean_leftovers() {
	local d n
	for d in "$LOCK".new.* "$LOCK".stale.* "$LOCK".released.* "$LOCK".dead.*; do
		[ -e "$d" ] || continue
		n="${d##*.}"
		case "$n" in
			""|*[!0-9]*) continue ;;
		esac
		[ "$n" = "$$" ] && continue
		kill -0 "$n" 2>/dev/null || rm -rf "$d"
	done
}

take_lock() {
	local waited_for="" pid start where since reaper fake unmarked_since="" left
	# Сколько ждать каталог без отметки, прежде чем снять его, в секундах.
	local unmarked_limit=10
	if [ -z "$MY_START" ]; then
		echo "Не удалось узнать время запуска раннера (LC_ALL=C ps -o lstart= -p $$ ничего не дал): без него замок прогона не взять." >&2
		exit 2
	fi
	mkdir -p "$(dirname "$LOCK")"
	clean_leftovers
	while :; do
		if try_acquire; then
			LOCK_OWNED=1
			return 0
		fi
		if [ -f "$LOCK/pid" ]; then
			unmarked_since=""
			pid=$(sed -n 1p "$LOCK/pid" 2>/dev/null)
			start=$(sed -n 2p "$LOCK/pid" 2>/dev/null)
			where=$(sed -n 3p "$LOCK/pid" 2>/dev/null)
			since=$(sed -n 4p "$LOCK/pid" 2>/dev/null)
			if [ -z "$pid" ]; then
				# Файл уже унесён: посмотреть ещё раз.
				sleep 0.2
				continue
			fi
			if [ "$pid" = "$$" ] && [ "$start" = "$MY_START" ]; then
				# Замок подписан нами, а проверка в try_acquire не прошла: ждущий на миг забирал подпись, приняв
				# замок за мёртвый, и уже вернул её. Замок наш.
				LOCK_OWNED=1
				return 0
			fi
			if ! holder_alive "$pid" "$start"; then
				reap_lock pid "$pid" "$start"
				continue
			fi
			if [ "$NO_WAIT" -eq 1 ]; then
				echo "Прогон уже идёт: pid $pid, рабочая копия $where, с $since (замок $LOCK). С --no-wait раннер не ждёт." >&2
				exit 3
			fi
			if [ "$pid" != "$waited_for" ]; then
				echo "Жду прогон pid $pid: рабочая копия $where, идёт с $since (замок $LOCK)."
				waited_for="$pid"
			fi
			sleep 2
			continue
		fi
		if [ ! -d "$LOCK" ]; then
			unmarked_since=""
			continue
		fi
		reaper=$(ls "$LOCK" 2>/dev/null | sed -n 's/^reap\.\([0-9][0-9]*\)$/\1/p' | head -1)
		if [ -n "$reaper" ]; then
			unmarked_since=""
			# Другой ждущий снимает замок. Умер на середине — забрать его отметку и проверить, что в ней.
			kill -0 "$reaper" 2>/dev/null || reap_lock "reap.$reaper" "" ""
			sleep 0.2
			continue
		fi
		# Каталог без отметки (его оставил не этот раннер: создать такой правило 1 не даёт). Возраст считается
		# от того, когда этот ждущий впервые увидел каталог без отметки, а не по mtime: try_acquire на каждом
		# проходе кладёт свой каталог внутрь и тут же убирает, и mtime замка всё время свежий. Без отметки дольше
		# unmarked_limit — подписать каталог мёртвым номером 0 жёсткой ссылкой (ln не перезаписывает файл):
		# дальше он снимается как обычный мёртвый.
		if [ -z "$unmarked_since" ]; then
			unmarked_since=$(date +%s)
			echo "Жду: замок без отметки, сниму через $unmarked_limit с, если отметка не появится ($LOCK)."
		fi
		left=$(( unmarked_since + unmarked_limit - $(date +%s) ))
		if [ "$left" -lt 0 ]; then
			fake="$LOCK.dead.$$"
			printf '0\n-\n-\n-\n' > "$fake" && ln "$fake" "$LOCK/pid" 2>/dev/null
			rm -f "$fake"
			unmarked_since=""
		else
			sleep 1
		fi
	done
}

# Снимает только свой замок (правило 3). Ждущий мог на миг забрать подпись, приняв замок за мёртвый, — он вернёт
# её, поэтому при отметке reap.<N> раннер немного подождёт.
release_lock() {
	[ "$LOCK_OWNED" -eq 1 ] || return 0
	LOCK_OWNED=0
	local i
	for i in 1 2 3 4 5 6 7 8 9 10; do
		if [ "$(sed -n 1p "$LOCK/pid" 2>/dev/null)" = "$$" ]; then
			mv "$LOCK" "$LOCK.released.$$" 2>/dev/null && rm -rf "$LOCK.released.$$"
			return 0
		fi
		ls "$LOCK" 2>/dev/null | grep -q '^reap\.' || return 0
		sleep 0.2
	done
}

# Все потомки процесса $1 (xargs, задания, Godot), сверху вниз.
descendants() {
	local c
	for c in $(pgrep -P "$1" 2>/dev/null); do
		echo "$c"
		descendants "$c"
	done
}

# Ctrl+C или kill: остановить свои запуски Godot и выйти (замок снимет ловушка EXIT). Два прохода: пока шёл
# первый, xargs мог успеть запустить следующее задание.
on_signal() {
	trap - INT TERM
	local pass p
	# Пока задания останавливаются, stderr раннера закрыт: иначе bash напечатает «Terminated: 15» о каждом.
	exec 3>&2 2>/dev/null
	for pass in 1 2; do
		for p in $(descendants $$); do
			kill -TERM "$p" 2>/dev/null
		done
		sleep 1
	done
	wait
	exec 2>&3 3>&-
	echo "Прогон прерван, замок снят." >&2
	exit "$1"
}

trap release_lock EXIT
trap 'on_signal 130' INT
trap 'on_signal 143' TERM

# Долгая команда фоном с ожиданием: ловушку сигнала bash выполняет только после выхода команды переднего плана,
# а wait прерывается сигналом сразу. Так Ctrl+C и kill останавливают прогон без задержки.
# «<&0» явно: иначе bash без управления заданиями подставил бы фоновой команде пустой stdin (/dev/null),
# и xargs не получил бы список запусков.
interruptible() {
	"$@" <&0 &
	wait $! 2>/dev/null
}

take_lock

# ---------- Подготовка ----------

# Папка прогона чистится, только если её создал раннер (метка .checks_run) или она пуста. Пути, удаление
# которых задело бы чужое (корень диска, HOME, репозиторий или его родители), отвергаются.
if [ "$OUT_ACTION" = "clean" ]; then
	rm -rf "$OUT"
elif [ "$OUT_ACTION" = "empty" ]; then
	rmdir "$OUT"
fi
mkdir -p "$OUT/logs" "$OUT/results" "$OUT/tmp" "$OUT/home"
echo "Папка прогона checks/run.sh: чистится при следующем прогоне с тем же --out." > "$OUT/$MARK"
export OUT
SUMMARY="$OUT/summary.txt"
: > "$SUMMARY"
FAILED=0
RUN_START=$SECONDS

say() { echo "$*" | tee -a "$SUMMARY"; }
bad() { FAILED=1; say "ПРОВАЛ: $*"; }

# Настоящий каталог user:// этого проекта. Godot раннера его не видит (свой HOME), так что любое изменение
# здесь — либо утечка изоляции, либо параллельно запущенная игра. Папки других проектов не смотрим.
USERDATA_DIR=$(userdir_of_home "$HOME")
userdata_snapshot() { # save.json и settings.cfg: время изменения, размер, контрольная сумма
	local f
	for f in "$USERDATA_DIR"/save.json "$USERDATA_DIR"/settings.cfg; do
		[ -e "$f" ] || continue
		echo "$f $(stat -f '%m %z' "$f" 2>/dev/null || stat -c '%Y %s' "$f") $(md5 -q "$f" 2>/dev/null || md5sum "$f" | awk '{ print $1 }')"
	done
}
# Служебные папки Godot: журналы (godot.log ротируется при каждом запуске игры с настоящим HOME), кэши шейдеров
# и снимки ObjectDB. Новые файлы в них — след параллельного запуска, не данные игрока: замечаются, но не провал.
SERVICE_RE='^\./(logs|shader_cache|vulkan|objectdb_snapshots|mono|\.godot)/'
userdata_files() { # все файлы каталога user:// проекта
	[ -d "$USERDATA_DIR" ] && (cd "$USERDATA_DIR" && find . -type f | sort)
}
USERDATA_BEFORE=$(userdata_snapshot)
USERDATA_FILES_BEFORE=$(userdata_files)
GIT_BEFORE=$(git -C "$ROOT" status --porcelain)

say "Папка прогона: $OUT"
say "Сценариев: $(echo "$SCENARIOS" | wc -l | tr -d ' ')$([ "$QUICK" -eq 1 ] && echo ", --quick")$([ "$WINDOW" -eq 1 ] && echo ", --window")"

# Метки манифеста: long, window, env:ИМЯ=ЗНАЧЕНИЕ или «-». Опечатка в метке иначе молча выключила бы её.
bad_tag_lines=$(manifest_lines | while read -r name file secs tags rest; do
	b=$(bad_tags "${tags:--}")
	[ -z "$b" ] || echo "$name: $(echo $b)"
done)
[ -z "$bad_tag_lines" ] || bad "неизвестные метки в checks/scenarios.txt: $(echo $bad_tag_lines)"

# Каждый .gd в checks/ должен быть в манифесте, каждый файл манифеста — существовать.
for f in $(cd "$CHECKS" && find . -name '*.gd' -not -path './common/*' | sed 's|^\./||' | sort); do
	manifest_lines | awk -v f="$f" '$2 == f { found = 1 } END { exit !found }' || bad "сценарий $f не записан в checks/scenarios.txt"
done
for f in $(manifest_lines | awk '{ print $2 }' | sort -u); do
	[ -f "$CHECKS/$f" ] || bad "в checks/scenarios.txt есть $f, а файла нет"
done

cd "$ROOT" || exit 1

if [ "$FULL" -eq 1 ]; then
	interruptible dotnet build Game.csproj --no-incremental > "$OUT/logs/build.log" 2>&1
else
	interruptible dotnet build Game.csproj > "$OUT/logs/build.log" 2>&1
fi
code=$?
warnings=$(sed -n 's/^ *\([0-9]*\) Warning(s)/\1/p' "$OUT/logs/build.log" | tail -1)
errors=$(sed -n 's/^ *\([0-9]*\) Error(s)/\1/p' "$OUT/logs/build.log" | tail -1)
if [ "$code" -ne 0 ] || [ "${warnings:-x}" != "0" ] || [ "${errors:-x}" != "0" ]; then
	bad "dotnet build: код $code, предупреждений ${warnings:-?}, ошибок ${errors:-?} ($OUT/logs/build.log)"
	echo "Сборка не прошла, сценарии не запускаются." | tee -a "$SUMMARY"
	exit 1
fi
say "dotnet build: 0 предупреждений, 0 ошибок"

if [ "$FULL" -eq 1 ]; then
	interruptible dotnet test tests/Game.Core.Tests.csproj > "$OUT/logs/test.log" 2>&1
	code=$?
	line=$(grep -E 'Passed!|Failed!' "$OUT/logs/test.log" | tail -1 | sed 's/^ *//')
	if [ "$code" -ne 0 ]; then
		bad "dotnet test: код $code ($OUT/logs/test.log)"
	else
		say "dotnet test: $line"
	fi
fi

run_godot import "$SCENE_TIMEOUT" "$OUT/logs/import.log" "" --headless --path . --import
code=$GODOT_CODE
n=$(problems "$OUT/logs/import.log" | wc -l | tr -d ' ')
if [ "$code" -ne 0 ] || [ "$n" -ne 0 ] || [ -n "$GODOT_STOP" ]; then
	bad "импорт: код $code, лишних строк $n${GODOT_STOP:+, $GODOT_STOP} ($OUT/logs/import.log)"
else
	say "импорт: без ошибок"
fi

# ---------- Параллельные запуски ----------

JOBLIST="$OUT/jobs.txt"
: > "$JOBLIST"
for s in $SCENARIOS; do
	echo "scenario|$s" >> "$JOBLIST"
done
if [ "$FULL" -eq 1 ]; then
	if [ "$QUICK" -eq 0 ]; then
		for m in $MAIN_SCENES; do
			k=1
			while [ "$k" -le "$GC_RUNS" ]; do
				echo "gc|$m#$k" >> "$JOBLIST"
				k=$((k + 1))
			done
		done
	fi
	echo "scene|menu" >> "$JOBLIST"
	for m in $MAIN_SCENES; do
		echo "scene|$m" >> "$JOBLIST"
	done
	git ls-files '*.tscn' | grep -E '_(test|sandbox|check)\.tscn$' | sort | sed 's|^|scene\|res://|' >> "$JOBLIST"
fi
say "запусков Godot: $(wc -l < "$JOBLIST" | tr -d ' '), одновременно до $JOBS"
interruptible xargs -P "$JOBS" -I{} "$SELF" --job {} < "$JOBLIST"

# ---------- Итоги ----------

{
	echo
	# Заголовок готовой строкой: printf считает ширину в байтах, а кириллица — два байта на букву.
	echo "запуск                                            проверок  провалов    лишних    сек  итог"
	for r in "$OUT"/results/*.tsv; do
		IFS="$(printf '\t')" read -r kind name status total fails extra secs log note < "$r"
		mark=ok
		[ "$status" = "ok" ] || mark=ПРОВАЛ
		printf '%-48s %9s %9s %9s %6s  %s\n' "$name" "$total" "$fails" "$extra" "$secs" "$mark $note"
	done | sort
} | tee -a "$SUMMARY"

expected=$(wc -l < "$JOBLIST" | tr -d ' ')
got=$(find "$OUT/results" -name '*.tsv' | wc -l | tr -d ' ')
[ "$expected" -eq "$got" ] || bad "результатов $got из $expected: часть запусков не завершилась"
failed_jobs=$(cat "$OUT"/results/*.tsv 2>/dev/null | awk -F'\t' '$3 != "ok" { print $2 }')
if [ -n "$failed_jobs" ]; then
	bad "не прошли: $(echo $failed_jobs)"
	# Подробности по каждому проваленному запуску: строки FAIL и лишние строки журнала (до десяти).
	for r in "$OUT"/results/*.tsv; do
		IFS="$(printf '\t')" read -r kind name status total fails extra secs log note < "$r"
		[ "$status" = "ok" ] && continue
		allow=""
		if [ "$kind" = "scenario" ]; then
			allow="$CHECKS/$(manifest_get "$name" | awk '{ print $2 }')"
			allow="${allow%.gd}.allow"
		fi
		{
			echo "--- $name ($log)"
			grep '^FAIL ' "$log" | head -10
			if [ "$kind" = "gc" ]; then
				grep -iE 'leak|ERROR|libc\+\+' "$log" | head -10
			else
				problems "$log" "$allow" | head -10
			fi
		} | tee -a "$SUMMARY"
	done
fi
total_checks=$(cat "$OUT"/results/*.tsv 2>/dev/null | awk -F'\t' '$1 == "scenario" && $4 ~ /^[0-9]+$/ { s += $4 } END { print s + 0 }')

HINT="возможно, игра запущена параллельно: её user:// — тот же каталог"
USERDATA_AFTER=$(userdata_snapshot)
if [ "$USERDATA_BEFORE" != "$USERDATA_AFTER" ]; then
	bad "изменились save.json или settings.cfg в $USERDATA_DIR ($HINT):"
	diff <(echo "$USERDATA_BEFORE") <(echo "$USERDATA_AFTER") | tee -a "$SUMMARY"
fi
all_new=$(comm -13 <(echo "$USERDATA_FILES_BEFORE") <(userdata_files) | grep -v '^$')
new_files=$(echo "$all_new" | grep -vE "$SERVICE_RE" | grep -v '^$')
new_service=$(echo "$all_new" | grep -E "$SERVICE_RE")
if [ -n "$new_files" ]; then
	bad "в $USERDATA_DIR появились файлы ($HINT):"
	echo "$new_files" | head -10 | tee -a "$SUMMARY"
fi
if [ -n "$new_service" ]; then
	say "замечено, не провал: в служебных папках $USERDATA_DIR появились $(echo "$new_service" | tr '\n' ' ')($HINT)"
fi
# Что запуски оставили в своих подменённых user:// (ожидаются журналы и кэш шейдеров).
iso=$(for h in "$OUT"/home/*; do
	d=$(userdir_of_home "$h")
	[ -d "$d" ] && ls -A "$d"
done | sort -u | tr '\n' ' ')
say "в подменённых user:// появилось: ${iso:-ничего}"
GIT_AFTER=$(git -C "$ROOT" status --porcelain)
if [ "$GIT_BEFORE" != "$GIT_AFTER" ]; then
	bad "прогон изменил рабочую копию (git status):"
	diff <(echo "$GIT_BEFORE") <(echo "$GIT_AFTER") | tee -a "$SUMMARY"
fi

echo | tee -a "$SUMMARY"
if [ "$FAILED" -eq 0 ]; then
	say "ИТОГ: всё прошло. Проверок в сценариях: $total_checks. Время: $((SECONDS - RUN_START)) с. Журналы: $OUT/logs"
	exit 0
fi
say "ИТОГ: ЕСТЬ ПРОВАЛЫ. Проверок в сценариях: $total_checks. Время: $((SECONDS - RUN_START)) с. Журналы: $OUT/logs"
exit 1
