---
tags: [модель]
---

# StartingItem

Предмет, с которым начинает новый герой: место, Id базы, редкость, уровень. Запись `Game.Core.Progression.StartingItem`, файл `core/Progression/StartingItem.cs`. Список лежит в [[ProfileRules]] (`StartingItems`), предметы из него собирает `HeroProfile.CreateNew` ([[HeroProfile]]).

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

- Проверки: место и редкость внутри перечислений, Id не пустой, уровень ≥ 1. Подходит ли база к месту, проверяет `CreateNew` по справочнику ([[IItemCatalog]]).
- Бонусов у стартового предмета нет.
- Откуда числа: [[ProfileRulesDef]] (`StartingWeapon1`, `StartingWeapon2`, `StartingShield`, `StartingRarity`, `StartingItemLevel`): меч, лук и деревянный щит. Щит на старте — `DESIGN.md`, раздел 5. Как используется: [[Герой на профиле]].

## Тесты

`tests/Progression/HeroProfileTests.cs` (класс `HeroProfileCreateNewTests`): проверки записи и списка в [[ProfileRules]].
