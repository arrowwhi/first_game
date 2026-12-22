#!/bin/sh
# Сетка замеров боя ботом (шаг 11): checks/balance/combat_bot.gd по всем точкам «набор × стиль × ступень × зерно».
# Каждый прогон — отдельный процесс Godot со своим HOME (user:// игрока не читается и не пишется), результат —
# строка JSON в <папка>/res/<точка>.jsonl. Сводка: checks/balance/summarize_combat.gd.
#
# Запуск из корня репозитория после dotnet build Game.csproj:
#   sh checks/balance/run_grid.sh /путь/к/папке [параллельно=4]
# Набор точек — функция points ниже: ступень 1 (старт, после 3/5/8) и 2 (старт, после 3/8) по 5 зёрен,
# ступень 3 по 3, ступени 4–5 (старт и «после 8») по 2. Пример круга: COMBOS="sword:stand bow:kite staff:kite" sh …
set -eu
OUT="$1"
JOBS="${2:-4}"
mkdir -p "$OUT/res" "$OUT/logs" "$OUT/home" "$OUT/tmp"

# Основные стили: мечник — stand, лук и посох — kite; ranged-stand — вторичная строка. COMBOS и TIERS задаются
# окружением, чтобы гонять круг правок только по основным стилям или части ступеней.
combos="${COMBOS:-sword:stand bow:kite staff:kite bow:stand staff:stand}"
tiers="${TIERS:-1 2 3 4 5}"

points() {
  for tier in $tiers; do
    case $tier in
      1) kits="start n3 n5 n8"; seeds="1 2 3 4 5" ;;
      2) kits="start n3 n8"; seeds="1 2 3 4 5" ;;
      3) kits="start n3 n8"; seeds="1 2 3" ;;
      *) kits="start n8"; seeds="1 2" ;;
    esac
    for c in $combos; do
      for k in $kits; do
        for s in $seeds; do
          echo "${c%%:*}_$k ${c##*:} $tier $s"
        done
      done
    done
  done
}

points | xargs -P "$JOBS" -L 1 sh -c 'OUT="$0"; kit=$1; style=$2; tier=$3; seed=$4; name="${kit}_${style}_t${tier}_s${seed}"; mkdir -p "$OUT/home/$name"; HOME="$OUT/home/$name" godot-mono --headless --path . --fixed-fps 60 -s res://checks/balance/combat_bot.gd -- --kit="$kit" --style="$style" --tier="$tier" --seed="$seed" --out="$OUT/res/$name.jsonl" --save="$OUT/tmp/$name.json" > "$OUT/logs/$name.log" 2>&1 || echo "сбой: $name"; rm -rf "$OUT/home/$name"' "$OUT"
echo "готово: $(ls "$OUT/res" | wc -l) прогонов в $OUT/res"
