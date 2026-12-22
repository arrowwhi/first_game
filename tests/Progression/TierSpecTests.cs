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

    [Fact]
    public void GoldMultiplier_DefaultOne_NewConstructorKeepsIt()
    {
        Assert.Equal(1f, new TierSpec(1f, 1f, Weights).GoldMultiplier);
        Assert.Equal(1f, new TierSpec(1f, 1f, Weights, 2f).GoldMultiplier);

        var spec = new TierSpec(1.4f, 1.5f, Weights, 1.5f, 1.4f);
        Assert.Equal(1.4f, spec.GoldMultiplier);
        Assert.Equal(1.5f, spec.ExperienceMultiplier);
        Assert.Equal(1.4f, spec.EnemyHealthMultiplier);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Constructor_BadGoldMultiplier_Throws(float bad)
    {
        Assert.Equal("goldMultiplier", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TierSpec(1f, 1f, Weights, 1f, bad)).ParamName);
    }

    [Theory]
    [InlineData(1f, 2, 2)]
    [InlineData(1.4f, 1, 1)] // 1,4
    [InlineData(1.4f, 2, 3)] // 2,8
    [InlineData(1.4f, 3, 4)] // 4,2
    [InlineData(2.7f, 15, 41)] // 40,5 — половина округляется вверх
    [InlineData(3.4f, 50, 170)]
    [InlineData(0.3f, 1, 1)] // 0,3 — выпавшее золото не меньше 1
    [InlineData(0.5f, 3, 2)] // 1,5
    [InlineData(2f, 0, 0)]
    [InlineData(2f, -5, 0)]
    public void ScaleGold_MultipliesAndRounds(float multiplier, int gold, int expected)
    {
        var spec = new TierSpec(1f, 1f, Weights, 1f, multiplier);

        Assert.Equal(expected, spec.ScaleGold(gold));
    }

    [Fact]
    public void ScaleGold_Huge_ClampsToIntMax()
    {
        var spec = new TierSpec(1f, 1f, Weights, 1f, 3f);

        Assert.Equal(int.MaxValue, spec.ScaleGold(int.MaxValue));
    }
}
