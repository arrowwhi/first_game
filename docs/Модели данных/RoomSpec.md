---
tags: [модель]
---

# RoomSpec

Запись одной комнаты набора. Запись `Game.Core.Rooms.RoomSpec`, файл `core/Rooms/RoomSpec.cs`. В план шага 14 входит `RoomDef.ToSpec()` в слое Godot; пока этого ресурса нет.

```csharp
public sealed record RoomSpec(string Id, RoomKind Kind, float Weight, int MinDepth);
```

| Поле | Смысл |
|---|---|
| `Id` | Id комнаты, равный имени файла `.tres`; по нему слой Godot находит сцену, Core сцен не знает |
| `Kind` | вид, [[RoomKind]] |
| `Weight` | вес при случайном выборе; конечный, больше нуля |
| `MinDepth` | глубина (номер комнаты с 1), с которой комната может появиться; не меньше 1 |

Конструктор ничего не проверяет: весь набор проверяет [[RoomPlanner]]`.Validate`.

Связанные: [[RoomPlan]], [[RoomExit]].
