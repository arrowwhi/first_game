using System.Globalization;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Progression;

public class ShopTests
{
    private const int Seed = 4242;

    private static readonly ShopRules Rules = new(6, new Dictionary<Rarity, float>
    {
        [Rarity.Common] = 1f,
        [Rarity.Rare] = 1f,
    });

    // Цена: 100 × редкость × (1 + 0,5 × (уровень − 1)); продажа за четверть.
    private static readonly PriceRules Prices = new(100, 0.5f, new Dictionary<Rarity, float>
    {
        [Rarity.Common] = 1f,
        [Rarity.Uncommon] = 2f,
        [Rarity.Rare] = 3f,
        [Rarity.Epic] = 4f,
    }, 0.25f);

    private static readonly ItemBaseSpec[] Bases = [Sword, Helmet, Amulet];

    private static readonly Dictionary<ItemSlot, IReadOnlyList<AffixSpec>> Pools = new()
    {
        [ItemSlot.Weapon] =
        [
            new AffixSpec("strength", StatId.Strength, ModifierKind.Flat, 1f, 3f),
            new AffixSpec("agility", StatId.Agility, ModifierKind.Flat, 1f, 3f),
        ],
        [ItemSlot.Helmet] = [new AffixSpec("max_health", StatId.MaxHealth, ModifierKind.Flat, 5f, 10f)],
    };

    private static Shop Stocked(int seed = Seed, int level = 1)
    {
        var shop = new Shop(Rules, Prices);
        shop.Restock(level, Bases, Pools, new Random(seed));
        return shop;
    }

    // Отпечаток предмета: по нему сравниваем ассортименты двух магазинов.
    private static string Print(ItemInstance item) =>
        $"{item.Base.Id}/{item.Level}/{item.Rarity}/" + string.Join(",", item.Affixes.Select(a => $"{a.AffixId}={a.Value}"));

    [Fact]
    public void New_EmptyStock()
    {
        Assert.Empty(new Shop(Rules, Prices).Stock);
    }

    [Fact]
    public void Restock_FillsStockSize_AtGivenLevel()
    {
        Shop shop = Stocked(level: 3);

        Assert.Equal(6, shop.Stock.Count);
        Assert.All(shop.Stock, item => Assert.Equal(3, item.Level));
        Assert.All(shop.Stock, item => Assert.Contains(item.Base, Bases));
        Assert.All(shop.Stock, item => Assert.Contains(item.Rarity, new[] { Rarity.Common, Rarity.Rare }));
    }

    [Fact]
    public void Restock_AffixesFromSlotPool_MissingSlotHasNone()
    {
        var shop = new Shop(new ShopRules(50, new Dictionary<Rarity, float> { [Rarity.Epic] = 1f }), Prices);
        shop.Restock(1, Bases, Pools, new Random(Seed));

        foreach (ItemInstance item in shop.Stock)
        {
            IEnumerable<string> allowed = Pools.GetValueOrDefault(item.Slot)?.Select(a => a.Id) ?? [];
            Assert.All(item.Affixes, a => Assert.Contains(a.AffixId, allowed));
        }

        Assert.All(shop.Stock.Where(i => i.Slot == ItemSlot.Amulet), i => Assert.Empty(i.Affixes));
        Assert.Contains(shop.Stock, i => i.Slot == ItemSlot.Amulet);
    }

    [Fact]
    public void Restock_SameSeed_SameStock()
    {
        Assert.Equal(Stocked().Stock.Select(Print), Stocked().Stock.Select(Print));
    }

    [Fact]
    public void Restock_DifferentSeed_DifferentStock()
    {
        Assert.NotEqual(Stocked(Seed).Stock.Select(Print), Stocked(Seed + 1).Stock.Select(Print));
    }

    [Fact]
    public void Restock_ReplacesWholeStock_AndRaisesEvent()
    {
        Shop shop = Stocked();
        ItemInstance[] before = shop.Stock.ToArray();
        int events = 0;
        shop.StockChanged += () => events++;

        shop.Restock(1, Bases, Pools, new Random(Seed + 1));

        Assert.Equal(6, shop.Stock.Count);
        Assert.All(shop.Stock, item => Assert.DoesNotContain(item, before));
        Assert.Equal(1, events);
    }

    [Fact]
    public void Restock_AfterPurchase_FullSizeAgain()
    {
        Shop shop = Stocked();
        var wallet = new Wallet(10_000);
        shop.TryBuy(shop.Stock[0], wallet, new Backpack());

        shop.Restock(1, Bases, Pools, new Random(Seed));

        Assert.Equal(6, shop.Stock.Count);
    }

    [Fact]
    public void Restock_BadArguments_Throw_StockKept()
    {
        Shop shop = Stocked();
        ItemInstance[] before = shop.Stock.ToArray();

        Assert.Throws<ArgumentException>(() => shop.Restock(1, [], Pools, new Random(Seed)));
        Assert.Throws<ArgumentOutOfRangeException>(() => shop.Restock(0, Bases, Pools, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => shop.Restock(1, [Sword, null!], Pools, new Random(Seed)));

        Assert.Equal(before, shop.Stock);
    }

    // Записанный заранее ассортимент для зерна AnchorSeed, уровня 2, правил AnchorRules и данных выше. Якорь порядка
    // обращений к rng: база, редкость, затем бонусы — для каждого товара по очереди. Перестановка обращений или новое
    // обращение сменит список. Зерно подобрано так, что есть все базы и редкости, товары без бонусов, с одним
    // и с двумя (у меча — в разном порядке). Список меняется сознательно, только вместе с порядком генерации.
    private const int AnchorSeed = 8;

    private static readonly string[] AnchorStock =
    [
        "amulet/2/Common/",
        "helmet/2/Uncommon/max_health=8.52537",
        "helmet/2/Uncommon/max_health=6.730423",
        "sword/2/Rare/strength=2.489419,agility=1.1583751",
        "sword/2/Epic/agility=2.006908,strength=2.8836398",
        "helmet/2/Epic/max_health=9.194615",
        "amulet/2/Rare/",
        "amulet/2/Rare/",
    ];

    // Отпечаток с точными значениями бонусов: R — кратчайшая запись, которая читается обратно в то же число.
    private static string ExactPrint(ItemInstance item) =>
        $"{item.Base.Id}/{item.Level}/{item.Rarity}/"
        + string.Join(",", item.Affixes.Select(a => $"{a.AffixId}={a.Value.ToString("R", CultureInfo.InvariantCulture)}"));

    // Для якоря: восемь товаров всех редкостей, чтобы в списке были и предметы без бонусов, и с несколькими.
    private static readonly ShopRules AnchorRules = new(8, new Dictionary<Rarity, float>
    {
        [Rarity.Common] = 1f,
        [Rarity.Uncommon] = 1f,
        [Rarity.Rare] = 1f,
        [Rarity.Epic] = 1f,
    });

    [Fact]
    public void Restock_Source_MatchesRecordedStock_ForFixedSeed()
    {
        var shop = new Shop(AnchorRules, Prices);
        shop.Restock(2, new ShopStockSource(Bases, b => Pools.GetValueOrDefault(b.Slot)), new Random(AnchorSeed));

        Assert.Equal(AnchorStock, shop.Stock.Select(ExactPrint));
    }

    [Fact]
    public void Restock_SlotPools_MatchesRecordedStock_ForFixedSeed()
    {
        // Перегрузка со словарём по слотам — обёртка над источником: тот же записанный ассортимент.
        var shop = new Shop(AnchorRules, Prices);
        shop.Restock(2, Bases, Pools, new Random(AnchorSeed));

        Assert.Equal(AnchorStock, shop.Stock.Select(ExactPrint));
    }

    [Fact]
    public void Restock_Source_AffixesPerBase()
    {
        // Два оружия с разными наборами: по одному ItemSlot их не различить, по базе — можно.
        var swordPool = new AffixSpec("melee", StatId.MeleePower, ModifierKind.Flat, 0.1f, 0.2f);
        var bowPool = new AffixSpec("ranged", StatId.RangedPower, ModifierKind.Flat, 0.1f, 0.2f);
        var source = new ShopStockSource([Sword, Bow], b => b == Sword ? [swordPool] : [bowPool]);
        var shop = new Shop(new ShopRules(40, new Dictionary<Rarity, float> { [Rarity.Uncommon] = 1f }), Prices);

        shop.Restock(1, source, new Random(Seed));

        Assert.Contains(shop.Stock, i => i.Base == Sword);
        Assert.Contains(shop.Stock, i => i.Base == Bow);
        Assert.All(shop.Stock, i => Assert.Equal(i.Base == Sword ? "melee" : "ranged", Assert.Single(i.Affixes).AffixId));
    }

    [Fact]
    public void Restock_Source_SameSeed_SameStock_StockKeptWithoutRestock()
    {
        var source = new ShopStockSource(Bases, b => Pools.GetValueOrDefault(b.Slot));
        var a = new Shop(Rules, Prices);
        var b = new Shop(Rules, Prices);
        a.Restock(1, source, new Random(Seed));
        b.Restock(1, source, new Random(Seed));
        string[] before = a.Stock.Select(Print).ToArray();

        // Продажа и цены ассортимент не трогают.
        var backpack = new Backpack();
        var own = new ItemInstance(Helmet, 1, Rarity.Common, []);
        backpack.TryAdd(own);
        a.Sell(own, new Wallet(), backpack);
        _ = a.BuyPrice(a.Stock[0]);

        Assert.Equal(b.Stock.Select(Print), a.Stock.Select(Print));
        Assert.Equal(before, a.Stock.Select(Print));
    }

    [Fact]
    public void ShopStockSource_Validates_AndCopiesPools()
    {
        Assert.Throws<ArgumentException>(() => new ShopStockSource([], _ => []));
        Assert.Throws<ArgumentNullException>(() => new ShopStockSource([Sword, null!], _ => []));
        Assert.Throws<ArgumentNullException>(() => new ShopStockSource(null!, _ => []));
        Assert.Throws<ArgumentNullException>(() => new ShopStockSource([Sword], null!));

        var pool = new List<AffixSpec> { new("strength", StatId.Strength, ModifierKind.Flat, 1f, 2f) };
        var source = new ShopStockSource([Sword, Amulet], b => b == Sword ? pool : null);
        pool.Clear();

        Assert.Equal([Sword, Amulet], source.Bases);
        Assert.Single(source.AffixesAt(0));
        Assert.Empty(source.AffixesAt(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.AffixesAt(2));
    }

    [Fact]
    public void TryBuy_Success_MovesItemAndSpendsGold()
    {
        Shop shop = Stocked();
        ItemInstance item = shop.Stock[2];
        int price = shop.BuyPrice(item);
        var wallet = new Wallet(price + 7);
        var backpack = new Backpack();
        var order = new List<string>();
        wallet.Changed += _ => order.Add("wallet");
        backpack.Changed += () => order.Add("backpack");
        shop.StockChanged += () => order.Add("stock");

        Assert.Equal(PurchaseResult.Bought, shop.TryBuy(item, wallet, backpack));

        Assert.Equal(7, wallet.Amount);
        Assert.Same(item, Assert.Single(backpack.Items));
        Assert.Equal(5, shop.Stock.Count);
        Assert.DoesNotContain(item, shop.Stock);
        Assert.Equal(new[] { "wallet", "backpack", "stock" }, order);
    }

    [Fact]
    public void TryBuy_PriceByLevelAndRarity()
    {
        var item = new ItemInstance(Sword, 3, Rarity.Rare, []);
        var shop = new Shop(Rules, Prices, [item]);
        var wallet = new Wallet(1000);

        shop.TryBuy(item, wallet, new Backpack());

        // 100 × 3 × (1 + 0,5 × 2) = 600.
        Assert.Equal(400, wallet.Amount);
    }

    [Fact]
    public void TryBuy_NotEnoughGold_NothingChanges()
    {
        Shop shop = Stocked();
        ItemInstance item = shop.Stock[0];
        var wallet = new Wallet(shop.BuyPrice(item) - 1);
        var backpack = new Backpack();
        int events = 0;
        wallet.Changed += _ => events++;
        backpack.Changed += () => events++;
        shop.StockChanged += () => events++;

        Assert.Equal(PurchaseResult.NotEnoughGold, shop.TryBuy(item, wallet, backpack));

        Assert.Equal(shop.BuyPrice(item) - 1, wallet.Amount);
        Assert.Empty(backpack.Items);
        Assert.Equal(6, shop.Stock.Count);
        Assert.Equal(0, events);
    }

    [Fact]
    public void TryBuy_BackpackFull_NothingChanges()
    {
        Shop shop = Stocked();
        ItemInstance item = shop.Stock[0];
        var wallet = new Wallet(10_000);
        var backpack = new Backpack(1);
        backpack.TryAdd(Make(Bow));
        int events = 0;
        wallet.Changed += _ => events++;
        backpack.Changed += () => events++;
        shop.StockChanged += () => events++;

        Assert.Equal(PurchaseResult.BackpackFull, shop.TryBuy(item, wallet, backpack));

        Assert.Equal(10_000, wallet.Amount);
        Assert.Equal(1, backpack.Count);
        Assert.Equal(6, shop.Stock.Count);
        Assert.Equal(0, events);
    }

    [Fact]
    public void TryBuy_NotInStock_NothingChanges()
    {
        Shop shop = Stocked();
        var wallet = new Wallet(10_000);
        var backpack = new Backpack();
        ItemInstance bought = shop.Stock[0];
        shop.TryBuy(bought, wallet, backpack);
        int gold = wallet.Amount;

        Assert.Equal(PurchaseResult.NotInStock, shop.TryBuy(bought, wallet, backpack));
        Assert.Equal(PurchaseResult.NotInStock, shop.TryBuy(Make(Sword), wallet, backpack));

        Assert.Equal(gold, wallet.Amount);
        Assert.Equal(1, backpack.Count);
        Assert.Equal(5, shop.Stock.Count);
    }

    [Fact]
    public void TryBuy_NotInStock_CheckedBeforeGold()
    {
        Shop shop = Stocked();

        Assert.Equal(PurchaseResult.NotInStock, shop.TryBuy(Make(Sword), new Wallet(), new Backpack()));
    }

    [Fact]
    public void Sell_AddsQuarterPrice_RemovesFromBackpack()
    {
        var shop = new Shop(Rules, Prices);
        var item = new ItemInstance(Sword, 2, Rarity.Uncommon, []);
        var backpack = new Backpack();
        backpack.TryAdd(item);
        var wallet = new Wallet(5);

        Assert.True(shop.Sell(item, wallet, backpack));

        // Покупка 100 × 2 × 1,5 = 300, продажа — 75.
        Assert.Equal(80, wallet.Amount);
        Assert.Empty(backpack.Items);
        Assert.Empty(shop.Stock);
    }

    [Fact]
    public void Sell_NotInBackpack_NothingChanges()
    {
        var shop = new Shop(Rules, Prices);
        var backpack = new Backpack();
        backpack.TryAdd(Make(Sword));
        var wallet = new Wallet(5);

        Assert.False(shop.Sell(Make(Sword), wallet, backpack));

        Assert.Equal(5, wallet.Amount);
        Assert.Equal(1, backpack.Count);
    }

    [Fact]
    public void TryBuy_WalletSubscriberFillsBackpack_Throws()
    {
        // Между проверками и TryAdd событие шлёт только кошелёк (при списании). Если его подписчик
        // занял последнюю ячейку, предмет не ляжет в рюкзак, и TryBuy бросает. Списание остаётся (см. описание Shop).
        Shop shop = Stocked();
        ItemInstance item = shop.Stock[0];
        int price = shop.BuyPrice(item);
        var wallet = new Wallet(price + 3);
        var backpack = new Backpack(1);
        int stockEvents = 0;
        wallet.Changed += _ => backpack.TryAdd(Make(Bow));
        shop.StockChanged += () => stockEvents++;

        Assert.Throws<InvalidOperationException>(() => shop.TryBuy(item, wallet, backpack));

        Assert.Equal(3, wallet.Amount);
        Assert.DoesNotContain(item, backpack.Items);
        Assert.Contains(item, shop.Stock);
        Assert.Equal(6, shop.Stock.Count);
        Assert.Equal(0, stockEvents);
    }

    [Fact]
    public void TryBuy_SubscriberRestocks_FreshStockKept()
    {
        // Подписчик рюкзака обновил ассортимент посреди покупки. Старый номер предмета указывает в новый список:
        // без повторного поиска магазин удалил бы из него чужой предмет.
        Shop shop = Stocked();
        ItemInstance item = shop.Stock[2];
        var wallet = new Wallet(10_000);
        var backpack = new Backpack();
        List<ItemInstance> fresh = [];
        backpack.Changed += () =>
        {
            shop.Restock(1, Bases, Pools, new Random(Seed + 1));
            fresh = shop.Stock.ToList();
        };

        Assert.Equal(PurchaseResult.Bought, shop.TryBuy(item, wallet, backpack));

        Assert.Same(item, Assert.Single(backpack.Items));
        Assert.Equal(6, shop.Stock.Count);
        Assert.Equal(fresh, shop.Stock);
        Assert.DoesNotContain(item, shop.Stock);
    }

    [Fact]
    public void Sell_WalletSubscriberRemovesItem_Throws()
    {
        // Золото прибавляется первым; подписчик кошелька убрал предмет из рюкзака — убрать его продаже уже нечего.
        var shop = new Shop(Rules, Prices);
        var item = new ItemInstance(Sword, 2, Rarity.Uncommon, []);
        var backpack = new Backpack();
        backpack.TryAdd(item);
        var wallet = new Wallet(5);
        wallet.Changed += _ => backpack.Remove(item);

        Assert.Throws<InvalidOperationException>(() => shop.Sell(item, wallet, backpack));

        // Прибавка остаётся: 5 + 75.
        Assert.Equal(80, wallet.Amount);
        Assert.Empty(backpack.Items);
    }

    [Fact]
    public void Sell_GoldOverflow_Throws_NothingChanges()
    {
        ItemInstance onSale = Make(Helmet);
        var shop = new Shop(Rules, Prices, [onSale]);
        var item = new ItemInstance(Sword, 2, Rarity.Uncommon, []);
        var backpack = new Backpack();
        backpack.TryAdd(item);
        // Продажа даёт 75, а до предела int остаётся 10.
        var wallet = new Wallet(int.MaxValue - 10);
        int events = 0;
        wallet.Changed += _ => events++;
        backpack.Changed += () => events++;
        shop.StockChanged += () => events++;

        Assert.Throws<OverflowException>(() => shop.Sell(item, wallet, backpack));

        Assert.Equal(int.MaxValue - 10, wallet.Amount);
        Assert.Same(item, Assert.Single(backpack.Items));
        Assert.Equal(new[] { onSale }, shop.Stock);
        Assert.Equal(0, events);
    }

    [Fact]
    public void Constructor_RestoresStockWithoutGeneration()
    {
        ItemInstance a = Make(Sword);
        ItemInstance b = Make(Helmet);

        var shop = new Shop(Rules, Prices, [a, b]);

        Assert.Equal(new[] { a, b }, shop.Stock);
    }

    [Fact]
    public void Constructor_BadStock_Throws()
    {
        ItemInstance a = Make(Sword);

        Assert.Throws<ArgumentException>(() => new Shop(Rules, Prices, [a, a]));
        Assert.Throws<ArgumentNullException>(() => new Shop(Rules, Prices, [a, null!]));
        Assert.Throws<ArgumentException>(() =>
            new Shop(Rules, Prices, Enumerable.Range(0, 7).Select(_ => Make(Sword))));
    }

    [Fact]
    public void Stock_IsReadOnlyView()
    {
        Assert.False(Stocked().Stock is List<ItemInstance>);
    }

    [Fact]
    public void Restock_NeverNamed()
    {
        // Магазин собирает ассортимент из баз генератором: именных предметов в нём не бывает.
        for (int seed = 0; seed < 50; seed++)
            Assert.All(Stocked(seed).Stock, item => Assert.Null(item.NamedId));
    }

    [Fact]
    public void SellPrice_Named_SameFormulaAsOrdinary()
    {
        var shop = new Shop(Rules, Prices);
        ItemInstance named = new NamedItemSpec("dawn_blade", Sword, Rarity.Epic,
            [new AffixRoll("strength", StatId.Strength, ModifierKind.Flat, 5f)]).Create(3);
        var ordinary = new ItemInstance(Sword, 3, Rarity.Epic, []);

        Assert.Equal(shop.SellPrice(ordinary), shop.SellPrice(named));
        Assert.Equal(shop.BuyPrice(ordinary), shop.BuyPrice(named));
        // 100 × 4 × (1 + 0,5 × 2) = 800, продажа — четверть.
        Assert.Equal(200, shop.SellPrice(named));
    }

    // ---------- Пол редкости ступени ----------

    private static readonly Dictionary<Rarity, float> CommonOnlyFloor = new() { [Rarity.Common] = 100f, [Rarity.Epic] = 0f };

    [Fact]
    public void Restock_CommonOnlyFloor_SameStockAndRngUseAsWithout()
    {
        // Ступень 1: пол не поднимает ничего, генератор не тратится — ассортимент записанный, как без пола.
        var source = new ShopStockSource(Bases, b => Pools.GetValueOrDefault(b.Slot));
        var shop = new Shop(AnchorRules, Prices);
        var rng = new Random(AnchorSeed);
        shop.Restock(2, CommonOnlyFloor, source, rng);

        Assert.Equal(AnchorStock, shop.Stock.Select(ExactPrint));
        var plain = new Random(AnchorSeed);
        new Shop(AnchorRules, Prices).Restock(2, source, plain);
        Assert.Equal(plain.Next(), rng.Next());
    }

    [Fact]
    public void Restock_EpicFloor_AllEpic_WithEpicAffixCount()
    {
        var source = new ShopStockSource(Bases, b => Pools.GetValueOrDefault(b.Slot));
        var shop = new Shop(Rules, Prices);

        shop.Restock(3, new Dictionary<Rarity, float> { [Rarity.Epic] = 1f }, source, new Random(Seed));

        Assert.Equal(6, shop.Stock.Count);
        Assert.All(shop.Stock, item => Assert.Equal(Rarity.Epic, item.Rarity));
        Assert.All(shop.Stock, item => Assert.Equal(3, item.Level));
        Assert.All(shop.Stock, item => Assert.Equal(Math.Min(3, Pools.GetValueOrDefault(item.Base.Slot)?.Count ?? 0), item.Affixes.Count));
    }

    [Fact]
    public void Restock_WithFloor_SharesFollowProductOfCdfs()
    {
        // Веса магазина 1/0/1/0 (обычный, редкий), пол 50/50/0/0 (обычный, необычный):
        // P(≤ обычный) = 0,5 × 0,5 = 0,25; P(≤ необычный) = 0,5 × 1 = 0,5; редкий — остальное.
        var source = new ShopStockSource(Bases, b => Pools.GetValueOrDefault(b.Slot));
        var shop = new Shop(new ShopRules(4000, Rules.RarityWeights), Prices);

        shop.Restock(1, new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Uncommon] = 1f }, source, new Random(Seed));

        double Share(Rarity r) => shop.Stock.Count(i => i.Rarity == r) / (double)shop.Stock.Count;
        Assert.InRange(Share(Rarity.Common), 0.23, 0.27);
        Assert.InRange(Share(Rarity.Uncommon), 0.23, 0.27);
        Assert.InRange(Share(Rarity.Rare), 0.48, 0.52);
        Assert.Equal(0.0, Share(Rarity.Epic));
    }

    [Fact]
    public void Restock_BadFloor_Throws_StockKept()
    {
        var source = new ShopStockSource(Bases, b => Pools.GetValueOrDefault(b.Slot));
        Shop shop = Stocked();
        string[] before = shop.Stock.Select(Print).ToArray();

        Assert.Equal("rarityFloor", Assert.Throws<ArgumentOutOfRangeException>(() =>
            shop.Restock(1, new Dictionary<Rarity, float> { [Rarity.Common] = float.NaN }, source, new Random(Seed))).ParamName);
        Assert.Equal("rarityFloor", Assert.Throws<ArgumentException>(() =>
            shop.Restock(1, new Dictionary<Rarity, float>(), source, new Random(Seed))).ParamName);
        Assert.Throws<ArgumentNullException>(() => shop.Restock(1, null!, source, new Random(Seed)));
        Assert.Throws<ArgumentOutOfRangeException>(() => shop.Restock(0, CommonOnlyFloor, source, new Random(Seed)));
        Assert.Equal(before, shop.Stock.Select(Print));
    }

    // ---------- Класс героя: «чаще своё» (DESIGN.md, 6.6) ----------

    [Fact]
    public void Restock_WithHeroClass_OwnShareAmongClassed()
    {
        ItemBaseSpec[] bases = [Sword, Bow, Staff, Shield, Helmet, Amulet];
        var source = new ShopStockSource(bases, _ => []);
        var shop = new Shop(new ShopRules(10, new Dictionary<Rarity, float> { [Rarity.Common] = 1f }), Prices);
        var rng = new Random(Seed);
        int classed = 0;
        int own = 0;
        for (int i = 0; i < 300; i++)
        {
            shop.Restock(1, CommonOnlyFloor, source, rng, HeroClass.Archer, 0.7f);
            foreach (ItemInstance item in shop.Stock.Where(item => item.HeroClass != HeroClass.None))
            {
                classed++;
                if (item.HeroClass == HeroClass.Archer)
                    own++;
            }
        }

        Assert.InRange(own / (double)classed, 0.66, 0.74);
    }

    [Fact]
    public void Restock_WithoutHeroClass_SameStockAsBefore()
    {
        var source = new ShopStockSource(Bases, b => Pools.GetValueOrDefault(b.Slot));
        var plain = new Shop(Rules, Prices);
        var byClass = new Shop(Rules, Prices);

        plain.Restock(1, CommonOnlyFloor, source, new Random(Seed));
        byClass.Restock(1, CommonOnlyFloor, source, new Random(Seed), HeroClass.None, 0.7f);

        Assert.Equal(plain.Stock.Select(Print), byClass.Stock.Select(Print));
        Assert.Throws<ArgumentOutOfRangeException>(() => byClass.Restock(1, CommonOnlyFloor, source, new Random(Seed), (HeroClass)9, 0.7f));
        Assert.Throws<ArgumentOutOfRangeException>(() => byClass.Restock(1, CommonOnlyFloor, source, new Random(Seed), HeroClass.Mage, -0.1f));
    }
}
