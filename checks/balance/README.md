# Замеры баланса (шаг 11)

Инструменты прохода по балансу. Как все сценарии `checks/`, запускаются через `-s` (Godot папку не сканирует,
`checks/.gdignore`). В раннер `checks/run.sh` (группа `balance`) входят короткие режимы: сверка снимка
(`export_balance_data.gd --check`), один заход бота (`combat_bot.gd --check`) и самопроверка сводки
(`summarize_combat.gd` без `--in`). Сетка замеров в раннер не входит: она идёт ~20 минут.

**Каждый запуск Godot — с подменённым `HOME`** (свой пустой каталог на процесс): тогда `user://` лежит внутри него,
и сохранение игрока `save.json` и `settings.cfg` в `~/Library/Application Support/Godot/app_userdata/First Game/`
не читаются и не пишутся. Без подмены автозагрузка `Session` при старте загрузит профиль игрока, а `GameSettings`
прочитает его настройки. `dotnet build` и `dotnet test` идут с настоящим `HOME`.

1. Снимок чисел из `.tres` (через `ToSpec()`, проба `features/dev_tools/probes/BalanceDataProbe.cs`):
   ```bash
   dotnet build Game.csproj
   HOME=/tmp/balance_home godot-mono --headless --path . -s res://checks/balance/export_balance_data.gd             # записать tests/Balance/balance_data.json
   HOME=/tmp/balance_home godot-mono --headless --path . -s res://checks/balance/export_balance_data.gd -- --check  # снимок совпадает с данными?
   ```
2. Экономика и наборы экипировки для бота (без движка, `tests/Balance/EconomyReport.cs`):
   ```bash
   BALANCE_REPORT=/tmp/economy.md BALANCE_KITS=$PWD/checks/balance/kits.json \
     dotnet test tests/Game.Core.Tests.csproj --filter "FullyQualifiedName~Balance"
   ```
3. Бой ботом: один заход — `combat_bot.gd` (правила бота в его шапке), сетка точек — `run_grid.sh`, сводка — `summarize_combat.gd`:
   ```bash
   sh checks/balance/run_grid.sh /tmp/balance_grid 6
   HOME=/tmp/balance_home godot-mono --headless --path . -s res://checks/balance/summarize_combat.gd -- --in=/tmp/balance_grid --out=/tmp/combat.md
   ```
   Набор и ступень ставит проба `app/probes/BalanceKitProbe.cs` (новый профиль в памяти `Session`, на диск не пишет).
