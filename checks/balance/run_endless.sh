#!/bin/sh
# Пачка заходов бесконечного режима ботом (шаг 14): checks/balance/combat_bot.gd --mode=endless по всем точкам
# «набор × зерно». Каждый прогон — отдельный процесс Godot со своим HOME (user:// игрока не читается и не пишется),
# результат — строка JSON в <папка>/res/<точка>.jsonl. Сводка: checks/balance/summarize_endless.gd.
#
# Запуск из корня репозитория после dotnet build Game.csproj:
#   sh checks/balance/run_endless.sh /путь/к/папке [параллельно=6]
# Наборы по умолчанию — новый герой и одетый под ступени 3 и 5 (kits.json: *_start, *_t3, *_t5) каждого оружия,
# мечник стилем stand, лук и посох — kite; зёрна 1 2 3; предел глубины 50 комнат. Окружение меняет их:
#   KITS="bow_start:kite sword_n8:stand" SEEDS="1 2 3 4 5" MAX_DEPTH=40 sh checks/balance/run_endless.sh …
set -eu
OUT="$1"
JOBS="${2:-6}"
# Строки дописываются в <папка>/res/*.jsonl, поэтому старые результаты смешались бы с новыми: папка res
# перед пачкой очищается (логи и временные файлы прошлой пачки — тоже).
if [ -d "$OUT/res" ] && [ -n "$(ls -A "$OUT/res")" ]; then
  echo "в $OUT/res уже есть результаты: очищаю"
  rm -rf "$OUT/res" "$OUT/logs" "$OUT/tmp"
fi
mkdir -p "$OUT/res" "$OUT/logs" "$OUT/home" "$OUT/tmp"

kits="${KITS:-sword_start:stand sword_t3:stand sword_t5:stand bow_start:kite bow_t3:kite bow_t5:kite staff_start:kite staff_t3:kite staff_t5:kite}"
seeds="${SEEDS:-1 2 3}"
max_depth="${MAX_DEPTH:-50}"

points() {
  for k in $kits; do
    for s in $seeds; do
      echo "${k%%:*} ${k##*:} $s $max_depth"
    done
  done
}

points | xargs -P "$JOBS" -L 1 sh -c 'OUT="$0"; kit=$1; style=$2; seed=$3; depth=$4; name="${kit}_${style}_s${seed}"; mkdir -p "$OUT/home/$name"; HOME="$OUT/home/$name" godot-mono --headless --path . --fixed-fps 60 -s res://checks/balance/combat_bot.gd -- --mode=endless --kit="$kit" --style="$style" --seed="$seed" --max-depth="$depth" --out="$OUT/res/$name.jsonl" --save="$OUT/tmp/$name.json" > "$OUT/logs/$name.log" 2>&1 || echo "сбой: $name"; rm -rf "$OUT/home/$name"' "$OUT"
echo "готово: $(cat "$OUT"/res/*.jsonl 2>/dev/null | wc -l | tr -d ' ') заходов в $OUT/res"
