---
tags: [модель]
---

# RoomKind

Вид комнаты. Перечисление `Game.Core.Rooms.RoomKind`, файл `core/Rooms/RoomKind.cs`. Числа явные: в `.tres` хранится число, значения не переставляются и не переиспользуются.

| Имя | Число | Смысл |
|---|---|---|
| `Combat` | 1 | обычная комната с боем |
| `Boss` | 2 | комната босса; заложена заранее |

Пока комнаты босса в наборе нет, [[RoomPlanner]] вместо неё берёт `Combat`, а босс приходит в обычную комнату ([[EndlessRules]]`.IsBossRoom`).

Связанные: [[RoomSpec]], [[RoomExit]], [[RoomPlan]], [[DoorSide]].

## Тесты

`tests/Rooms/RoomKindTests.cs`: числа.
