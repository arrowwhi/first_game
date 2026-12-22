using Game.Core.Combat;

namespace Game.Core.Tests.Combat;

public class ShieldRulesTests
{
    private static readonly ShieldRules Rules = new(blockAngleDegrees: 120f, regenDelay: 2f, regenPerSecond: 10f, breakDuration: 3f);

    // Направление на угол a от взгляда −Z (вперёд в Godot) на плоскости XZ.
    private static (float X, float Z) At(float degrees)
    {
        float a = degrees * MathF.PI / 180f;
        return (-MathF.Sin(a), -MathF.Cos(a));
    }

    [Fact]
    public void Constructor_StoresNumbers()
    {
        Assert.Equal(120f, Rules.BlockAngleDegrees);
        Assert.Equal(2f, Rules.RegenDelay);
        Assert.Equal(10f, Rules.RegenPerSecond);
        Assert.Equal(3f, Rules.BreakDuration);
    }

    [Theory]
    [InlineData(0f, 2f, 10f, 3f)]
    [InlineData(-1f, 2f, 10f, 3f)]
    [InlineData(361f, 2f, 10f, 3f)]
    [InlineData(120f, -0.1f, 10f, 3f)]
    [InlineData(120f, 2f, -1f, 3f)]
    [InlineData(120f, 2f, 10f, -1f)]
    [InlineData(float.NaN, 2f, 10f, 3f)]
    [InlineData(120f, float.PositiveInfinity, 10f, 3f)]
    public void Constructor_BadNumbers_Throw(float angle, float delay, float regen, float breakTime)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShieldRules(angle, delay, regen, breakTime));
    }

    [Fact]
    public void Constructor_Bounds_Allowed()
    {
        var rules = new ShieldRules(360f, 0f, 0f, 0f);
        Assert.Equal(360f, rules.BlockAngleDegrees);
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(59.9f, true)]
    [InlineData(-59.9f, true)]
    [InlineData(60.1f, false)]
    [InlineData(-60.1f, false)]
    [InlineData(90f, false)]
    [InlineData(180f, false)]
    public void CanBlockFrom_SectorBorder(float degrees, bool expected)
    {
        (float x, float z) = At(degrees);
        Assert.Equal(expected, Rules.CanBlockFrom(0f, -1f, x, z));
    }

    [Fact]
    public void CanBlockFrom_LengthDoesNotMatter()
    {
        (float x, float z) = At(45f);
        Assert.True(Rules.CanBlockFrom(0f, -5f, x * 30f, z * 30f));
        // Короткий, но дальше допуска NearSourceRadius: решает угол.
        (x, z) = At(70f);
        Assert.False(Rules.CanBlockFrom(0f, -0.2f, x * 0.2f, z * 0.2f));
    }

    [Fact]
    public void CanBlockFrom_RotatedFacing()
    {
        // Взгляд вдоль +X, источник на +X — спереди, на −X — сзади.
        Assert.True(Rules.CanBlockFrom(1f, 0f, 3f, 0.5f));
        Assert.False(Rules.CanBlockFrom(1f, 0f, -3f, 0f));
    }

    [Fact]
    public void CanBlockFrom_ZeroFacing_SourceOutsideNearSourceRadius_CountsAsFront()
    {
        Assert.True(Rules.CanBlockFrom(0f, 0f, 1f, 0f));
        Assert.True(Rules.CanBlockFrom(0f, 0f, 0f, 3f));
    }

    [Fact]
    public void CanBlockFrom_SourceAtCenter_NotFront()
    {
        // Удар из-под ног (круг мага с центром в герое) щит не блокирует.
        Assert.False(Rules.CanBlockFrom(0f, -1f, 0f, 0f));
    }

    [Fact]
    public void CanBlockFrom_ZeroFacingAndSourceAtCenter_NotFront()
    {
        // Источник под ногами важнее вырожденного взгляда.
        Assert.False(Rules.CanBlockFrom(0f, 0f, 0f, 0f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(90f)]
    [InlineData(180f)]
    [InlineData(-135f)]
    public void CanBlockFrom_WithinNearSourceRadius_NotFrontFromAnyDirection(float degrees)
    {
        (float x, float z) = At(degrees);
        Assert.False(Rules.CanBlockFrom(0f, -1f, x * 0.05f, z * 0.05f));
    }

    [Fact]
    public void CanBlockFrom_FrontWithinNearSourceRadius_NotFront()
    {
        // 0,05 м прямо по взгляду: всё ещё под ногами.
        Assert.False(Rules.CanBlockFrom(0f, -1f, 0f, -0.05f));
    }

    [Fact]
    public void CanBlockFrom_FrontJustOutsideNearSourceRadius_IsFront()
    {
        Assert.True(Rules.CanBlockFrom(0f, -1f, 0f, -0.11f));
    }

    [Fact]
    public void CanBlockFrom_BehindJustOutsideNearSourceRadius_IsBehind()
    {
        Assert.False(Rules.CanBlockFrom(0f, -1f, 0f, 0.11f));
        (float x, float z) = At(180f);
        Assert.False(Rules.CanBlockFrom(0f, -1f, x * 0.15f, z * 0.15f));
    }

    [Fact]
    public void CanBlockFrom_FullCircle_WithinNearSourceRadius_NotFront()
    {
        // Даже сектор 360° не блокирует удар из-под ног.
        var rules = new ShieldRules(360f, 2f, 10f, 3f);
        Assert.False(rules.CanBlockFrom(0f, -1f, 0f, 0f));
        Assert.False(rules.CanBlockFrom(0f, -1f, 0.05f, 0f));
    }

    [Fact]
    public void CanBlockFrom_FullCircle_BlocksBehind()
    {
        var rules = new ShieldRules(360f, 2f, 10f, 3f);
        Assert.True(rules.CanBlockFrom(0f, -1f, 0f, 1f));
    }
}
