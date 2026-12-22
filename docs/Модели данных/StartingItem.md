---
tags: [модель]
---

# StartingItem

Предмет, с которым начинает новый герой: место, Id базы, редкость, уровень. Запись `Game.Core.Progression.StartingItem`, файл `core/Progression/StartingItem.cs`. Набор лежит в классе героя ([[HeroClassSpec]] `StartingItems`, шаг 13), предметы из него собирают `HeroProfile.CreateNew` и `HeroProfile.TryChangeClass` ([[HeroProfile]]).

```csharp
public sealed record StartingItem
{
    public StartingItem(EquipSlot slot, string baseId, Rarity rarity, int level);
    public EquipSlot Slot { get; }
    public string BaseId { get; }
    public Rarity Rarity { get; }
    public int Level { get; }
}
```

- Проверки: место и редкость внутри перечислений, Id не пустой, уровень ≥ 1. Места в наборе класса — только `Weapon1`, `Weapon2`, `Shield` ([[HeroClassSpec]]). Подходит ли база к месту и классу, проверяют `CreateNew` и `TryChangeClass` по справочнику ([[IItemCatalog]]).
- Бонусов у стартового предмета нет.
- Откуда числа: Id баз — [[HeroClassDef]] (`StartingWeapon1`, `StartingWeapon2`, `StartingShield`): у воина меч и деревянный щит, у лучника лук, у мага посох; редкость и уровень общие — [[ProfileRulesDef]] (`StartingRarity`, `StartingItemLevel`). Наборы классов — `DESIGN.md`, раздел 6.6. Как используется: [[Герой на профиле]].

## Тесты

`tests/Progression/HeroProfileTests.cs` (класс `HeroProfileCreateNewTests`): проверки записи и набора в [[HeroClassSpec]].
