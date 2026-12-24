---
tags: [модель]
---

# EndlessRulesSpec

Числа бесконечного режима. Класс `Game.Core.Progression.EndlessRulesSpec`, файл `core/Progression/EndlessRulesSpec.cs`. В план шага 14 входит ресурс `EndlessRulesDef.ToSpec()` в слое Godot; пока этого ресурса нет. Класс, а не record: внутри списки, а record сравнивал бы их по ссылке.

```csharp
public sealed class EndlessRulesSpec
{
    public EndlessRulesSpec(IReadOnlyList<EndlessEnemySpec> enemies, int firstRoomBudget, int budgetPerRoom,
        int maxEnemiesPerRoom, int bossPeriod, int eliteFromDepth, int roomsPerTier,
        float healthGrowthPastLastTier, float damageGrowthPastLastTier, float groupDelay, float spawnInterval,
        IReadOnlyList<float> exitCountWeights);

    public IReadOnlyList<EndlessEnemySpec> Enemies { get; }
    public int FirstRoomBudget { get; }
    public int BudgetPerRoom { get; }
    public int MaxEnemiesPerRoom { get; }
    public int BossPeriod { get; }
    public int EliteFromDepth { get; }
    public int RoomsPerTier { get; }
    public float HealthGrowthPastLastTier { get; }
    public float DamageGrowthPastLastTier { get; }
    public float GroupDelay { get; }
    public float SpawnInterval { get; }
    public IReadOnlyList<float> ExitCountWeights { get; }
}
```

| Поле | Смысл |
|---|---|
| `Enemies` | враги режима: Id, цена, глубина появления, роль ([[EndlessEnemySpec]]) |
| `FirstRoomBudget` | бюджет цены врагов в первой комнате; не меньше цены самого дешёвого обычного врага глубины 1 |
| `BudgetPerRoom` | прирост бюджета за каждую следующую комнату; не меньше нуля |
| `MaxEnemiesPerRoom` | потолок числа врагов в комнате, босс входит в него; не меньше 1 |
| `BossPeriod` | каждая N-я комната с боссом; 0 — боссов нет. При `BossPeriod > 0` хотя бы один босс открыт к глубине `BossPeriod` |
| `EliteFromDepth` | с какой глубины может появиться элита (и не раньше её `MinDepth`); не меньше 1 |
| `RoomsPerTier` | сколько комнат на одну ступень сложности ([[TierSpec]] из [[DifficultyRules]]); не меньше 1 |
| `HealthGrowthPastLastTier`, `DamageGrowthPastLastTier` | множитель здоровья и урона врагов за каждую комнату, начиная с первой комнаты последней ступени (например 1.05); конечный, не меньше 1 |
| `GroupDelay` | задержка между стартами соседних групп, с ([[EncounterGroup]]`.StartDelay`); конечная, не меньше нуля |
| `SpawnInterval` | шаг появления врагов внутри группы, с ([[EncounterGroup]]`.SpawnInterval`); конечный, не меньше нуля |
| `ExitCountWeights` | веса 1, 2 и 3 выходов; передаются в [[RoomPlanner]] |

Чистые данные: конструктор только копирует списки в неизменяемые (`null` — `ArgumentNullException`) и больше ничего не проверяет. Проверка — [[EndlessRules]]`.Validate`, ограничения в таблице — её правила. Как числа складываются в комнату — [[Сложность по глубине]].

## Тесты

`tests/Progression/EndlessRulesTests.cs`: копия списков.
