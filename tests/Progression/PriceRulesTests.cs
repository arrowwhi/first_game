using Game.Core.Items;
using Game.Core.Progression;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Progression;

public class PriceRulesTests
{
    private static readonly Dictionary<Rarity, float> Multipliers = new()
    {
        [Rarity.Common] = 1f,
        [Rarity.Uncommon] = 1.5f,
        [Rarity.Rare] = 2.5f,
        [Rarity.Epic] = 4f,
    };

    private static readonly PriceRules Rules = new(basePrice: 100, levelGrowth: 0.5f, Multipliers, sellFraction: 0.25f);

    [Theory]
    [InlineData(1, Rarity.Common, 100)]
    [InlineData(1, Rarity.Epic, 400)]
    [InlineData(2, Rarity.Uncommon, 225)]
    [InlineData(3, Rarity.Rare, 500)]
    public void BuyPrice_ByLevelAndRarity(int level, Rarity rarity, int expected)
    {
        Assert.Equal(expected, Rules.BuyPrice(level, rarity));
    }

    [Fact]
    public void BuyPrice_Item_UsesItsLevelAndRarity()
    {
        var item = new ItemInstance(Sword, 3, Rarity.Rare, []);

        Assert.Equal(500, Rules.BuyPrice(item));
    }

    [Fact]
    public void BuyPrice_DoesNotDependOnBase()
    {
        Assert.Equal(
            Rules.BuyPrice(new ItemInstance(Sword, 2, Rarity.Uncommon, [])),
            Rules.BuyPrice(new ItemInstance(Amulet, 2, Rarity.Uncommon, [])));
    }

    [Fact]
    public void BuyPrice_HalfRoundsAwayFromZero()
    {
        var rules = new PriceRules(10, 0f, new Dictionary<Rarity, float>(Multipliers) { [Rarity.Uncommon] = 1.25f }, 0.25f);

        // 10 × 1,25 = 12,5 → 13.
        Assert.Equal(13, rules.BuyPrice(1, Rarity.Uncommon));
    }

    [Fact]
    public void SellPrice_QuarterRoundedDown()
    {
        // Покупка 225, четверть — 56,25 → 56.
        var item = new ItemInstance(Sword, 2, Rarity.Uncommon, []);

        Assert.Equal(56, Rules.SellPrice(item));
        Assert.Equal(25, Rules.SellPrice(new ItemInstance(Sword, 1, Rarity.Common, [])));
    }

    [Fact]
    public void SellPrice_DecimalFraction_NoFloatError()
    {
        // 0,7f в двоичном виде чуть меньше 0,7; цена 100 должна дать ровно 70, а не 69.
        var rules = new PriceRules(100, 0f, Multipliers, 0.7f);

        Assert.Equal(70, rules.SellPrice(new ItemInstance(Sword, 1, Rarity.Common, [])));
    }

    // Черновые числа из data/progression/price_rules.tres: база 100, рост 0,25 за уровень,
    // множители 1 / 2 / 4 / 8, продажа за четверть с округлением вниз.
    [Theory]
    [InlineData(1, Rarity.Common, 100, 25)]
    [InlineData(1, Rarity.Uncommon, 200, 50)]
    [InlineData(1, Rarity.Rare, 400, 100)]
    [InlineData(1, Rarity.Epic, 800, 200)]
    [InlineData(2, Rarity.Common, 125, 31)]
    [InlineData(2, Rarity.Uncommon, 250, 62)]
    [InlineData(3, Rarity.Common, 150, 37)]
    [InlineData(3, Rarity.Epic, 1200, 300)]
    [InlineData(4, Rarity.Rare, 700, 175)]
    public void DraftNumbers_BuyAndSell(int level, Rarity rarity, int buy, int sell)
    {
        var rules = new PriceRules(100, 0.25f, new Dictionary<Rarity, float>
        {
            [Rarity.Common] = 1f,
            [Rarity.Uncommon] = 2f,
            [Rarity.Rare] = 4f,
            [Rarity.Epic] = 8f,
        }, 0.25f);
        var item = new ItemInstance(Helmet, level, rarity, []);

        Assert.Equal(buy, rules.BuyPrice(item));
        Assert.Equal(sell, rules.SellPrice(item));
    }

    [Fact]
    public void BuyPrice_LevelBelowOne_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Rules.BuyPrice(0, Rarity.Common));
        Assert.Throws<ArgumentOutOfRangeException>(() => Rules.BuyPrice(1, (Rarity)99));
    }

    [Fact]
    public void BuyPrice_Overflow_Throws()
    {
        var rules = new PriceRules(int.MaxValue, 0f, new Dictionary<Rarity, float>(Multipliers) { [Rarity.Epic] = 2f }, 0.25f);

        Assert.Throws<OverflowException>(() => rules.BuyPrice(1, Rarity.Epic));
    }

    [Fact]
    public void Constructor_MissingRarity_Throws()
    {
        var missing = new Dictionary<Rarity, float>(Multipliers);
        missing.Remove(Rarity.Epic);

        var ex = Assert.Throws<ArgumentException>(() => new PriceRules(100, 0.5f, missing, 0.25f));
        Assert.Equal("rarityMultipliers", ex.ParamName);
    }

    [Fact]
    public void Constructor_BadNumbers_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceRules(-1, 0.5f, Multipliers, 0.25f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceRules(100, -0.1f, Multipliers, 0.25f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceRules(100, float.NaN, Multipliers, 0.25f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceRules(100, 0.5f, Multipliers, 1.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PriceRules(100, 0.5f, Multipliers, -0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PriceRules(100, 0.5f, new Dictionary<Rarity, float>(Multipliers) { [Rarity.Rare] = -1f }, 0.25f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PriceRules(100, 0.5f, new Dictionary<Rarity, float>(Multipliers) { [(Rarity)99] = 1f }, 0.25f));
    }

    [Fact]
    public void Constructor_CopiesMultipliers()
    {
        var multipliers = new Dictionary<Rarity, float>(Multipliers);
        var rules = new PriceRules(100, 0f, multipliers, 0.25f);

        multipliers[Rarity.Common] = 10f;

        Assert.Equal(100, rules.BuyPrice(1, Rarity.Common));
    }
}
