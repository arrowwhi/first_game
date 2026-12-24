---
tags: [класс, отладка, баланс]
---

# BalanceSnapshot

Снимок чисел баланса `tests/Balance/balance_data.json` — общий код пробы `BalanceDataProbe` и админки данных. Класс `Game.DevTools.BalanceSnapshot`, файл `features/dev_tools/admin/BalanceSnapshot.cs`. Что в снимке и зачем — [[Баланс]].

| Член | Смысл |
|---|---|
| `BalanceSnapshot(load)` | откуда брать ресурсы: по умолчанию `GD.Load` (кеш игры), админка передаёт свежую копию графа с диска ([[AdminGraph]]) |
| `BuildJson()` | JSON снимка через `ToSpec()` ресурсов |
| `Write()` | записать файл; `null` — записан, иначе текст ошибки |
| `WaveEnemies(level)` | враги волн уровня с их сценами (и враг призыва босса) |
| `RewriteCommand` | команда перезаписи снимка из корня репозитория (для сообщения админки) |
| `SnapshotPath`, `ItemDatabasePath`, `LootMapPath`, `LevelPath`, `ProfileRulesPath` | пути |

Проба `BalanceDataProbe` (`features/dev_tools/probes/`) теперь только запускает `BuildJson()` и сравнивает или пишет файл: `checks/balance/export_balance_data.gd`.

Связи: [[Админка данных]], [[Баланс]], [[Проверочные сценарии]].
