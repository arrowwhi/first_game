---
tags: [модель]
---

# HeroProfile

Всё постоянное состояние героя между заходами: характеристики, уровень и очки, экипировка, рюкзак, золото, открытые ступени сложности, ассортимент магазина. Класс `Game.Core.Progression.HeroProfile`, файл `core/Progression/HeroProfile.cs`. Его держит автозагрузка [[Session]], его же сохраняет и восстанавливает [[SaveMapper]].

```csharp
public sealed class HeroProfile
{
    public HeroProfile(ProfileRules rules);
    public HeroProfile(ProfileRules rules, HeroLevel heroLevel, Wallet wallet, DifficultyTiers tiers,
        IEnumerable<ItemInstance>? shopStock = null);
    public static HeroProfile CreateNew(ProfileRules rules, IItemCatalog catalog);

    public ProfileRules Rules { get; }
    public StatBlock Stats { get; }
    public HeroLevel HeroLevel { get; }
    public Equipment Equipment { get; }
    public Backpack Backpack { get; }
    public Wallet Wallet { get; }
    public DifficultyTiers Tiers { get; }
    public Shop? Shop { get; }

    public void RestockShop(ShopStockSource source, Random rng);
}
```

| Член | Смысл |
|---|---|
| `Rules` | правила профиля, [[ProfileRules]] |
| `Stats` | [[StatBlock]] героя на `Rules.Stats` |
| `HeroLevel` | [[HeroLevel]] на `Rules.Levels` |
| `Equipment` | [[Equipment]], построена на `Stats` |
| `Backpack` | [[Backpack]] вместимостью `Rules.BackpackCapacity` |
| `Wallet` | [[Wallet]] |
| `Tiers` | [[DifficultyTiers]] на `Rules.Difficulty` |
| `Shop` | [[Shop]] на `Rules.Shop` и `Rules.Prices`; `null`, если у правил нет магазина (`ProfileRules.HasShop`) |
| `RestockShop(source, rng)` | пересоздать ассортимент: `Shop.Restock` с уровнем и полом редкости высшей открытой ступени |

- **Пустой профиль** `HeroProfile(rules)`: уровень 1, ничего не надето, рюкзак пуст, золота нет, открыта ступень 1, ассортимент магазина пуст.
- **Новая игра** `CreateNew(rules, catalog)` (шаг 9): пустой профиль, на который надеты стартовые предметы `rules.StartingItems` ([[StartingItem]]): база из справочника [[IItemCatalog]], уровень и редкость из записи, без бонусов. Базы нет в справочнике или она не подходит к месту — `ArgumentException` с местом и Id. Так создают профиль `Session.NewGame` (и неудачная загрузка) и [[Main]] без автозагрузки. Профиль из сохранения стартовых предметов не получает: что надето, решил игрок ([[Герой на профиле]]).
- **Профиль из частей** — для загрузки: уровень, золото и ступени приходят готовыми, рюкзак и экипировка создаются пустыми, предметы кладутся после. Уровень и ступени должны быть построены на тех же объектах правил, что лежат в `rules` (сравнение по ссылке), иначе `ArgumentException`. Ассортимент магазина приходит сразу последним параметром (у `Shop` нет метода «положить товар»): не больше `StockSize`, без `null` и повторов; непустой ассортимент при правилах без магазина — `ArgumentException`.
- **Связь уровня с характеристиками** профиль держит сам: `HeroLevel.ApplyTo(Stats)` вызывается при создании и после каждого `PointsChanged`. Базы основных всегда равны стартовой базе плюс разложенные очки. Подписка без отписки: уровень принадлежит профилю и живёт столько же.
- Модификаторы надетых предметов вешает `Equipment` на тот же `Stats`.
- **Ассортимент магазина** — часть профиля: он сохраняется вместе с героем ([[SaveData]], поле `shopStock`) и меняется только покупкой (`Shop.TryBuy`) и явным `RestockShop`. Ни опыт, ни золото, ни ступени, ни рюкзак его не трогают.
- **Уровень товаров** при `RestockShop` — `Rules.Difficulty.ItemLevelForTier(Tiers.HighestOverall)`: высшая открытая ступень среди всех уровней ([[DifficultyTiers]]). Это черновик: так уровень товаров растёт вместе с прогрессом, а не с ареной, выбранной для следующего захода. Редкость товаров (шаг 11) — лучшая из броска по весам магазина и броска по полу той же ступени (`Rules.Difficulty.Tier(t).LootRarityWeights`, [[Ступень в добыче]]); на ступени 1 ассортимент тот же, что без пола. Когда звать `RestockShop`, решает лагерь ([[ShopScreen]]).
- Свойство `HeroLevel` названо как его тип. C# это разрешает (приём «Color Color»).

Логики экранов здесь нет: перенос предметов — [[ItemTransfer]], покупка — [[Shop]], раскладка очков с предпросмотром — [[AllocationDraft]].

## Тесты

`tests/Progression/HeroProfileTests.cs`: пустой профиль, пересчёт характеристик после раскладки и сброса очков, экипировка на тех же характеристиках, профиль из частей, отказ на чужих правилах, магазин из правил и его отсутствие, уровень товаров по высшей ступени и одинаковый ассортимент при одном зерне, ассортимент меняется только покупкой и обновлением, ассортимент в профиле из частей, правила магазина и цены только вместе. Класс `HeroProfileCreateNewTests` в том же файле: стартовые меч, лук и щит без бонусов (бонусы щита сразу действуют с мечом), пустой список, неизвестная база и база не к месту дают исключение, проверки [[ProfileRules]] и [[StartingItem]].

## Герой в заходе

Блок `Stats` профиля герой в заходе не делит: у героя свой блок, на который [[HeroStatsMirror]] копирует базы и модификаторы предметов, а модификаторы захода остаются только на герое ([[Герой на профиле]]).
