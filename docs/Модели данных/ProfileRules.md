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
    public ProfileRules(StatRules stats, LevelRules levels, DifficultyRules difficulty,
        int backpackCapacity, IEnumerable<StartingItem> startingItems);

    public StatRules Stats { get; }
    public LevelRules Levels { get; }
    public DifficultyRules Difficulty { get; }
    public int BackpackCapacity { get; }
    public IReadOnlyList<StartingItem> StartingItems { get; }
}
```

- [[StatRules]], [[LevelRules]], [[DifficultyRules]] и вместимость рюкзака (по умолчанию 20, не меньше 1).
- `StartingItems` (шаг 9) — стартовые предметы новой игры ([[StartingItem]]), их надевает `HeroProfile.CreateNew`. Конструктор без списка даёт пустой список. Список копируется; `null` в нём — `ArgumentNullException`, два предмета на одно место — `ArgumentException`. Базы здесь не проверяются: справочника предметов у правил нет.
- Один объект нужен и новому профилю, и загрузке ([[SaveMapper]]`.Restore`), поэтому правила собраны вместе.
- Класс, а не record: внутри классы со словарями, сравнение по значению сравнило бы их по ссылке.

Откуда числа: ресурс [[ProfileRulesDef]] (`data/progression/profile_rules.tres`) собирает их из [[StatRulesDef]], [[LevelRulesDef]] и [[DifficultyRulesDef]]. Создаёт запись автозагрузка [[Session]] при запуске.
