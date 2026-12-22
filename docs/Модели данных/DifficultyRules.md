---
tags: [модель]
---

# DifficultyRules

Список ступеней сложности. Класс `Game.Core.Progression.DifficultyRules`, файл `core/Progression/DifficultyRules.cs`.

```csharp
public sealed class DifficultyRules
{
    public DifficultyRules(IEnumerable<TierSpec> tiers);

    public int MaxTier { get; }
    public TierSpec Tier(int tier);
    public int ItemLevelForTier(int tier);
}
```

- Ступень 1 — первая запись списка. Список не пустой, без `null`, копируется.
- `MaxTier` — число записей.
- `Tier(t)` и `ItemLevelForTier(t)` вне `[1, MaxTier]` бросают `ArgumentOutOfRangeException`.
- `ItemLevelForTier(t) == t`: уровень предмета равен ступени (`DESIGN.md`, 6.3 и 9).

> [!warning] Черновик
> Ступеней ровно столько, сколько записей. Это и предел открытия (последнюю ступень пройти можно, следующая не откроется), и граница запроса: за пределами списка — исключение, без экстраполяции.

Откуда числа: [[DifficultyRulesDef]] (`data/difficulty/difficulty_rules.tres`).

Связанные: [[TierSpec]], [[DifficultyTiers]], [[Ступени сложности]].

## Тесты

`tests/Progression/DifficultyRulesTests.cs`.
