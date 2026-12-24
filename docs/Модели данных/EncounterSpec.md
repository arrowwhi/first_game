---
tags: [модель]
---

# EncounterSpec

Состав одной комнаты бесконечного режима: волна, собранная «на лету». Запись `Game.Core.Progression.EncounterSpec`, файл `core/Progression/EncounterSpec.cs`. Строит [[EndlessRules]]`.EncounterAt`. По плану шага 14 её принимает `WaveSpawner.StartEncounter`; пока этого метода нет.

```csharp
public sealed record EncounterSpec(IReadOnlyList<EncounterGroup> Groups, float HealthMultiplier,
    float DamageMultiplier, bool IsBoss);
```

| Поле | Смысл |
|---|---|
| `Groups` | группы врагов по порядку появления, [[EncounterGroup]] |
| `HealthMultiplier`, `DamageMultiplier` | множители здоровья и урона врагов на этой глубине; по ступени ([[TierSpec]]), за последней ступенью — с ростом из [[EndlessRulesSpec]] (в 14.A2) |
| `IsBoss` | комната с боссом ([[EndlessRules]]`.IsBossRoom`) |

Сравнение по значению сравнивает список `Groups` по ссылке.
