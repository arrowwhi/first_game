---
tags: [модель]
---

# HeroClassSpec

Описание одного класса героя для логики: класс, есть ли слот щита, стартовый набор, стартовая база основных характеристик, какие производные читает приём на ПКМ. Класс `Game.Core.Progression.HeroClassSpec`, файл `core/Progression/HeroClassSpec.cs`. Список классов лежит в [[ProfileRules]] (`Classes`); собирается из [[HeroClassDef]] (`ToSpec`).

```csharp
public sealed class HeroClassSpec
{
    public HeroClassSpec(string heroClass, bool hasShieldSlot, IEnumerable<StartingItem> startingItems,
        IReadOnlyDictionary<StatId, float>? basePrimaries = null, IEnumerable<StatId>? moveStats = null,
        TalentTreeSpec? talents = null);
    public string Class { get; }
    public bool HasShieldSlot { get; }
    public IReadOnlyList<StartingItem> StartingItems { get; }
    public IReadOnlyDictionary<StatId, float>? BasePrimaries { get; }
    public IReadOnlyList<StatId> MoveStats { get; }
    public TalentTreeSpec? Talents { get; }
    public float StartingPrimary(StatId primary, LevelRules levels);
}
```

- `BasePrimaries` (шаг 13, этап 2) — стартовая база основных класса до раскладки очков: у классов игры 10 в главной (воин Сила, лучник Ловкость, маг Интеллект), не указанная основная — 0. `null` — своей базы у класса нет, база общая из [[LevelRules]]: так собраны тестовые классы, которым база не важна. Словарь копируется при создании.
- `MoveStats` — производные, которые читает приём класса на ПКМ: у мага (барьер) `BarrierCapacity`, у воина и лучника пусто (прочность щита идёт от слота щита). Приходят из `HeroMoveDef.UsedStats` через [[HeroClassDef]]; повторы убираются, основная или число вне [[StatId]] — `ArgumentOutOfRangeException`. По ним и по `HasShieldSlot` лагерь решает, какие производные показывать: [[ClassStatRelevance]].
- `Talents` — дерево талантов класса ([[TalentTreeSpec]], [[Дерево талантов]]); `null` — дерева нет. Дерево другого класса — `ArgumentException`.
- `StartingPrimary(p, levels)` — база основной `p` по правилам класса: своя, а без неё — `levels.StartingPrimary(p)`; не основная — `ArgumentException`. Профиль берёт её через `HeroProfile.StartingPrimary` ([[HeroProfile]], [[Классы героя]]).

- Проверки конструктора: Id класса не пустой ([[HeroClassId]]); стартовые предметы ([[StartingItem]]) только в местах `Weapon1`, `Weapon2`, `Shield`, без повторов мест; `Shield` — только при `HasShieldSlot`; ключи `basePrimaries` — только основные (`ArgumentException`), значения конечные и не меньше нуля (`ArgumentOutOfRangeException`).
- Подходит ли база предмета классу, конструктор не знает (баз у него нет): это проверяют `HeroProfile.CreateNew` и `TryChangeClass` по справочнику ([[IItemCatalog]]), а для данных игры — [[ItemDataCheck]].
- Набор выдаётся классу один раз за профиль: `HeroProfile.StartingKitsGiven` ([[HeroProfile]]).

## Тесты

`tests/Progression/HeroProfileTests.cs` (класс `HeroProfileCreateNewTests`), характеристики приёма и правило видимости — `tests/Progression/ClassStatRelevanceTests.cs`, стартовая база — `tests/Progression/HeroClassTests.cs` (раздел «Стартовая база характеристик класса»), тестовые классы — `tests/Progression/TestClasses.cs` (`All` без своей базы, `WithBases` — как в данных игры).
