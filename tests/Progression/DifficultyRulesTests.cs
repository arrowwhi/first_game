using Game.Core.Items;
using Game.Core.Progression;

namespace Game.Core.Tests.Progression;

public class DifficultyRulesTests
{
    private static TierSpec Tier(float multiplier) =>
        new(multiplier, multiplier, new Dictionary<Rarity, float> { [Rarity.Common] = 1f });

    [Fact]
    public void Tier_ByNumberFromOne()
    {
        TierSpec first = Tier(1f);
        TierSpec second = Tier(2f);
        var rules = new DifficultyRules([first, second]);

        Assert.Equal(2, rules.MaxTier);
        Assert.Same(first, rules.Tier(1));
        Assert.Same(second, rules.Tier(2));
    }

    [Fact]
    public void Tier_OutsideList_Throws()
    {
        var rules = new DifficultyRules([Tier(1f), Tier(2f)]);

        Assert.Throws<ArgumentOutOfRangeException>(() => rules.Tier(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.Tier(3));
    }

    [Fact]
    public void ItemLevelForTier_EqualsTier()
    {
        var rules = new DifficultyRules([Tier(1f), Tier(2f), Tier(3f)]);

        Assert.Equal(1, rules.ItemLevelForTier(1));
        Assert.Equal(3, rules.ItemLevelForTier(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.ItemLevelForTier(4));
    }

    [Fact]
    public void Constructor_BadList_Throws()
    {
        Assert.Throws<ArgumentException>(() => new DifficultyRules([]));
        Assert.Throws<ArgumentNullException>(() => new DifficultyRules([Tier(1f), null!]));
    }

    [Fact]
    public void Constructor_CopiesList()
    {
        var list = new List<TierSpec> { Tier(1f) };
        var rules = new DifficultyRules(list);

        list.Add(Tier(2f));

        Assert.Equal(1, rules.MaxTier);
    }
}
