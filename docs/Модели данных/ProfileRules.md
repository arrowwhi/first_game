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
        int backpackCapacity, IEnumerable<HeroClassSpec> classes, HeroClass defaultClass, float ownClassItemChance,
        ShopRules? shop = null, PriceRules? prices = null);

    public StatRules Stats { get; }
    public LevelRules Levels { get; }
    public DifficultyRules Difficulty { get; }
    public int BackpackCapacity { get; }
    public ShopRules? Shop { get; }
    public PriceRules? Prices { get; }
    public bool HasShop { get; }
    public IReadOnlyList<HeroClassSpec> Classes { get; }
    public HeroClass DefaultClass { get; }
    public float OwnClassItemChance { get; }
    public bool HasClasses { get; }
    public HeroClassSpec? FindClass(HeroClass heroClass);
}
```

- [[StatRules]], [[LevelRules]], [[DifficultyRules]] и вместимость рюкзака (по умолчанию 20, не меньше 1).
- Магазин: [[ShopRules]] и [[PriceRules]]. Они необязательны, но задаются вместе: одно без другого — `ArgumentException`. Без них у профиля нет магазина (`HeroProfile.Shop == null`); так собирают профиль проверки, которым магазин не нужен ([[ItemDataCheck]], тесты). Необязательные параметры стоят в конце, поэтому прежние вызовы с тремя правилами и вместимостью компилируются без правок. `HasShop` помечен `[MemberNotNullWhen]`: после проверки компилятор знает, что `Shop` и `Prices` не `null`.
- Классы героя (шаг 13, [[Классы героя]]): `Classes` — список [[HeroClassSpec]] со слотом щита и стартовым набором каждого класса, `DefaultClass` — класс новой игры по умолчанию (воин); старому сохранению без класса он достаётся, только если не надето ни оружие, ни щит (иначе класс выводится из надетого, [[SaveMapper]]), `OwnClassItemChance` — шанс своего класса при выборе классовой базы в добыче и магазине (0,7). Проверки: список не пуст, без `null` и повторов, `DefaultClass` в списке, шанс в [0, 1]. Конструктор без классов даёт пустой список, `DefaultClass = None` и шанс 0: такой профиль без класса и без проверки класса (так собирают профили проверки [[ItemDataCheck]] и часть тестов). Базы стартовых наборов здесь не проверяются: справочника предметов у правил нет.
- Общего списка стартовых предметов больше нет (был до шага 13): набор теперь только у класса.
- Один объект нужен и новому профилю, и загрузке ([[SaveMapper]]`.Restore`), поэтому правила собраны вместе.
- Класс, а не record: внутри классы со словарями, сравнение по значению сравнило бы их по ссылке.

Откуда числа: ресурс [[ProfileRulesDef]] (`data/progression/profile_rules.tres`) собирает их из [[StatRulesDef]], [[LevelRulesDef]], [[DifficultyRulesDef]], [[ShopRulesDef]], [[PriceRulesDef]] и [[HeroClassDef]]; у игрового профиля магазин и классы есть всегда. Создаёт запись автозагрузка [[Session]] при запуске.
