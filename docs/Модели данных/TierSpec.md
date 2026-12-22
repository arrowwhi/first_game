---
tags: [модель]
---

# TierSpec

Параметры одной ступени сложности. Класс `Game.Core.Progression.TierSpec`, файл `core/Progression/TierSpec.cs`.

```csharp
public sealed class TierSpec
{
    public TierSpec(float enemyHealthMultiplier, float enemyDamageMultiplier,
        IReadOnlyDictionary<Rarity, float> lootRarityWeights, float experienceMultiplier = 1f);
    public TierSpec(float enemyHealthMultiplier, float enemyDamageMultiplier,
        IReadOnlyDictionary<Rarity, float> lootRarityWeights, float experienceMultiplier, float goldMultiplier);

    public float EnemyHealthMultiplier { get; }
    public float EnemyDamageMultiplier { get; }
    public float ExperienceMultiplier { get; }
    public float GoldMultiplier { get; }
    public IReadOnlyDictionary<Rarity, float> LootRarityWeights { get; }

    public int ScaleExperience(int experience);
    public int ScaleGold(int gold);
}
```

- Множители здоровья и урона монстров — конечные, больше нуля. В заходе их получает каждый враг ([[Ступени в заходе]]).
- Множитель опыта за убийство (шаг 11) — конечный, больше нуля, по умолчанию 1: старые вызовы с тремя аргументами дают опыт как раньше (параметр по умолчанию, как в C++). `ScaleExperience(опыт)` — опыт × множитель, округлённый до целого (половина вверх), отрицательный опыт — 0, сверху ограничен `int.MaxValue`. Зовёт [[Main]] при каждом убийстве.
- Множитель золота с монстров (шаг 11) — конечный, больше нуля; задаётся второй перегрузкой конструктора (прежняя осталась как была), без неё 1. `ScaleGold(золото)` — золото × множитель, округлённое до целого (половина вверх); выпавшее золото (больше 0) не меньше 1; отрицательное — 0; сверху `int.MaxValue`. Зовёт [[LootController]] на каждый бросок добычи.
- **Качество добычи** — веса «пола» редкости: редкость предмета — лучшая из броска по таблице врага и броска по этим весам (`ItemGenerator.RollRarityWithFloor`, [[ItemGenerator]]); пол 100/0/0/0 ничего не меняет. По тем же весам высшей открытой ступени поднимается редкость товаров магазина. Проверяются при создании так же, как в [[ShopRules]]. Правило и числа: [[Ступень в добыче]].
- Уровень выпадающих предметов сюда не входит: он равен номеру ступени (`DifficultyRules.ItemLevelForTier`).

> [!warning] Черновик
> Качество добычи задано весами редкостей, а не отдельным множителем: так ступень прямо подставляется в генератор. Числа в `difficulty_rules.tres` черновые.

Откуда числа: подресурс [[TierDef]] в [[DifficultyRulesDef]]. Множители монстров и опыта применяет заход ([[Ступени в заходе]]), пол редкости и множитель золота — добыча и магазин ([[Ступень в добыче]]).

Связанные: [[DifficultyRules]], [[Ступени сложности]].

## Тесты

`tests/Progression/TierSpecTests.cs`.
