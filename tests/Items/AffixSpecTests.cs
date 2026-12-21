using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Tests.Items;

public class AffixSpecTests
{
    [Fact]
    public void KeepsFields_MinEqualMaxAllowed()
    {
        var spec = new AffixSpec("str", StatId.Strength, ModifierKind.Flat, 3f, 3f);

        Assert.Equal("str", spec.Id);
        Assert.Equal(StatId.Strength, spec.Stat);
        Assert.Equal(ModifierKind.Flat, spec.Kind);
        Assert.Equal(3f, spec.Min);
        Assert.Equal(3f, spec.Max);
    }

    [Fact]
    public void MinGreaterThanMax_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => new AffixSpec("str", StatId.Strength, ModifierKind.Flat, 5f, 1f));
        Assert.Equal("min", ex.ParamName);
    }

    [Theory]
    [InlineData(float.NaN, 1f, "min")]
    [InlineData(0f, float.PositiveInfinity, "max")]
    public void NonFiniteBound_Throws(float min, float max, string param)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AffixSpec("str", StatId.Strength, ModifierKind.Flat, min, max));
        Assert.Equal(param, ex.ParamName);
    }

    [Fact]
    public void EmptyIdOrUnknownEnums_Throw()
    {
        Assert.Throws<ArgumentException>(() => new AffixSpec("", StatId.Strength, ModifierKind.Flat, 0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AffixSpec("x", (StatId)99, ModifierKind.Flat, 0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AffixSpec("x", StatId.Strength, (ModifierKind)99, 0f, 1f));
    }
}
