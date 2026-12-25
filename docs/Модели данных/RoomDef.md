---
tags: [модель, ресурс]
---

# RoomDef

Комната набора (шаг 14). Класс ресурса `Game.Arenas.RoomDef : Resource`, файл `features/arenas/RoomDef.cs`, `[GlobalClass]`. Экземпляры — `data/rooms/`. В Core уходит через `ToSpec()` как [[RoomSpec]]. Во время игры только читается.

## Поля

| Поле | Тип | По умолчанию | Смысл |
|---|---|---|---|
| `Id` | строка | `""` | имя файла без `.tres`; так комнату называет планировщик Core |
| `Scene` | `PackedScene` | нет | сцена комнаты, корень — [[Room]] (проверяет [[RoomPoolDef]]`.Validate`) |
| `Kind` | [[RoomKind]] | `Combat` | вид комнаты; в `.tres` — число (1 — боевая, 2 — босса) |
| `Weight` | float | 1 | вес при случайном выборе, больше нуля |
| `MinDepth` | int | 1 | глубина, с которой комната может появиться, не меньше 1 |

Def ссылается на сцену, сцена своего def не знает: обратная ссылка дала бы цикл ресурсов «сцена → def → сцена» (как у врагов и волн).

## Экземпляры

| Файл | `Id` | Сцена | Вид | Вес | Глубина |
|---|---|---|---|---|---|
| `data/rooms/room_stub.tres` | `room_stub` | `features/arenas/room_stub.tscn` (заглушка, [[Room]]) | 1 | 1 | 1 |
| `data/rooms/crypt_hall.tres` | `crypt_hall` | `features/arenas/crypt_hall.tscn` («Зал склепа», [[CryptHall]]) | 1 | 1 | 1 |

## Связи

- Набор: [[RoomPoolDef]]. Запись Core: [[RoomSpec]]. Выбор: [[Планировщик комнат]].
- Общий список моделей: [[Модели данных]].
