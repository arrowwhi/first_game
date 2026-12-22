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

    public float EnemyHealthMultiplier { get; }
    public float EnemyDamageMultiplier { get; }
    public float ExperienceMultiplier { get; }
    public IReadOnlyDictionary<Rarity, float> LootRarityWeights { get; }

    public int ScaleExperience(int experience);
}
```

- Множители здоровья и урона монстров — конечные, больше нуля. В заходе их получает каждый враг ([[Ступени в заходе]]).
- Множитель опыта за убийство (шаг 11) — конечный, больше нуля, по умолчанию 1: старые вызовы с тремя аргументами дают опыт как раньше (параметр по умолчанию, как в C++). `ScaleExperience(опыт)` — опыт × множитель, округлённый до целого (половина вверх), отрицательный опыт — 0, сверху ограничен `int.MaxValue`. Зовёт [[Main]] при каждом убийстве.
- **Качество добычи** — веса редкостей для `ItemGenerator.RollRarity` ([[ItemGenerator]]); проверяются при создании так же, как в [[ShopRules]].
- Уровень выпадающих предметов сюда не входит: он равен номеру ступени (`DifficultyRules.ItemLevelForTier`).

> [!warning] Черновик
> Качество добычи задано весами редкостей, а не отдельным множителем: так ступень прямо подставляется в генератор. Числа в `difficulty_rules.tres` черновые.

Откуда числа: подресурс [[TierDef]] в [[DifficultyRulesDef]]. Множители монстров и опыта применяет заход ([[Ступени в заходе]]). Веса редкостей добыча пока не читает: редкость выпавшего предмета берётся из таблицы добычи врага ([[Добыча с монстров]]).

Связанные: [[DifficultyRules]], [[Ступени сложности]].

## Тесты

`tests/Progression/TierSpecTests.cs`.
