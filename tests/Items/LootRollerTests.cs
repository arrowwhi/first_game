using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class LootRollerTests
{
    private const int Seed = 4242;
    private const int ManyRolls = 20000;

    private static readonly Dictionary<BuffKind, float> EvenBuffs = new() { [BuffKind.DoubleDamage] = 1f, [BuffKind.Speed] = 1f };
    private static readonly Dictionary<Rarity, float> CommonOnly = new() { [Rarity.Common] = 1f };

    private static LootTableSpec Table(
        int goldMin = 0,
        int goldMax = 10,
        float health = 0.5f,
        float mana = 0.5f,
        float buff = 0.5f,
        IReadOnlyDictionary<BuffKind, float>? buffWeights = null,
        float item = 0.5f,
        IReadOnlyDictionary<Rarity, float>? rarityWeights = null) =>
        new(goldMin, goldMax, health, mana, buff, buffWeights ?? EvenBuffs, item, rarityWeights ?? CommonOnly);

    private static List<LootDrop> RollMany(LootTableSpec table, int count, int seed = Seed)
    {
        var rng = new Random(seed);
        return Enumerable.Range(0, count).Select(_ => LootRoller.Roll(table, rng)).ToList();
    }

    [Fact]
    public void Roll_SameSeed_SameResults()
    {
        LootTableSpec table = Table(rarityWeights: new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Epic] = 1f });

        Assert.Equal(RollMany(table, 200), RollMany(table, 200));
    }

    [Fact]
    public void Roll_DifferentSeed_DifferentResults()
    {
        LootTableSpec table = Table();

        Assert.NotEqual(RollMany(table, 200, seed: 1), RollMany(table, 200, seed: 2));
    }

    [Fact]
    public void Roll_ChanceZero_NeverDrops()
    {
        LootTableSpec table = Table(health: 0f, mana: 0f, buff: 0f, item: 0f);

        foreach (LootDrop drop in RollMany(table, 2000))
        {
            Assert.False(drop.HealthPotion);
            Assert.False(drop.ManaPotion);
            Assert.Null(drop.Buff);
            Assert.False(drop.HasItem);
        }
    }

    [Fact]
    public void Roll_ChanceOne_AlwaysDrops()
    {
        LootTableSpec table = Table(health: 1f, mana: 1f, buff: 1f, item: 1f);

        foreach (LootDrop drop in RollMany(table, 2000))
        {
            Assert.True(drop.HealthPotion);
            Assert.True(drop.ManaPotion);
            Assert.NotNull(drop.Buff);
            Assert.True(drop.HasItem);
        }
    }

    [Fact]
    public void Roll_Gold_WithinRange_BothEndsReachable()
    {
        List<int> gold = RollMany(Table(goldMin: 3, goldMax: 7), 2000).Select(d => d.Gold).ToList();

        Assert.All(gold, g => Assert.InRange(g, 3, 7));
        Assert.Equal(new[] { 3, 4, 5, 6, 7 }, gold.Distinct().Order());
    }

    [Fact]
    public void Roll_GoldMinEqualsMax_Fixed()
    {
        Assert.All(RollMany(Table(goldMin: 4, goldMax: 4), 100), d => Assert.Equal(4, d.Gold));
    }

    [Fact]
    public void Roll_GoldMaxIntMax_NoOverflow()
    {
        Assert.All(RollMany(Table(goldMin: int.MaxValue - 1, goldMax: int.MaxValue), 100),
            d => Assert.InRange(d.Gold, int.MaxValue - 1, int.MaxValue));
    }

    [Fact]
    public void Roll_Shares_MatchChances()
    {
        LootTableSpec table = Table(health: 0.25f, mana: 0.1f, buff: 0.4f, item: 0.05f);
        List<LootDrop> drops = RollMany(table, ManyRolls);

        Assert.InRange(Share(drops, d => d.HealthPotion), 0.23, 0.27);
        Assert.InRange(Share(drops, d => d.ManaPotion), 0.09, 0.11);
        Assert.InRange(Share(drops, d => d.Buff is not null), 0.38, 0.42);
        Assert.InRange(Share(drops, d => d.HasItem), 0.04, 0.06);
    }

    [Fact]
    public void Roll_BuffKinds_FollowWeights()
    {
        LootTableSpec table = Table(buff: 1f, buffWeights: new Dictionary<BuffKind, float> { [BuffKind.DoubleDamage] = 3f, [BuffKind.Speed] = 1f });
        List<LootDrop> drops = RollMany(table, ManyRolls);

        Assert.InRange(Share(drops, d => d.Buff == BuffKind.DoubleDamage), 0.73, 0.77);
        Assert.InRange(Share(drops, d => d.Buff == BuffKind.Speed), 0.23, 0.27);
    }

    [Fact]
    public void Roll_BuffWithZeroWeight_NeverDrops()
    {
        LootTableSpec table = Table(buff: 1f, buffWeights: new Dictionary<BuffKind, float> { [BuffKind.DoubleDamage] = 0f, [BuffKind.Speed] = 1f });

        Assert.All(RollMany(table, 1000), d => Assert.Equal(BuffKind.Speed, d.Buff));
    }

    [Fact]
    public void Roll_ItemRarities_FollowWeights()
    {
        var weights = new Dictionary<Rarity, float> { [Rarity.Common] = 70f, [Rarity.Uncommon] = 20f, [Rarity.Rare] = 8f, [Rarity.Epic] = 2f };
        List<LootDrop> drops = RollMany(Table(item: 1f, rarityWeights: weights), ManyRolls);

        Assert.InRange(Share(drops, d => d.ItemRarity == Rarity.Common), 0.68, 0.72);
        Assert.InRange(Share(drops, d => d.ItemRarity == Rarity.Uncommon), 0.18, 0.22);
        Assert.InRange(Share(drops, d => d.ItemRarity == Rarity.Rare), 0.07, 0.09);
        Assert.InRange(Share(drops, d => d.ItemRarity == Rarity.Epic), 0.015, 0.025);
    }

    [Fact]
    public void Roll_ItemRarity_SameAsRollRarityOnSameStream()
    {
        // Порядок бросков: золото, два зелья, шанс усиления, шанс предмета, редкость.
        // При шансах 1 и без усилений редкость — шестой вызов генератора, как здесь вручную.
        var weights = new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Rare] = 1f, [Rarity.Epic] = 1f };
        LootTableSpec table = Table(health: 1f, mana: 1f, buff: 0f, item: 1f, rarityWeights: weights);

        var expected = new Random(Seed);
        expected.NextInt64(0, 11);
        expected.NextDouble();
        expected.NextDouble();
        expected.NextDouble();
        expected.NextDouble();
        Rarity rarity = ItemGenerator.RollRarity(weights, expected);

        Assert.Equal(rarity, LootRoller.Roll(table, new Random(Seed)).ItemRarity);
    }

    [Fact]
    public void Roll_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => LootRoller.Roll(null!, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => LootRoller.Roll(Table(), null!));
    }

    [Fact]
    public void PickBase_EveryBaseEqually()
    {
        ItemBaseSpec[] bases = [TestItems.Sword, TestItems.Helmet, TestItems.Boots, TestItems.Amulet];
        var rng = new Random(Seed);
        var counts = bases.ToDictionary(b => b.Id, _ => 0);
        for (int i = 0; i < ManyRolls; i++)
            counts[LootRoller.PickBase(bases, rng).Id]++;

        Assert.All(counts.Values, c => Assert.InRange(c / (double)ManyRolls, 0.23, 0.27));
    }

    [Fact]
    public void PickBase_SameSeed_SameResults()
    {
        ItemBaseSpec[] bases = [TestItems.Sword, TestItems.Staff, TestItems.Chest];
        var a = new Random(Seed);
        var b = new Random(Seed);

        for (int i = 0; i < 100; i++)
            Assert.Same(LootRoller.PickBase(bases, a), LootRoller.PickBase(bases, b));
    }

    [Fact]
    public void PickBase_BadArguments_Throw()
    {
        Assert.Equal("bases", Assert.Throws<ArgumentException>(() => LootRoller.PickBase([], new Random(Seed))).ParamName);
        Assert.Throws<ArgumentNullException>(() => LootRoller.PickBase(null!, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => LootRoller.PickBase([TestItems.Sword, null!], new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => LootRoller.PickBase([TestItems.Sword], null!));
    }

    private static double Share(List<LootDrop> drops, Func<LootDrop, bool> predicate) =>
        drops.Count(predicate) / (double)drops.Count;

    // ---------- Именные ----------

    private static LootTableSpec NamedTable(float named, float item = 0.5f) =>
        new(0, 10, 0.5f, 0.5f, 0.5f, EvenBuffs, item, CommonOnly, named);

    [Fact]
    public void Roll_TableWithoutNamed_SameAsBeforeNamedItems()
    {
        // Отпечаток 200 бросков и следующего числа генератора, снятый на коде до появления именных (main 2bd8bf0).
        // Таблица без именных (шанс 0) не тратит генератор на именной: и добыча, и всё после неё при том же зерне прежние.
        LootTableSpec table = Table(rarityWeights: new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Epic] = 1f });
        var rng = new Random(Seed);
        List<LootDrop> drops = Enumerable.Range(0, 200).Select(_ => LootRoller.Roll(table, rng)).ToList();

        Assert.Equal(1032, drops.Sum(d => d.Gold));
        Assert.Equal(104, drops.Count(d => d.HealthPotion));
        Assert.Equal(89, drops.Count(d => d.ManaPotion));
        Assert.Equal(48, drops.Count(d => d.Buff == BuffKind.Speed));
        Assert.Equal(96, drops.Count(d => d.HasItem));
        Assert.Equal(51, drops.Count(d => d.ItemRarity == Rarity.Epic));
        Assert.Equal(1797058291, rng.Next());
        Assert.All(drops, d => Assert.False(d.Named));
    }

    [Fact]
    public void Roll_NamedChanceZero_NeverNamed_SameStreamAsOldConstructor()
    {
        List<LootDrop> withZero = RollMany(NamedTable(named: 0f), ManyRolls);

        Assert.All(withZero, d => Assert.False(d.Named));
        Assert.Equal(RollMany(Table(), ManyRolls), withZero);
    }

    [Fact]
    public void Roll_NamedChanceOne_AlwaysNamed_EvenWithoutItem()
    {
        Assert.All(RollMany(NamedTable(named: 1f), 2000), d => Assert.True(d.Named));
        // Именной бросается отдельно от обычного предмета: и при шансе предмета 0.
        Assert.All(RollMany(NamedTable(named: 1f, item: 0f), 2000), d =>
        {
            Assert.True(d.Named);
            Assert.False(d.HasItem);
        });
    }

    [Fact]
    public void Roll_NamedRolledLast_EarlierResultsUnchanged()
    {
        // Один бросок с каждым зерном: всё, кроме признака именного, совпадает с таблицей без именных.
        LootTableSpec withNamed = NamedTable(named: 0.5f);
        LootTableSpec without = NamedTable(named: 0f);
        for (int seed = 0; seed < 1000; seed++)
        {
            LootDrop a = LootRoller.Roll(withNamed, new Random(seed));
            LootDrop b = LootRoller.Roll(without, new Random(seed));
            Assert.Equal(b, new LootDrop(a.Gold, a.HealthPotion, a.ManaPotion, a.Buff, a.ItemRarity));
        }
    }

    [Fact]
    public void Roll_NamedShare_MatchesChance()
    {
        Assert.InRange(Share(RollMany(NamedTable(named: 0.1f), ManyRolls), d => d.Named), 0.09, 0.11);
    }

    [Fact]
    public void PickNamed_EveryItemEqually_SameSeedSameResult()
    {
        NamedItemSpec[] named =
        [
            new("a", TestItems.Sword, Rarity.Epic, []),
            new("b", TestItems.Bow, Rarity.Epic, []),
            new("c", TestItems.Amulet, Rarity.Rare, []),
            new("d", TestItems.Boots, Rarity.Epic, []),
        ];
        var rng = new Random(Seed);
        var counts = named.ToDictionary(n => n.Id, _ => 0);
        for (int i = 0; i < ManyRolls; i++)
            counts[LootRoller.PickNamed(named, rng).Id]++;

        Assert.All(counts.Values, c => Assert.InRange(c / (double)ManyRolls, 0.23, 0.27));

        var a = new Random(Seed);
        var b = new Random(Seed);
        for (int i = 0; i < 100; i++)
            Assert.Same(LootRoller.PickNamed(named, a), LootRoller.PickNamed(named, b));
    }

    [Fact]
    public void PickNamed_BadArguments_Throw()
    {
        var one = new NamedItemSpec("a", TestItems.Sword, Rarity.Epic, []);
        Assert.Equal("named", Assert.Throws<ArgumentException>(() => LootRoller.PickNamed([], new Random(Seed))).ParamName);
        Assert.Throws<ArgumentNullException>(() => LootRoller.PickNamed(null!, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => LootRoller.PickNamed([one, null!], new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => LootRoller.PickNamed([one], null!));
    }
}
