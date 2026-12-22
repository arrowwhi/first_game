---
tags: [модель]
---

# ProfileRules

Правила, из которых собирается [[HeroProfile]]. Класс `Game.Core.Progression.ProfileRules`, файл `core/Progression/ProfileRules.cs`.

```csharp
public sealed class ProfileRules
{
    public ProfileRules(StatRules stats, LevelRules levels, DifficultyRules difficulty,
        int backpackCapacity = Backpack.DefaultCapacity);

    public StatRules Stats { get; }
    public LevelRules Levels { get; }
    public DifficultyRules Difficulty { get; }
    public int BackpackCapacity { get; }
}
```

- [[StatRules]], [[LevelRules]], [[DifficultyRules]] и вместимость рюкзака (по умолчанию 20, не меньше 1).
- Один объект нужен и новому профилю, и загрузке ([[SaveMapper]]`.Restore`), поэтому правила собраны вместе.
- Класс, а не record: внутри классы со словарями, сравнение по значению сравнило бы их по ссылке.

Откуда числа: ресурс [[ProfileRulesDef]] (`data/progression/profile_rules.tres`) собирает их из [[StatRulesDef]], [[LevelRulesDef]] и [[DifficultyRulesDef]]. Создаёт запись автозагрузка [[Session]] при запуске.
