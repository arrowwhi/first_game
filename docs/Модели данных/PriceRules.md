---
tags: [модель]
---

# PriceRules

Цены предметов: покупка по уровню и редкости, продажа за долю. Класс `Game.Core.Progression.PriceRules`, файл `core/Progression/PriceRules.cs`.

```csharp
public sealed class PriceRules
{
    public PriceRules(int basePrice, float levelGrowth,
        IReadOnlyDictionary<Rarity, float> rarityMultipliers, float sellFraction);

    public int BasePrice { get; }
    public float LevelGrowth { get; }
    public float SellFraction { get; }

    public float RarityMultiplier(Rarity rarity);
    public int BuyPrice(int level, Rarity rarity);
    public int BuyPrice(ItemInstance item);
    public int SellPrice(ItemInstance item);
}
```

Формулы:

```
покупка = round(BasePrice × множитель редкости × (1 + LevelGrowth × (уровень − 1)))
продажа = floor(покупка × SellFraction)
```

- Множитель нужен для **каждой** [[Rarity]], иначе `ArgumentException` при создании.
- `BasePrice` ≥ 0, `LevelGrowth` ≥ 0 и конечный, множители ≥ 0 и конечные, `SellFraction` в `[0, 1]`.
- Цены `int`. Переполнение — `OverflowException`.
- Считается в `decimal` (десятичное число с плавающей точкой, в стандарте C++ аналога нет). Числа `float` из данных переводятся через их кратчайшую запись, поэтому `0,7f` становится ровно `0,7`, а цена продажи 100 × 0,7 даёт 70, а не 69.

> [!warning] Черновик
> - Формула по образцу роста предметов (`DESIGN.md`, 6.3). В `DESIGN.md` сказано только «цена зависит от уровня и редкости». Черновые числа лежат в `data/progression/price_rules.tres` ([[PriceRulesDef]]): база 100, рост 0,25, множители 1 / 2 / 4 / 8, продажа 0,25.
> - База предмета на цену не влияет: меч и амулет одного уровня и редкости стоят одинаково.
> - Округление: покупка к ближайшему, половина от нуля (12,5 → 13); продажа вниз.
> - Доля продажи — данные; по `DESIGN.md` четверть (0,25).

Откуда числа: ресурс [[PriceRulesDef]], через [[ProfileRulesDef]] и [[ProfileRules]]. Кто пользуется: [[Shop]], подсказка цены на экране [[ShopScreen]]. Как работает: [[Магазин и цены]].

## Тесты

`tests/Progression/PriceRulesTests.cs`: цены по уровню и редкости, округление, продажа за четверть, черновые числа из `price_rules.tres` по уровням 1–4, ошибки данных.
