using Game.Core.Combat;

namespace Game.Core.Tests.Combat;

public class HealthMathTests
{
    [Theory]
    [InlineData(100f, 0)]
    [InlineData(91f, 0)]
    [InlineData(90f, 1)]
    [InlineData(70f, 3)]  // деление float даёт 2,9999998: допуск
    [InlineData(65f, 3)]
    [InlineData(1f, 9)]
    [InlineData(0f, 10)]
    public void MissingSteps_CountsFullSteps(float current, int expected) =>
        Assert.Equal(expected, HealthMath.MissingSteps(current, 100f, 0.1f));

    [Fact]
    public void MissingSteps_EdgeCases()
    {
        Assert.Equal(0, HealthMath.MissingSteps(50f, 0f, 0.1f));
        Assert.Equal(0, HealthMath.MissingSteps(150f, 100f, 0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => HealthMath.MissingSteps(50f, 100f, 0f));
    }

    [Theory]
    [InlineData(35f, false)]
    [InlineData(34.9f, true)]
    [InlineData(34.99f, true)]
    [InlineData(0f, false)]
    public void IsBelow_StrictAndOnlyAlive(float current, bool expected) =>
        Assert.Equal(expected, HealthMath.IsBelow(current, 100f, 0.35f));
}
