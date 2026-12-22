using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class LootTableSpecTests
{
    private static readonly Dictionary<BuffKind, float> Buffs = new() { [BuffKind.DoubleDamage] = 1f, [BuffKind.Speed] = 1f };
    private static readonly Dictionary<Rarity, float> Rarities = new() { [Rarity.Common] = 3f, [Rarity.Rare] = 1f };

    private static LootTableSpec Make(
        int goldMin = 1,
        int goldMax = 5,
        float health = 0.1f,
        float mana = 0.1f,
        float buff = 0.1f,
        IReadOnlyDictionary<BuffKind, float>? buffWeights = null,
        float item = 0.1f,
        IReadOnlyDictionary<Rarity, float>? rarityWeights = null) =>
        new(goldMin, goldMax, health, mana, buff, buffWeights ?? Buffs, item, rarityWeights ?? Rarities);

    [Fact]
    public void Constructor_KeepsValues()
    {
        LootTableSpec spec = Make(goldMin: 2, goldMax: 7, health: 0.2f, mana: 0.3f, buff: 0.4f, item: 0.5f);

        Assert.Equal(2, spec.GoldMin);
        Assert.Equal(7, spec.GoldMax);
        Assert.Equal(0.2f, spec.HealthPotionChance);
        Assert.Equal(0.3f, spec.ManaPotionChance);
        Assert.Equal(0.4f, spec.BuffChance);
        Assert.Equal(0.5f, spec.ItemChance);
        Assert.Equal(1f, spec.BuffWeights[BuffKind.Speed]);
        Assert.Equal(3f, spec.ItemRarityWeights[Rarity.Common]);
        Assert.False(spec.BuffWeights is Dictionary<BuffKind, float>);
        Assert.False(spec.ItemRarityWeights is Dictionary<Rarity, float>);
    }

    [Fact]
    public void Constructor_CopiesWeights()
    {
        var weights = new Dictionary<Rarity, float> { [Rarity.Common] = 1f };
        LootTableSpec spec = Make(rarityWeights: weights);

        weights[Rarity.Epic] = 5f;

        Assert.False(spec.ItemRarityWeights.ContainsKey(Rarity.Epic));
    }

    [Fact]
    public void Constructor_GoldMinEqualsMax_Allowed()
    {
        LootTableSpec spec = Make(goldMin: 0, goldMax: 0);

        Assert.Equal(0, spec.GoldMax);
    }

    [Fact]
    public void Constructor_BadGold_Throws()
    {
        var negative = Assert.Throws<ArgumentOutOfRangeException>(() => Make(goldMin: -1, goldMax: 5));
        Assert.Equal("goldMin", negative.ParamName);

        var reversed = Assert.Throws<ArgumentException>(() => Make(goldMin: 6, goldMax: 5));
        Assert.Equal("goldMin", reversed.ParamName);
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Constructor_BadChance_Throws(float bad)
    {
        Assert.Equal("healthPotionChance", Assert.Throws<ArgumentOutOfRangeException>(() => Make(health: bad)).ParamName);
        Assert.Equal("manaPotionChance", Assert.Throws<ArgumentOutOfRangeException>(() => Make(mana: bad)).ParamName);
        Assert.Equal("buffChance", Assert.Throws<ArgumentOutOfRangeException>(() => Make(buff: bad)).ParamName);
        Assert.Equal("itemChance", Assert.Throws<ArgumentOutOfRangeException>(() => Make(item: bad)).ParamName);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Constructor_BadWeight_Throws(float bad)
    {
        var buff = Assert.Throws<ArgumentOutOfRangeException>(
            () => Make(buffWeights: new Dictionary<BuffKind, float> { [BuffKind.Speed] = bad }));
        Assert.Equal("buffWeights", buff.ParamName);

        var rarity = Assert.Throws<ArgumentOutOfRangeException>(
            () => Make(rarityWeights: new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Epic] = bad }));
        Assert.Equal("itemRarityWeights", rarity.ParamName);
    }

    [Fact]
    public void Constructor_KeyOutsideEnum_Throws()
    {
        var buff = Assert.Throws<ArgumentOutOfRangeException>(
            () => Make(buffWeights: new Dictionary<BuffKind, float> { [(BuffKind)99] = 1f }));
        Assert.Equal("buffWeights", buff.ParamName);

        var rarity = Assert.Throws<ArgumentOutOfRangeException>(
            () => Make(rarityWeights: new Dictionary<Rarity, float> { [(Rarity)0] = 1f }));
        Assert.Equal("itemRarityWeights", rarity.ParamName);
    }

    [Fact]
    public void Constructor_AllWeightsZero_WithChance_Throws()
    {
        var buff = Assert.Throws<ArgumentException>(
            () => Make(buff: 0.5f, buffWeights: new Dictionary<BuffKind, float> { [BuffKind.Speed] = 0f }));
        Assert.Equal("buffWeights", buff.ParamName);

        var rarity = Assert.Throws<ArgumentException>(() => Make(item: 0.5f, rarityWeights: new Dictionary<Rarity, float>()));
        Assert.Equal("itemRarityWeights", rarity.ParamName);
    }

    [Fact]
    public void Constructor_AllWeightsZero_WithZeroChance_Allowed()
    {
        LootTableSpec spec = Make(
            buff: 0f, buffWeights: new Dictionary<BuffKind, float>(),
            item: 0f, rarityWeights: new Dictionary<Rarity, float> { [Rarity.Common] = 0f });

        Assert.Empty(spec.BuffWeights);
        Assert.Equal(0f, spec.ItemRarityWeights[Rarity.Common]);
    }

    [Fact]
    public void Constructor_NullWeights_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new LootTableSpec(0, 1, 0f, 0f, 0f, null!, 0f, Rarities));
        Assert.Throws<ArgumentNullException>(() => new LootTableSpec(0, 1, 0f, 0f, 0f, Buffs, 0f, null!));
    }

    [Fact]
    public void NamedChance_ZeroByDefault_KeptByOverload()
    {
        Assert.Equal(0f, Make().NamedChance);

        var spec = new LootTableSpec(1, 5, 0.1f, 0.1f, 0.1f, Buffs, 0.1f, Rarities, namedChance: 0.25f);
        Assert.Equal(0.25f, spec.NamedChance);
        Assert.Equal(0.1f, spec.ItemChance);
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void NamedChance_OutOfRange_Throws(float bad)
    {
        Assert.Equal("namedChance", Assert.Throws<ArgumentOutOfRangeException>(
            () => new LootTableSpec(1, 5, 0.1f, 0.1f, 0.1f, Buffs, 0.1f, Rarities, bad)).ParamName);
    }
}
