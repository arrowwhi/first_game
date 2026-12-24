---
tags: [модель]
---

# DoorSide

Сторона комнаты, на которой стоит дверь. Перечисление `Game.Core.Rooms.DoorSide`, файл `core/Rooms/DoorSide.cs`; там же по смыслу статический класс `DoorSides` (`core/Rooms/DoorSides.cs`) с вопросами к нему. Числа явные, не переставляются: они хранятся в данных и передаются сценариям.

| Имя | Число | Где |
|---|---|---|
| `North` | 1 | «вверх» по экрану, −Z в Godot |
| `East` | 2 | справа |
| `South` | 3 | к камере; всегда вход |
| `West` | 4 | слева |

```csharp
public static class DoorSides
{
    public static IReadOnlyList<DoorSide> ExitSides { get; }   // North, East, West
    public static DoorSide Opposite(this DoorSide side);
}
```

- `ExitSides` — стороны, на которых бывают выходы. Юга среди них нет: назад герой не возвращается (PLAN.md, шаг 14, «Правила комнат»). [[RoomPlanner]] выбирает выходы среди них без стороны входа: при входе с юга свободны три стороны, при входе сбоку — две. Их порядок — порядок выходов в [[RoomPlan]]`.Exits`.
- `side.Opposite()` (метод-расширение) — противоположная сторона: север ↔ юг, восток ↔ запад. Вход следующей комнаты — напротив выхода, через который герой ушёл ([[RoomPlanner]]). Число вне перечисления — `ArgumentOutOfRangeException`.

Связанные: [[RoomExit]], [[RoomPlan]], [[RoomKind]].

## Тесты

`tests/Rooms/DoorSideTests.cs`: числа, `Opposite` для всех сторон и вне перечисления, `ExitSides` без юга.
