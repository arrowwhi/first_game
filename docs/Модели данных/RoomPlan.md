---
tags: [модель]
---

# RoomPlan

Текущая комната захода. Запись `Game.Core.Rooms.RoomPlan`, файл `core/Rooms/RoomPlan.cs`. Строит [[RoomPlanner]] (`First`, `Next`).

```csharp
public sealed record RoomPlan(string RoomId, RoomKind Kind, DoorSide Entry, IReadOnlyList<RoomExit> Exits);
```

| Поле | Смысл |
|---|---|
| `RoomId` | Id комнаты ([[RoomSpec]]`.Id`) |
| `Kind` | вид комнаты, [[RoomKind]] |
| `Entry` | сторона входа, [[DoorSide]]; у первой комнаты — юг, дальше — напротив выхода прежней |
| `Exits` | выходы с комнатами за ними, [[RoomExit]]; от 1 до 3 и не больше свободных сторон, стороны не повторяются, не юг и не сторона входа. Порядок устойчивый: север, восток, запад |

> [!note] Сравнение
> Запись сравнивается по значению, но список `Exits` — по ссылке: две одинаковые по содержимому комнаты с разными списками не равны. Тесты сравнивают поля и элементы списка.
