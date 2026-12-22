---
tags: [модель]
---

# ShopRules

Числа магазина: размер ассортимента и веса редкостей. Класс `Game.Core.Progression.ShopRules`, файл `core/Progression/ShopRules.cs`.

```csharp
public sealed class ShopRules
{
    public ShopRules(int stockSize, IReadOnlyDictionary<Rarity, float> rarityWeights);

    public int StockSize { get; }
    public IReadOnlyDictionary<Rarity, float> RarityWeights { get; }
}
```

- `StockSize` ≥ 1. По `DESIGN.md` (раздел 9) — 6, но число приходит данными.
- `RarityWeights` проверяются при создании по тем же правилам, что в `ItemGenerator.RollRarity` ([[ItemGenerator]]): ключи из перечисления, веса конечные и ≥ 0, хотя бы один больше нуля. Редкость без веса в магазине не появляется. Хранится своя копия в обёртке только для чтения.
- Базы предметов и наборы бонусов сюда не входят: их передают в `Shop.Restock` источником [[ShopStockSource]], из тех же данных, что и для добычи.

Проверку весов делит с [[TierSpec]] внутренний класс `RarityWeightCheck` (`internal`, виден только внутри `Game.Core`).

Откуда числа: ресурс [[ShopRulesDef]] (`shop_rules.tres`: 6 товаров, веса 50 / 35 / 12 / 3), через [[ProfileRulesDef]] и [[ProfileRules]]. Кто пользуется: [[Shop]].

## Тесты

`tests/Progression/ShopRulesTests.cs`.
