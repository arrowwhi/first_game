---
tags: [модель]
---

# RoomExit

Выход из комнаты и заранее выбранная комната за ним. Запись `Game.Core.Rooms.RoomExit`, файл `core/Rooms/RoomExit.cs`. Лежит в списке `Exits` у [[RoomPlan]].

```csharp
public sealed record RoomExit(DoorSide Side, string RoomId, RoomKind Kind);
```

| Поле | Смысл |
|---|---|
| `Side` | сторона выхода, [[DoorSide]]: север, восток или запад |
| `RoomId` | Id комнаты за выходом ([[RoomSpec]]`.Id`), выбранной заранее, когда строилась текущая комната |
| `Kind` | вид комнаты за выходом, [[RoomKind]]. Нужен, чтобы позже показывать над дверью, какая комната за ней. Пока вид один, выбор двери меняет только сторону входа |

Через выход герой уходит в `RoomPlanner.Next(current, exit.Side, …)`. Если заранее выбранная комната там подходит, она и становится следующей ([[RoomPlanner]]).
