---
tags: [модель]
---

# EncounterGroup

Группа одинаковых врагов одной комнаты бесконечного режима. Запись `Game.Core.Progression.EncounterGroup`, файл `core/Progression/EncounterGroup.cs`. Лежит в [[EncounterSpec]]`.Groups`; это аналог [[WaveGroupDef]] для волны, собранной «на лету».

```csharp
public sealed record EncounterGroup(string EnemyId, int Count, float StartDelay, float SpawnInterval);
```

| Поле | Смысл |
|---|---|
| `EnemyId` | Id врага ([[EndlessEnemySpec]]`.EnemyId`) |
| `Count` | сколько врагов в группе |
| `StartDelay` | через сколько секунд от начала волны появляется первый враг группы; соседние группы разнесены на [[EndlessRulesSpec]]`.GroupDelay` |
| `SpawnInterval` | шаг появления следующих врагов группы, с; из `EndlessRulesSpec.SpawnInterval` |
