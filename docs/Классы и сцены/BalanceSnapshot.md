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
| `SnapshotPath`, `ItemDatabasePath`, `LootMapPath`, `LevelPath`, `ProfileRulesPath`, `EndlessLevelPath` | пути |
| `FormatVersion` | версия формата снимка; 4 — с разделом `endless` |

Раздел `endless` (шаг 14, версия 4) — правила бесконечного режима из уровня `data/levels/endless/endless.tres`: путь уровня, Id уровня и правил, восстановление между комнатами, враги (Id из сцен, цена, глубина, роль) и все числа [[EndlessRulesSpec]]. Неверные правила (`EndlessRulesDef.FindErrors`) — исключение, снимок не пишется. Путь уровня записан в самом разделе, а не в списке `sources`: так прежние поля снимка не изменились. Враги правил отдельно не пишутся: все они уже стоят в волнах арены и есть в разделе `enemies`. Как раздел используется — [[Баланс бесконечного режима]].

Проба `BalanceDataProbe` (`features/dev_tools/probes/`) теперь только запускает `BuildJson()` и сравнивает или пишет файл: `checks/balance/export_balance_data.gd`.

Связи: [[Админка данных]], [[Баланс]], [[Проверочные сценарии]].
