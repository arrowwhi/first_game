---
tags: [модель]
---

# EndlessRules

Правила бесконечного режима: какие враги в комнате на глубине N, какая там ступень сложности и уровень предметов, бюджет комнаты, где босс. Класс `Game.Core.Progression.EndlessRules`, файл `core/Progression/EndlessRules.cs`. Глубина — номер комнаты с 1. Замысел — `DESIGN.md` §3.1, порядок работ — PLAN.md, шаг 14.

```csharp
public sealed class EndlessRules
{
    public EndlessRules(EndlessRulesSpec spec, DifficultyRules difficulty);

    public IReadOnlyList<string> Validate();
    public EncounterSpec EncounterAt(int depth, Random random);
    public TierSpec TierAt(int depth);
    public int TierNumberAt(int depth);
    public int ItemLevelAt(int depth);
    public int BudgetAt(int depth);
    public bool IsBossRoom(int depth);
}
```

- **Конструктор** проверяет только `null`. Плохие данные не бросают: их перечисляет `Validate`. Ошибки считаются один раз, потому что [[EndlessRulesSpec]] и [[DifficultyRules]] неизменяемые.
- **`Validate()`** — ошибки текстом по-русски, пустой список значит, что данные верны:
  - пустой список врагов или пустой элемент;
  - `Cost ≤ 0`, `MinDepth < 1`;
  - нет обычного врага с `MinDepth == 1`;
  - `FirstRoomBudget` меньше цены самого дешёвого обычного врага глубины 1;
  - `BudgetPerRoom < 0`, `MaxEnemiesPerRoom < 1`, `RoomsPerTier < 1`, `BossPeriod < 0`;
  - враг-босс при `BossPeriod == 0`; `BossPeriod > 0`, а врага-босса нет;
  - веса числа выходов — тем же правилом, что у [[RoomPlanner]] (`RoomPlanner.ValidateExitCountWeights`).
- **Методы с глубиной**: при `depth < 1` бросают `ArgumentOutOfRangeException`, при непустом `Validate()` — `InvalidOperationException` с текстом ошибок.
- `EncounterAt(depth, random)` — состав комнаты, [[EncounterSpec]].
- `TierAt(depth)` и `TierNumberAt(depth)` — ступень ([[TierSpec]] из [[DifficultyRules]]) и её номер.
- `ItemLevelAt(depth)` — `DifficultyRules.ItemLevelForTier(TierNumberAt(depth))`.
- `BudgetAt(depth)` — `FirstRoomBudget + BudgetPerRoom × (depth − 1)`; на огромной глубине ограничен `int.MaxValue`.
- `IsBossRoom(depth)` — `BossPeriod > 0 && depth % BossPeriod == 0`.

> [!warning] Тела — заглушка до 14.A2
> Настоящие уже `BudgetAt` и `IsBossRoom`. `EncounterAt` даёт одну группу из одного самого дешёвого обычного врага, открытого на этой глубине (при равной цене — первый в списке); множители — из `TierAt`, `random` пока не читается. `TierAt` — всегда ступень 1, `TierNumberAt` — 1. В 14.A2 появятся состав по бюджету, элита и босс, ступень по `RoomsPerTier` с плавным ростом и рост за последней ступенью, остальные проверки данных.

Рекорд режима хранит [[HeroProfile]]`.EndlessBest`.

## Тесты

`tests/Progression/EndlessRulesTests.cs`:
- каждая ошибка `Validate`, в том числе босс без врага-босса и неверные веса выходов (текст совпадает с `RoomPlanner.ValidateExitCountWeights`);
- исключения методов при неверных данных и при глубине меньше 1;
- `EncounterAt` — самый дешёвый открытый обычный враг с множителями первой ступени;
- `BudgetAt`, `IsBossRoom` с периодом 0 и 10.
