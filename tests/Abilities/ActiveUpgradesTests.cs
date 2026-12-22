using Game.Core.Abilities;

namespace Game.Core.Tests.Abilities;

public class ActiveUpgradesTests
{
    [Fact]
    public void Empty_FactorIsOne_ApplyReturnsBase()
    {
        var bag = new ActiveUpgrades();

        foreach (ActiveParam param in Enum.GetValues<ActiveParam>())
        {
            Assert.Equal(0f, bag.Sum(param));
            Assert.Equal(1f, bag.Factor(param));
            Assert.Equal(40f, bag.Apply(param, 40f));
        }
    }

    [Fact]
    public void Add_SumsPercents_PerParam()
    {
        var bag = new ActiveUpgrades();
        object a = new();
        object b = new();

        bag.Add(ActiveParam.Power, 0.15f, a);
        bag.Add(ActiveParam.Power, 0.15f, a);
        bag.Add(ActiveParam.Power, 0.15f, b);
        bag.Add(ActiveParam.Cooldown, -0.1f, b);

        Assert.Equal(0.45f, bag.Sum(ActiveParam.Power), 5);
        Assert.Equal(1.45f, bag.Factor(ActiveParam.Power), 5);
        Assert.Equal(58f, bag.Apply(ActiveParam.Power, 40f), 4);
        Assert.Equal(3.6f, bag.Apply(ActiveParam.Cooldown, 4f), 4);
        Assert.Equal(1f, bag.Factor(ActiveParam.Area));
    }

    [Fact]
    public void RemoveBySource_RemovesOnlyThatSource()
    {
        var bag = new ActiveUpgrades();
        object a = new();
        object b = new();
        bag.Add(ActiveParam.Area, 0.2f, a);
        bag.Add(ActiveParam.Area, 0.2f, a);
        bag.Add(ActiveParam.Area, 0.1f, b);

        Assert.Equal(2, bag.RemoveBySource(a));

        Assert.Equal(1, bag.Count);
        Assert.Equal(0.1f, bag.Sum(ActiveParam.Area), 5);
        Assert.Equal(0, bag.RemoveBySource(a));
    }

    [Fact]
    public void Factor_ClampedFromBelow()
    {
        var bag = new ActiveUpgrades();
        object source = new();
        for (int i = 0; i < 5; i++)
            bag.Add(ActiveParam.ManaCost, -0.3f, source);

        Assert.Equal(ActiveUpgrades.MinFactor, bag.Factor(ActiveParam.ManaCost));
        Assert.Equal(20f * ActiveUpgrades.MinFactor, bag.Apply(ActiveParam.ManaCost, 20f), 5);
    }

    [Fact]
    public void Add_InvalidArguments_Throws()
    {
        var bag = new ActiveUpgrades();

        Assert.Throws<ArgumentOutOfRangeException>(() => bag.Add((ActiveParam)99, 0.1f, new object()));
        Assert.Throws<ArgumentOutOfRangeException>(() => bag.Add(ActiveParam.Power, float.NaN, new object()));
        Assert.Throws<ArgumentNullException>(() => bag.Add(ActiveParam.Power, 0.1f, null!));
        Assert.Equal(0, bag.Count);
    }
}
