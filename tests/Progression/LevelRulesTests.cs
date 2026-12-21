using Game.Core.Progression;
using Game.Core.Stats;

namespace Game.Core.Tests.Progression;

public class LevelRulesTests
{
    [Fact]
    public void CostToNext_GrowsLinearly()
    {
        var rules = new LevelRules(baseCost: 100, costPerLevel: 50, pointsPerLevel: 3);

        Assert.Equal(100, rules.CostToNext(1));
        Assert.Equal(150, rules.CostToNext(2));
        Assert.Equal(550, rules.CostToNext(10));
    }

    [Fact]
    public void CostToNext_LevelBelowOne_Throws()
    {
        var rules = new LevelRules(100, 50, 3);

        Assert.Throws<ArgumentOutOfRangeException>(() => rules.CostToNext(0));
    }

    [Fact]
    public void CostToNext_Overflow_Throws()
    {
        var rules = new LevelRules(1, int.MaxValue, 3);

        Assert.Throws<OverflowException>(() => rules.CostToNext(3));
    }

    [Fact]
    public void StartingPrimary_MissingIsZero()
    {
        var rules = new LevelRules(100, 50, 3, new Dictionary<StatId, float> { [StatId.Strength] = 5f });

        Assert.Equal(5f, rules.StartingPrimary(StatId.Strength));
        Assert.Equal(0f, rules.StartingPrimary(StatId.Agility));
        Assert.Throws<ArgumentException>(() => rules.StartingPrimary(StatId.MaxHealth));
    }

    [Fact]
    public void StartingPrimaries_CopiedOnCreate()
    {
        var start = new Dictionary<StatId, float> { [StatId.Strength] = 5f };
        var rules = new LevelRules(100, 50, 3, start);

        start[StatId.Strength] = 99f;

        Assert.Equal(5f, rules.StartingPrimary(StatId.Strength));
    }

    [Fact]
    public void Constructor_BadNumbers_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelRules(0, 50, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelRules(100, -1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelRules(100, 50, -1));
        Assert.Throws<ArgumentException>(() =>
            new LevelRules(100, 50, 3, new Dictionary<StatId, float> { [StatId.MaxHealth] = 5f }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new LevelRules(100, 50, 3, new Dictionary<StatId, float> { [StatId.Strength] = float.NaN }));
    }
}
