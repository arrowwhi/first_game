using Game.Core.Items;
using Game.Core.Progression;

namespace Game.Core.Tests.Progression;

public class TierSpecTests
{
    private static readonly Dictionary<Rarity, float> Weights = new() { [Rarity.Common] = 1f };

    [Fact]
    public void Constructor_KeepsValues()
    {
        var spec = new TierSpec(1.5f, 1.25f, new Dictionary<Rarity, float> { [Rarity.Common] = 2f, [Rarity.Rare] = 1f });

        Assert.Equal(1.5f, spec.EnemyHealthMultiplier);
        Assert.Equal(1.25f, spec.EnemyDamageMultiplier);
        Assert.Equal(2f, spec.LootRarityWeights[Rarity.Common]);
        Assert.False(spec.LootRarityWeights is Dictionary<Rarity, float>);
    }

    [Fact]
    public void Constructor_BadValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TierSpec(0f, 1f, Weights));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TierSpec(1f, -1f, Weights));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TierSpec(float.PositiveInfinity, 1f, Weights));
        Assert.Throws<ArgumentException>(() => new TierSpec(1f, 1f, new Dictionary<Rarity, float>()));
    }
}
