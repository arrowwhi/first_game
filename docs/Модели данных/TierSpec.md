---
tags: [модель]
---

# TierSpec

Параметры одной ступени сложности. Класс `Game.Core.Progression.TierSpec`, файл `core/Progression/TierSpec.cs`.

```csharp
public sealed class TierSpec
{
    public TierSpec(float enemyHealthMultiplier, float enemyDamageMultiplier,
        IReadOnlyDictionary<Rarity, float> lootRarityWeights);

    public float EnemyHealthMultiplier { get; }
    public float EnemyDamageMultiplier { get; }
    public IReadOnlyDictionary<Rarity, float> LootRarityWeights { get; }
}
```

- Множители здоровья и урона монстров — конечные, больше нуля.
- **Качество добычи** — веса редкостей для `ItemGenerator.RollRarity` ([[ItemGenerator]]); проверяются при создании так же, как в [[ShopRules]].
- Уровень выпадающих предметов сюда не входит: он равен номеру ступени (`DifficultyRules.ItemLevelForTier`).

> [!warning] Черновик
> Качество добычи задано весами редкостей, а не отдельным множителем: так ступень прямо подставляется в генератор. Числа в `difficulty_rules.tres` черновые.

Откуда числа: подресурс [[TierDef]] в [[DifficultyRulesDef]]. Пока никто в игре эти множители не читает: враги и выпадение добычи переведутся на них на шаге 11 (план).

Связанные: [[DifficultyRules]], [[Ступени сложности]].

## Тесты

`tests/Progression/TierSpecTests.cs`.
