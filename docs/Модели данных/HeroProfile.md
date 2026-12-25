---
tags: [модель]
---

# HeroProfile

Всё постоянное состояние героя между заходами: класс, характеристики, уровень и очки, экипировка, рюкзак, золото, открытые ступени сложности, ассортимент магазина, рекорд бесконечного режима. Класс `Game.Core.Progression.HeroProfile`, файл `core/Progression/HeroProfile.cs`. Его держит автозагрузка [[Session]], его же сохраняет и восстанавливает [[SaveMapper]].

```csharp
public sealed class HeroProfile
{
    public HeroProfile(ProfileRules rules);
    public HeroProfile(ProfileRules rules, HeroLevel heroLevel, Wallet wallet, DifficultyTiers tiers,
        IEnumerable<ItemInstance>? shopStock = null, string? heroClass = null,
        IEnumerable<string>? startingKitsGiven = null, int endlessBest = 0);
    public static HeroProfile CreateNew(ProfileRules rules, IItemCatalog catalog, string heroClass);

    public ProfileRules Rules { get; }
    public string Class { get; }
    public IReadOnlyCollection<string> StartingKitsGiven { get; }
    public event Action<string>? ClassChanged;
    public StatBlock Stats { get; }
    public HeroLevel HeroLevel { get; }
    public Equipment Equipment { get; }
    public Backpack Backpack { get; }
    public Wallet Wallet { get; }
    public DifficultyTiers Tiers { get; }
    public Shop? Shop { get; }
    public int EndlessBest { get; }
    public TalentLoadout? Talents { get; }

    public TalentLoadout? TalentsOf(string heroClass);

    public bool RecordEndlessDepth(int roomsCleared);
    public void RestockShop(ShopStockSource source, Random rng);
    public int ClassChangeSpaceNeeded(string target);
    public ClassChangeResult TryChangeClass(string target, IItemCatalog catalog);
}
```

| Член | Смысл |
|---|---|
| `Rules` | правила профиля, [[ProfileRules]] |
| `Class` | класс героя ([[HeroClassId]], шаг 13); хранится в `Equipment.Class`. У правил без классов — `None` |
| `StartingKitsGiven` | классы, которым стартовый набор уже выдан: второй раз набор не выдаётся; класс с пустым набором сюда не попадает |
| `ClassChanged` | класс сменён (`TryChangeClass`); приходит один раз в конце смены |
| `ClassChangeSpaceNeeded(target)` | сколько свободных ячеек рюкзака нужно для смены класса; 0 — для текущего и неизвестного класса |
| `TryChangeClass(target, catalog)` | сменить класс одной операцией ([[ClassChangeResult]], [[Классы героя]]) |
| `Stats` | [[StatBlock]] героя на `Rules.Stats` |
| `HeroLevel` | [[HeroLevel]] на `Rules.Levels` |
| `Equipment` | [[Equipment]], построена на `Stats` |
| `Backpack` | [[Backpack]] вместимостью `Rules.BackpackCapacity` |
| `Wallet` | [[Wallet]] |
| `Tiers` | [[DifficultyTiers]] на `Rules.Difficulty` |
| `Shop` | [[Shop]] на `Rules.Shop` и `Rules.Prices`; `null`, если у правил нет магазина (`ProfileRules.HasShop`) |
| `EndlessBest` | рекорд бесконечного режима ([[EndlessRules]], шаг 14): наибольшее число комнат, пройденных за один заход; 0 у нового профиля |
| `Talents`, `TalentsOf(класс)` | раскладка талантов текущего или любого класса ([[TalentLoadout]], [[Дерево талантов]]); `null` — у класса нет дерева. Раскладка у каждого класса своя, смена класса её не трогает |
| `RecordEndlessDepth(roomsCleared)` | записать рекорд, если число больше текущего; `true` — рекорд стал новым. Отрицательное — `ArgumentOutOfRangeException` |
| `RestockShop(source, rng)` | пересоздать ассортимент: `Shop.Restock` с уровнем и полом редкости высшей открытой ступени, классом героя и `Rules.OwnClassItemChance` («чаще своё») |

- **Пустой профиль** `HeroProfile(rules)`: класс `rules.DefaultClass` (у правил без классов — `None`), уровень 1, ничего не надето, рюкзак пуст, золота нет, открыта ступень 1, ассортимент магазина пуст.
- **Новая игра** `CreateNew(rules, catalog, heroClass)` (шаг 9, класс — шаг 13): пустой профиль выбранного класса, на который надет стартовый набор класса (`HeroClassSpec.StartingItems`, [[HeroClassSpec]], [[StartingItem]]): база из справочника [[IItemCatalog]], уровень и редкость из записи, без бонусов; класс записан в `StartingKitsGiven`. Класса нет в правилах, базы нет в справочнике, она не подходит к месту или она чужого класса — `ArgumentException`. Так создают профиль `Session.NewGame(класс)`, неудачная загрузка и [[Main]] без автозагрузки (оба — с `DefaultClass`). Профиль из сохранения стартовых предметов не получает: что надето, решил игрок ([[Герой на профиле]]).
- **Профиль из частей** — для загрузки: уровень, золото, ступени, класс и выданные наборы приходят готовыми (класс и каждый выданный класс должны быть в правилах), рюкзак и экипировка создаются пустыми, предметы кладутся после. Уровень и ступени должны быть построены на тех же объектах правил, что лежат в `rules` (сравнение по ссылке), иначе `ArgumentException`. Ассортимент магазина приходит сразу последним параметром (у `Shop` нет метода «положить товар»): не больше `StockSize`, без `null` и повторов; непустой ассортимент при правилах без магазина — `ArgumentException`.
- **Связь уровня с характеристиками** профиль держит сам: `HeroLevel.ApplyTo(Stats, StartingPrimary)` вызывается при создании, после каждого `PointsChanged` и при смене класса. Базы основных всегда равны стартовой базе плюс разложенные очки. Стартовая база — `StartingPrimary(p)` (шаг 13, этап 2): база текущего класса (`HeroClassSpec.BasePrimaries`, [[HeroClassSpec]]), а у класса без своей базы и у правил без классов — `Rules.Levels.StartingPrimary(p)` ([[LevelRules]]). Класс ставится раньше баз, поэтому и новая игра, и профиль из сохранения (в том числе версии 1, где класс выведен по оружию) сразу получают базу своего класса. Подписка без отписки: уровень принадлежит профилю и живёт столько же.
- **Данные класса** `ClassSpec` — запись текущего класса из правил (`Rules.FindClass(Class)`, [[HeroClassSpec]]); у правил без классов `null`. По ней лагерь решает, какие производные показывать ([[ClassStatRelevance]]).
- Модификаторы надетых предметов вешает `Equipment` на тот же `Stats`.
- **Ассортимент магазина** — часть профиля: он сохраняется вместе с героем ([[SaveData]], поле `shopStock`) и меняется только покупкой (`Shop.TryBuy`) и явным `RestockShop`. Ни опыт, ни золото, ни ступени, ни рюкзак его не трогают.
- **Уровень товаров** при `RestockShop` — `Rules.Difficulty.ItemLevelForTier(Tiers.HighestOverall)`: высшая открытая ступень среди всех уровней ([[DifficultyTiers]]). Это черновик: так уровень товаров растёт вместе с прогрессом, а не с ареной, выбранной для следующего захода. Редкость товаров (шаг 11) — лучшая из броска по весам магазина и броска по полу той же ступени (`Rules.Difficulty.Tier(t).LootRarityWeights`, [[Ступень в добыче]]); на ступени 1 ассортимент тот же, что без пола. Когда звать `RestockShop`, решает лагерь ([[ShopScreen]]).
- **Рекорд бесконечного режима** `EndlessBest` (шаг 14) только растёт: его меняет лишь `RecordEndlessDepth`, меньшее или равное число ничего не делает. По плану шага 14 рекорд пишется на каждой зачистке комнаты, чтобы не теряться при выходе через паузу. В профиль из частей он приходит параметром `endlessBest` (не меньше нуля), в сохранении — поле `endlessBest` ([[SaveData]]).
- **Смена класса** `TryChangeClass` (шаг 13): снимает в рюкзак оружие и щит, которые новый класс не принимает, ставит класс в экипировку, делает активным `Weapon1`, возвращает очки (`HeroLevel.ResetAllocation`), ставит базы основных нового класса (даже если очков не было) и, если набор класса не выдавался, надевает его. Всё проверяется заранее, при отказе профиль не меняется; характеристики — одной пакетной правкой, `ClassChanged` — в конце. Подробно: [[Классы героя]].
- Свойство `HeroLevel` названо как его тип. C# это разрешает (приём «Color Color»).

Логики экранов здесь нет: перенос предметов — [[ItemTransfer]], покупка — [[Shop]], раскладка очков с предпросмотром — [[AllocationDraft]].

## Тесты

`tests/Progression/HeroProfileTests.cs`: пустой профиль, пересчёт характеристик после раскладки и сброса очков, экипировка на тех же характеристиках, профиль из частей, отказ на чужих правилах, магазин из правил и его отсутствие, уровень товаров по высшей ступени и одинаковый ассортимент при одном зерне, ассортимент меняется только покупкой и обновлением, ассортимент в профиле из частей, правила магазина и цены только вместе, рекорд бесконечного режима (только растёт, из частей, отрицательный — исключение). Класс `HeroProfileCreateNewTests` в том же файле: набор каждого класса без бонусов (у воина бонусы щита сразу действуют с мечом), класс вне правил, неизвестная база, база не к месту и чужого класса дают исключение, проверки [[ProfileRules]], [[HeroClassSpec]] и [[StartingItem]]. Смена класса — `tests/Progression/HeroClassTests.cs`: воин → лучник и обратно без второго набора, полный рюкзак, впритык по месту, тот же и неизвестный класс, ошибка в наборе, магазин «чаще своё».

## Герой в заходе

Блок `Stats` профиля герой в заходе не делит: у героя свой блок, на который [[HeroStatsMirror]] копирует базы и модификаторы предметов, а модификаторы захода остаются только на герое ([[Герой на профиле]]).
