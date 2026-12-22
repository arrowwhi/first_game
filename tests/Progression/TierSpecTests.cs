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
        Assert.Equal(1f, spec.ExperienceMultiplier);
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
        Assert.Throws<ArgumentOutOfRangeException>(() => new TierSpec(1f, 1f, Weights, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TierSpec(1f, 1f, Weights, float.NaN));
    }

    [Fact]
    public void Constructor_KeepsExperienceMultiplier()
    {
        var spec = new TierSpec(1f, 1f, Weights, 2.5f);

        Assert.Equal(2.5f, spec.ExperienceMultiplier);
    }

    [Theory]
    [InlineData(1f, 10, 10)]
    [InlineData(1.5f, 10, 15)]
    [InlineData(1.5f, 15, 23)] // 22,5 — половина округляется вверх
    [InlineData(2.5f, 200, 500)]
    [InlineData(1.1f, 10, 11)]
    [InlineData(2f, 0, 0)]
    [InlineData(2f, -5, 0)]
    public void ScaleExperience_MultipliesAndRounds(float multiplier, int experience, int expected)
    {
        var spec = new TierSpec(1f, 1f, Weights, multiplier);

        Assert.Equal(expected, spec.ScaleExperience(experience));
    }

    [Fact]
    public void ScaleExperience_Huge_ClampsToIntMax()
    {
        var spec = new TierSpec(1f, 1f, Weights, 3f);

        Assert.Equal(int.MaxValue, spec.ScaleExperience(int.MaxValue));
    }
}
