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
}
