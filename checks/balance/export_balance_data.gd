extends SceneTree

# Снимок чисел баланса для расчёта экономики (шаг 11). Пишет tests/Balance/balance_data.json из настоящих .tres
# через ToSpec() (features/dev_tools/BalanceDataExport.cs) или, с ключом --check, сравнивает снимок с данными.
# Код выхода: 0 — записан или совпадает, 1 — расходится или данные не собрались.
#
# Запуск из корня репозитория (после dotnet build Game.csproj). HOME подменён на пустой каталог, чтобы user:// игрока
# (сохранение, settings.cfg) не читался и не писался: при старте автозагрузка Session грузит сохранение.
#   HOME=/tmp/balance_home godot-mono --headless --path . -s res://checks/balance/export_balance_data.gd             # записать
#   HOME=/tmp/balance_home godot-mono --headless --path . -s res://checks/balance/export_balance_data.gd -- --check  # сравнить
# Затем расчёт: dotnet test tests/Game.Core.Tests.csproj --filter Balance (см. tests/Balance/EconomyReport.cs).

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var check := OS.get_cmdline_user_args().has("--check")
	var exporter = load("res://features/dev_tools/BalanceDataExport.cs").new()
	var code: int = exporter.Run(check)
	exporter = null
	quit(code)
