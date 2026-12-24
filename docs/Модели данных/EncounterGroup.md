---
tags: [модель]
---

# EncounterGroup

Группа одинаковых врагов одной комнаты бесконечного режима. Запись `Game.Core.Progression.EncounterGroup`, файл `core/Progression/EncounterGroup.cs`. Лежит в [[EncounterSpec]]`.Groups`; это аналог [[WaveGroupDef]] для волны, собранной «на лету». На каждый Id врага одна группа, группы идут в порядке первого появления врага в наборе ([[Сложность по глубине]]).

```csharp
public sealed record EncounterGroup(string EnemyId, int Count, float StartDelay, float SpawnInterval);
```

| Поле | Смысл |
|---|---|
| `EnemyId` | Id врага ([[EndlessEnemySpec]]`.EnemyId`) |
| `Count` | сколько врагов с этим Id взято в комнату, не меньше 1 |
| `StartDelay` | через сколько секунд от начала волны появляется первый враг группы: номер группы × [[EndlessRulesSpec]]`.GroupDelay`, у первой 0 |
| `SpawnInterval` | шаг появления следующих врагов группы, с; из `EndlessRulesSpec.SpawnInterval` |
