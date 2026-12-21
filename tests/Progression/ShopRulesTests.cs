using Game.Core.Items;
using Game.Core.Progression;

namespace Game.Core.Tests.Progression;

public class ShopRulesTests
{
    [Fact]
    public void Constructor_KeepsSizeAndWeights()
    {
        var rules = new ShopRules(6, new Dictionary<Rarity, float> { [Rarity.Common] = 3f, [Rarity.Rare] = 1f });

        Assert.Equal(6, rules.StockSize);
        Assert.Equal(3f, rules.RarityWeights[Rarity.Common]);
        Assert.False(rules.RarityWeights.ContainsKey(Rarity.Epic));
        Assert.False(rules.RarityWeights is Dictionary<Rarity, float>);
    }

    [Fact]
    public void Constructor_BadValues_Throw()
    {
        var weights = new Dictionary<Rarity, float> { [Rarity.Common] = 1f };

        Assert.Throws<ArgumentOutOfRangeException>(() => new ShopRules(0, weights));
        Assert.Throws<ArgumentNullException>(() => new ShopRules(6, null!));
        Assert.Throws<ArgumentException>(() => new ShopRules(6, new Dictionary<Rarity, float> { [Rarity.Common] = 0f }));
        Assert.Throws<ArgumentException>(() => new ShopRules(6, new Dictionary<Rarity, float>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShopRules(6, new Dictionary<Rarity, float> { [Rarity.Common] = -1f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShopRules(6, new Dictionary<Rarity, float> { [(Rarity)99] = 1f }));
    }
}
