---
tags: [модель, ресурс]
---

# RoomPoolDef

Набор комнат уровня (шаг 14): явный список [[RoomDef]], а не сканирование папки (`CLAUDE.md`, «Данные», правило 5). Класс ресурса `Game.Arenas.RoomPoolDef : Resource`, файл `features/arenas/RoomPoolDef.cs`, `[GlobalClass]`. Уровень ссылается на набор полем `LevelDef.Rooms` ([[LevelDef]]).

## Члены

| Член | Смысл |
|---|---|
| `Id` | имя файла без `.tres` |
| `Rooms` (`Array<RoomDef>`) | комнаты набора |
| `IReadOnlyList<RoomSpec> ToSpecs()` | записи для Core по порядку, пустые элементы пропускаются (только C#) |
| `RoomDef? FindRoom(string id)` | комната по Id |
| `Array<string> Validate(Array<float> exitCountWeights)` | ошибки текстом: пустые элементы, сцена не задана или её корень не [[Room]], правила [[RoomPlanner]]`.Validate` (Id, вид, вес, глубина, боевая комната с глубины 1) вместе с весами числа выходов. Пусто — набор верен |

Веса числа выходов лежат не в наборе, а в правилах бесконечного режима ([[EndlessRulesDef]]`.ExitCountWeights`), поэтому `Validate` получает их параметром. Набор проверяет [[RoomFlowController]] в `Setup`: ошибка — текст в журнал, комнат нет, заход не начнётся.

## Экземпляры

| Файл | Комнаты | Кто ссылается |
|---|---|---|
| `data/rooms/room_pool.tres` | `crypt_hall` ([[CryptHall]]) | `data/levels/endless/endless.tres` — набор игры; новая комната добавляется сюда строкой ([[Как добавить комнату]]). Комнаты вида «босс» нет: на глубине босса (каждая `BossPeriod` = 10-я) планировщик берёт боевую ([[Планировщик комнат]]) |
| `data/rooms/stub_pool.tres` | `room_stub` | `data/levels/endless/endless_stub.tres` — постоянный набор сценариев, от комнат игры не зависит |

## Связи

- Комнаты: [[RoomDef]], [[Room]]. Планировщик: [[Планировщик комнат]].
- Общий список моделей: [[Модели данных]].
