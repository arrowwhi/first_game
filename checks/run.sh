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

SCENARIO_TIMEOUT="${CHECKS_SCENARIO_TIMEOUT:-900}"
SCENE_TIMEOUT="${CHECKS_SCENE_TIMEOUT:-180}"

# Строки журнала Godot, которые считаются сбоем, если допуск сценария их не разрешает.
PROBLEM_RE='^(ERROR|WARNING|SCRIPT ERROR|SCRIPT WARNING|USER ERROR|USER WARNING)|leaked at exit|Leaked unsafe|ObjectDB instances|Handle is not initialized|recursive_mutex|libc\+\+'

usage() {
	cat <<'EOF'
Использование: checks/run.sh [ключи] [имя ...]

Без имён и групп — полный прогон:
  1. dotnet build Game.csproj --no-incremental (0 ошибок и 0 предупреждений обязательно);
  2. dotnet test tests/Game.Core.Tests.csproj;
  3. godot-mono --headless --path . --import;
  4. параллельно: стартовая сцена проекта (меню), res://app/main.tscn и все *_test.tscn, *_sandbox.tscn,
     *_check.tscn с --quit-after 300; res://app/main.tscn N раз с DOTNET_GCgen0size=0x4000 (нет «leak»,
     «ERROR», «libc++»); все сценарии из checks/scenarios.txt через -s с --fixed-fps 60.
До и после прогона сравниваются save.json и settings.cfg в app_userdata этого проекта и вывод git status:
любое изменение — провал. Код выхода 1 при любом провале.

С именами или --group — сборка, импорт и только выбранные сценарии (без тестов, сцен и прогонов GC).
Имя — как в --list (camp/camp_cycle, items/named_items:one), без папки (named_items:one), без режима
(items/named_items, named_items — все режимы).

Ключи:
  --group <имя>   сценарии одной папки checks/<имя>/ (можно повторять)
  --quick         без долгих заходов (метка long в scenarios.txt) и без прогонов GC
  --list          показать сценарии: имя, примерное время, метки, аргументы
  --jobs <N>      сколько Godot запускать одновременно (по умолчанию 7)
  --gc <N>        сколько раз гонять main.tscn с DOTNET_GCgen0size=0x4000 (по умолчанию 5)
  --out <папка>   папка прогона: логи, итоги и временные файлы сценариев. По умолчанию
                  $CHECKS_OUT или ${TMPDIR:-/tmp}/game_checks/<имя папки репозитория>; чистится перед прогоном
  -h, --help      эта справка

Переменные окружения: GODOT (команда Godot, по умолчанию godot-mono), CHECKS_SCENARIO_TIMEOUT и
CHECKS_SCENE_TIMEOUT (секунды на сценарий и на сцену, по умолчанию 900 и 180).

Сценарий получает CHECKS_TMP — свою временную папку внутри папки прогона. Ожидаемые строки ERROR/WARNING
сценария разрешаются файлом <сценарий>.allow рядом с .gd: по шаблону grep -E на строку, «#» — комментарий.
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

safe_name() { # имя сценария → имя файла журнала
	echo "$1" | tr '/:' '__'
}

# ---------- Один запуск (вызывается из xargs как run.sh --job ...) ----------

# Проблемные строки журнала минус допуски из файла $2 (если есть).
problems() {
	local log="$1" allow="${2:-}"
	if [ -n "$allow" ] && [ -f "$allow" ] && grep -qvE '^[[:space:]]*(#|$)' "$allow"; then
		grep -E "$PROBLEM_RE" "$log" | grep -vE -f <(grep -vE '^[[:space:]]*(#|$)' "$allow")
	else
		grep -E "$PROBLEM_RE" "$log"
	fi
}

# Запуск с ограничением по времени: в macOS нет timeout, сигнал будильника переживает exec.
with_timeout() {
	local t="$1"
	shift
	perl -e 'alarm shift @ARGV; exec @ARGV or die "exec: $!"' "$t" "$@"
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
		(cd "$ROOT" && with_timeout "$SCENE_TIMEOUT" "$GODOT" --headless --path . --quit-after 300) > "$log" 2>&1
	else
		(cd "$ROOT" && with_timeout "$SCENE_TIMEOUT" "$GODOT" --headless --path . "$1" --quit-after 300) > "$log" 2>&1
	fi
	code=$?
	n=$(problems "$log" | wc -l | tr -d ' ')
	status=ok
	note="код $code"
	[ "$code" -eq 0 ] || status=fail
	[ "$n" -eq 0 ] || status=fail
	if grep -q 'ItemDataCheck:' "$log" && ! grep -q 'ItemDataCheck: OK' "$log"; then
		status=fail
		note="$note, $(grep -o 'ItemDataCheck:.*' "$log" | head -1)"
	fi
	result scene "$name" "$status" - - "$n" $((SECONDS - start)) "$log" "$note"
}

job_gc() { # $1 — номер прогона
	local name="gc:main#$1" log start code n status
	log="$OUT/logs/$(safe_name "$name").log"
	start=$SECONDS
	(cd "$ROOT" && DOTNET_GCgen0size=0x4000 with_timeout "$SCENE_TIMEOUT" "$GODOT" --headless --path . res://app/main.tscn --quit-after 300) > "$log" 2>&1
	code=$?
	n=$(grep -ciE 'leak|ERROR|libc\+\+' "$log")
	status=ok
	[ "$code" -eq 0 ] && [ "$n" -eq 0 ] || status=fail
	result gc "$name" "$status" - - "$n" $((SECONDS - start)) "$log" "код $code"
}

job_scenario() { # $1 — имя из манифеста
	local line file args log tmp allow start code total fails failed_lines n status note
	line=$(manifest_get "$1")
	file=$(echo "$line" | awk '{ print $2 }')
	args=$(echo "$line" | awk '{ for (i = 5; i <= NF; i++) printf "%s%s", $i, (i < NF ? " " : "") }')
	log="$OUT/logs/$(safe_name "$1").log"
	tmp="$OUT/tmp/$(safe_name "$1")"
	allow="$CHECKS/${file%.gd}.allow"
	mkdir -p "$tmp"
	start=$SECONDS
	if [ -n "$args" ]; then
		# Аргументы манифеста не содержат пробелов внутри, поэтому разбиение по словам здесь намеренное.
		# shellcheck disable=SC2086
		(cd "$ROOT" && CHECKS_TMP="$tmp" with_timeout "$SCENARIO_TIMEOUT" "$GODOT" --headless --path . --fixed-fps 60 -s "$CHECKS/$file" -- $args) > "$log" 2>&1
	else
		(cd "$ROOT" && CHECKS_TMP="$tmp" with_timeout "$SCENARIO_TIMEOUT" "$GODOT" --headless --path . --fixed-fps 60 -s "$CHECKS/$file") > "$log" 2>&1
	fi
	code=$?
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
SEL_GROUPS=""
SEL_NAMES=""
TMP_ROOT="${TMPDIR:-/tmp}"
OUT="${CHECKS_OUT:-${TMP_ROOT%/}/game_checks/$(basename "$ROOT")}"
while [ $# -gt 0 ]; do
	case "$1" in
		-h|--help) usage; exit 0 ;;
		--group) SEL_GROUPS="$SEL_GROUPS $2"; shift ;;
		--quick) QUICK=1 ;;
		--list) LIST=1 ;;
		--jobs) JOBS="$2"; shift ;;
		--gc) GC_RUNS="$2"; shift ;;
		--out) OUT="$2"; shift ;;
		-*) echo "Неизвестный ключ: $1" >&2; usage >&2; exit 2 ;;
		*) SEL_NAMES="$SEL_NAMES $1" ;;
	esac
	shift
done
OUT="${OUT%/}"

if [ "$LIST" -eq 1 ]; then
	printf '%-40s %6s  %-5s %s\n' "name" "sec" "tags" "args"
	manifest_lines | awk '{ a = ""; for (i = 5; i <= NF; i++) a = a $i " "; printf "%-40s %6s  %-5s %s\n", $1, $3, $4, a }'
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
		if [ "$QUICK" -eq 1 ] && [ "$tags" = "long" ]; then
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

# ---------- Подготовка ----------

rm -rf "$OUT"
mkdir -p "$OUT/logs" "$OUT/results" "$OUT/tmp"
export OUT
SUMMARY="$OUT/summary.txt"
: > "$SUMMARY"
FAILED=0
RUN_START=$SECONDS

say() { echo "$*" | tee -a "$SUMMARY"; }
bad() { FAILED=1; say "ПРОВАЛ: $*"; }

# Снимок настоящих файлов пользователя: сохранение и настройки этого проекта (user:// = app_userdata/<config/name>).
# Папки других проектов не смотрим: параллельно могут работать копии игры под другим именем.
USERDATA_ROOT="$HOME/Library/Application Support/Godot/app_userdata"
[ -d "$USERDATA_ROOT" ] || USERDATA_ROOT="${XDG_DATA_HOME:-$HOME/.local/share}/godot/app_userdata"
PROJECT_NAME=$(sed -n 's/^config\/name="\(.*\)"$/\1/p' "$ROOT/project.godot" | head -1)
USERDATA_DIR="$USERDATA_ROOT/${PROJECT_NAME:-[unnamed project]}"
userdata_snapshot() {
	local f
	for f in "$USERDATA_DIR"/save.json "$USERDATA_DIR"/settings.cfg; do
		[ -e "$f" ] || continue
		echo "$f $(stat -f '%m %z' "$f" 2>/dev/null || stat -c '%Y %s' "$f") $(md5 -q "$f" 2>/dev/null || md5sum "$f" | awk '{ print $1 }')"
	done
}
USERDATA_BEFORE=$(userdata_snapshot)
GIT_BEFORE=$(git -C "$ROOT" status --porcelain)

say "Папка прогона: $OUT"
say "Сценариев: $(echo "$SCENARIOS" | wc -l | tr -d ' ')$([ "$QUICK" -eq 1 ] && echo ", --quick")"

# Каждый .gd в checks/ должен быть в манифесте, каждый файл манифеста — существовать.
for f in $(cd "$CHECKS" && find . -name '*.gd' | sed 's|^\./||' | sort); do
	manifest_lines | awk -v f="$f" '$2 == f { found = 1 } END { exit !found }' || bad "сценарий $f не записан в checks/scenarios.txt"
done
for f in $(manifest_lines | awk '{ print $2 }' | sort -u); do
	[ -f "$CHECKS/$f" ] || bad "в checks/scenarios.txt есть $f, а файла нет"
done

cd "$ROOT" || exit 1

if [ "$FULL" -eq 1 ]; then
	dotnet build Game.csproj --no-incremental > "$OUT/logs/build.log" 2>&1
else
	dotnet build Game.csproj > "$OUT/logs/build.log" 2>&1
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
	dotnet test tests/Game.Core.Tests.csproj > "$OUT/logs/test.log" 2>&1
	code=$?
	line=$(grep -E 'Passed!|Failed!' "$OUT/logs/test.log" | tail -1 | sed 's/^ *//')
	if [ "$code" -ne 0 ]; then
		bad "dotnet test: код $code ($OUT/logs/test.log)"
	else
		say "dotnet test: $line"
	fi
fi

"$GODOT" --headless --path . --import > "$OUT/logs/import.log" 2>&1
code=$?
n=$(problems "$OUT/logs/import.log" | wc -l | tr -d ' ')
if [ "$code" -ne 0 ] || [ "$n" -ne 0 ]; then
	bad "импорт: код $code, лишних строк $n ($OUT/logs/import.log)"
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
		k=1
		while [ "$k" -le "$GC_RUNS" ]; do
			echo "gc|$k" >> "$JOBLIST"
			k=$((k + 1))
		done
	fi
	echo "scene|menu" >> "$JOBLIST"
	echo "scene|res://app/main.tscn" >> "$JOBLIST"
	git ls-files '*.tscn' | grep -E '_(test|sandbox|check)\.tscn$' | sort | sed 's|^|scene\|res://|' >> "$JOBLIST"
fi
say "запусков Godot: $(wc -l < "$JOBLIST" | tr -d ' '), одновременно до $JOBS"
xargs -P "$JOBS" -I{} "$SELF" --job {} < "$JOBLIST"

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

USERDATA_AFTER=$(userdata_snapshot)
if [ "$USERDATA_BEFORE" != "$USERDATA_AFTER" ]; then
	bad "изменились файлы пользователя в $USERDATA_DIR:"
	diff <(echo "$USERDATA_BEFORE") <(echo "$USERDATA_AFTER") | tee -a "$SUMMARY"
fi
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
