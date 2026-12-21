using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Tests.Items;

public class AffixRollTests
{
    [Fact]
    public void KeepsFields()
    {
        var roll = new AffixRoll("crit", StatId.CritChance, ModifierKind.Flat, 0.05f);

        Assert.Equal("crit", roll.AffixId);
        Assert.Equal(StatId.CritChance, roll.Stat);
        Assert.Equal(ModifierKind.Flat, roll.Kind);
        Assert.Equal(0.05f, roll.Value);
    }

    [Fact]
    public void BadInput_Throws()
    {
        Assert.Throws<ArgumentException>(() => new AffixRoll(" ", StatId.Strength, ModifierKind.Flat, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AffixRoll("x", (StatId)99, ModifierKind.Flat, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AffixRoll("x", StatId.Strength, (ModifierKind)99, 1f));
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AffixRoll("x", StatId.Strength, ModifierKind.Flat, float.NaN));
        Assert.Equal("value", ex.ParamName);
    }
}
