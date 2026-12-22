using Game.Core.Items;
using Game.Core.Stats;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Items;

public class BuffSpecTests
{
    private static readonly BuffEffect SpeedPercent = new(StatId.MoveSpeed, ModifierKind.Percent, 0.5f);

    [Fact]
    public void Ctor_StoresFields()
    {
        var spec = new BuffSpec(BuffKind.Speed, 10f, [SpeedPercent]);

        Assert.Equal(BuffKind.Speed, spec.Kind);
        Assert.Equal(10f, spec.Duration);
        Assert.Equal(new[] { SpeedPercent }, spec.Effects);
    }

    [Fact]
    public void CreateModifiers_UseSource_AndRemoveBySourceTakesAll()
    {
        var spec = new BuffSpec(BuffKind.DoubleDamage, 10f,
        [
            new BuffEffect(StatId.MeleePower, ModifierKind.Flat, 1f),
            new BuffEffect(StatId.RangedPower, ModifierKind.Flat, 1f),
        ]);
        var source = new object();
        var block = new StatBlock(Rules);

        foreach (Modifier modifier in spec.CreateModifiers(source))
            block.AddModifier(modifier);

        Assert.Equal(1f, block.Get(StatId.MeleePower));
        Assert.Equal(1f, block.Get(StatId.RangedPower));
        Assert.Equal(2, block.RemoveBySource(source));
        Assert.Equal(0f, block.Get(StatId.MeleePower));
    }

    [Fact]
    public void CreateModifiers_NullSource_Throws()
    {
        var spec = new BuffSpec(BuffKind.Speed, 10f, [SpeedPercent]);

        Assert.Throws<ArgumentNullException>(() => spec.CreateModifiers(null!));
    }

    [Fact]
    public void Ctor_CopiesEffects()
    {
        var effects = new List<BuffEffect> { SpeedPercent };
        var spec = new BuffSpec(BuffKind.Speed, 10f, effects);

        effects.Clear();

        Assert.Single(spec.Effects);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Ctor_BadDuration_Throws(float duration)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BuffSpec(BuffKind.Speed, duration, [SpeedPercent]));
    }

    [Fact]
    public void Ctor_BadValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BuffSpec((BuffKind)9, 1f, []));
        Assert.Throws<ArgumentNullException>(() => new BuffSpec(BuffKind.Speed, 1f, null!));
        Assert.Throws<ArgumentNullException>(() => new BuffSpec(BuffKind.Speed, 1f, [null!]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BuffSpec(BuffKind.Speed, 1f, [new BuffEffect((StatId)999, ModifierKind.Flat, 1f)]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BuffSpec(BuffKind.Speed, 1f, [new BuffEffect(StatId.MoveSpeed, (ModifierKind)9, 1f)]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new BuffSpec(BuffKind.Speed, 1f, [new BuffEffect(StatId.MoveSpeed, ModifierKind.Flat, float.NaN)]));
    }
}
