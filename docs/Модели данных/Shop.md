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

    public void Restock(int itemLevel, ShopStockSource source, Random rng);
    public void Restock(int itemLevel, IReadOnlyDictionary<Rarity, float> rarityFloor,
        ShopStockSource source, Random rng, HeroClass heroClass = HeroClass.None, float ownClassChance = 0f);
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
| `Restock(level, source, rng)` | пересоздать ассортимент целиком из [[ShopStockSource]]: набор бонусов у каждой базы свой |
| `Restock(level, rarityFloor, source, rng)` | то же, редкость каждого товара поднимается полом ступени: лучшая из броска по весам магазина и броска по `rarityFloor` (`ItemGenerator.RaiseToFloor`, шаг 11). Порядок обращений к `rng`: база, редкость, пол (если может поднять), бонусы; пол «только обычный» даёт прежний ассортимент. Неверный пол — исключение до изменений. Класс героя и шанс своего класса (шаг 13) — выбор базы «чаще своё» через `LootRoller.PickBaseIndex` ([[LootRoller]], [[Классы героя]]); с `None` ассортимент тот же, что раньше. Класс вне перечисления или шанс вне [0, 1] — исключение до изменений |
| `Restock(level, bases, affixPools, rng)` | то же, набор бонусов по типу предмета; обёртка над первой перегрузкой с тем же порядком обращений к `rng` |
| `TryBuy(item, …)` | купить; результат — [[PurchaseResult]] |
| `Sell(item, …)` | продать предмет из рюкзака; `false`, если его там нет |
| `StockChanged` | ассортимент изменился: обновлён или куплен предмет |

Второй конструктор принимает готовый ассортимент без генерации (восстановление из сохранения): не больше `StockSize` предметов, без `null` и повторов по ссылке.

В игре магазин живёт в профиле героя: [[HeroProfile]]`.Shop` создаётся из правил профиля, ассортимент сохраняется вместе с героем ([[SaveData]], поле `shopStock`), обновляет его `HeroProfile.RestockShop`: уровень и пол редкости высшей открытой ступени ([[Ступень в добыче]]), класс героя на момент обновления и `OwnClassItemChance`. Экран — [[ShopScreen]].

Покупка и продажа по шагам, атомарность и черновые решения: [[Магазин и цены]].

Связанные модели: [[ShopRules]], [[PriceRules]], [[ShopStockSource]], [[Wallet]], [[Backpack]], [[ItemGenerator]], [[HeroProfile]].

## Тесты

`tests/Progression/ShopTests.cs`: размер ассортимента, детерминизм по зерну, пересоздание, источник с наборами по базам, записанный заранее ассортимент для фиксированного зерна у обеих перегрузок (якорь порядка обращений к `rng`), ассортимент не меняется от продажи и цен, покупка без денег и при полном рюкзаке ничего не меняет, продажа, восстановление. Пол редкости: «только обычный» даёт записанный ассортимент и тот же расход `rng`, пол «только эпический» — все товары эпические, доли по формуле, неверный пол — исключение без изменений.
