---
tags: [модель]
---

# ProfileRules

Правила, из которых собирается [[HeroProfile]]. Класс `Game.Core.Progression.ProfileRules`, файл `core/Progression/ProfileRules.cs`.

```csharp
public sealed class ProfileRules
{
    public ProfileRules(StatRules stats, LevelRules levels, DifficultyRules difficulty,
        int backpackCapacity = Backpack.DefaultCapacity,
        ShopRules? shop = null, PriceRules? prices = null);
    public ProfileRules(StatRules stats, LevelRules levels, DifficultyRules difficulty,
        int backpackCapacity, IEnumerable<StartingItem> startingItems,
        ShopRules? shop = null, PriceRules? prices = null);

    public StatRules Stats { get; }
    public LevelRules Levels { get; }
    public DifficultyRules Difficulty { get; }
    public int BackpackCapacity { get; }
    public ShopRules? Shop { get; }
    public PriceRules? Prices { get; }
    public bool HasShop { get; }
    public IReadOnlyList<StartingItem> StartingItems { get; }
}
```

- [[StatRules]], [[LevelRules]], [[DifficultyRules]] и вместимость рюкзака (по умолчанию 20, не меньше 1).
- Магазин: [[ShopRules]] и [[PriceRules]]. Они необязательны, но задаются вместе: одно без другого — `ArgumentException`. Без них у профиля нет магазина (`HeroProfile.Shop == null`); так собирают профиль проверки, которым магазин не нужен ([[ItemDataCheck]], тесты). Необязательные параметры стоят в конце, поэтому прежние вызовы с тремя правилами и вместимостью компилируются без правок. `HasShop` помечен `[MemberNotNullWhen]`: после проверки компилятор знает, что `Shop` и `Prices` не `null`.
- `StartingItems` (шаг 9) — стартовые предметы новой игры ([[StartingItem]]), их надевает `HeroProfile.CreateNew`. Конструктор без списка даёт пустой список; перегрузка со списком принимает и магазин теми же необязательными параметрами. Список копируется; `null` в нём — `ArgumentNullException`, два предмета на одно место — `ArgumentException`. Базы здесь не проверяются: справочника предметов у правил нет.
- Один объект нужен и новому профилю, и загрузке ([[SaveMapper]]`.Restore`), поэтому правила собраны вместе.
- Класс, а не record: внутри классы со словарями, сравнение по значению сравнило бы их по ссылке.

Откуда числа: ресурс [[ProfileRulesDef]] (`data/progression/profile_rules.tres`) собирает их из [[StatRulesDef]], [[LevelRulesDef]], [[DifficultyRulesDef]], [[ShopRulesDef]] и [[PriceRulesDef]]; у игрового профиля магазин есть всегда. Создаёт запись автозагрузка [[Session]] при запуске.
