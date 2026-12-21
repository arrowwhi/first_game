---
tags: [модель]
---

# Shop

Магазин в лагере: ассортимент, покупка в рюкзак, продажа из рюкзака. Класс `Game.Core.Progression.Shop`, файл `core/Progression/Shop.cs`.

```csharp
public sealed class Shop
{
    public Shop(ShopRules rules, PriceRules prices);
    public Shop(ShopRules rules, PriceRules prices, IEnumerable<ItemInstance> stock);

    public ShopRules Rules { get; }
    public PriceRules Prices { get; }
    public IReadOnlyList<ItemInstance> Stock { get; }

    public int BuyPrice(ItemInstance item);
    public int SellPrice(ItemInstance item);

    public void Restock(int itemLevel, IReadOnlyList<ItemBaseSpec> bases,
        IReadOnlyDictionary<ItemSlot, IReadOnlyList<AffixSpec>> affixPools, Random rng);
    public PurchaseResult TryBuy(ItemInstance item, Wallet wallet, Backpack backpack);
    public bool Sell(ItemInstance item, Wallet wallet, Backpack backpack);

    public event Action? StockChanged;
}
```

| Член | Смысл |
|---|---|
| `Stock` | предметы на продажу по порядку; обёртка только для чтения; для сохранения достаточно этого списка |
| `Restock(...)` | пересоздать ассортимент целиком |
| `TryBuy(item, …)` | купить; результат — [[PurchaseResult]] |
| `Sell(item, …)` | продать предмет из рюкзака; `false`, если его там нет |
| `StockChanged` | ассортимент изменился: обновлён или куплен предмет |

Второй конструктор принимает готовый ассортимент без генерации (восстановление из сохранения): не больше `StockSize` предметов, без `null` и повторов по ссылке.

Покупка и продажа по шагам, атомарность и черновые решения: [[Магазин и цены]].

Связанные модели: [[ShopRules]], [[PriceRules]], [[Wallet]], [[Backpack]], [[ItemGenerator]].

## Тесты

`tests/Progression/ShopTests.cs`: размер ассортимента, детерминизм по зерну, пересоздание, покупка без денег и при полном рюкзаке ничего не меняет, продажа, восстановление.
