---
tags: [модель]
---

# HeroClassSpec

Описание одного класса героя для логики: класс, есть ли слот щита, стартовый набор. Класс `Game.Core.Progression.HeroClassSpec`, файл `core/Progression/HeroClassSpec.cs`. Список классов лежит в [[ProfileRules]] (`Classes`); собирается из [[HeroClassDef]] (`ToSpec`).

```csharp
public sealed class HeroClassSpec
{
    public HeroClassSpec(HeroClass heroClass, bool hasShieldSlot, IEnumerable<StartingItem> startingItems);
    public HeroClass Class { get; }
    public bool HasShieldSlot { get; }
    public IReadOnlyList<StartingItem> StartingItems { get; }
}
```

- Проверки конструктора: класс определён и не `None` ([[HeroClass]]); стартовые предметы ([[StartingItem]]) только в местах `Weapon1`, `Weapon2`, `Shield`, без повторов мест; `Shield` — только при `HasShieldSlot`.
- Подходит ли база предмета классу, конструктор не знает (баз у него нет): это проверяют `HeroProfile.CreateNew` и `TryChangeClass` по справочнику ([[IItemCatalog]]), а для данных игры — [[ItemDataCheck]].
- Набор выдаётся классу один раз за профиль: `HeroProfile.StartingKitsGiven` ([[HeroProfile]]).

## Тесты

`tests/Progression/HeroProfileTests.cs` (класс `HeroProfileCreateNewTests`), тестовые классы — `tests/Progression/TestClasses.cs`.
