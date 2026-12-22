using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class BuffTimersTests
{
    [Fact]
    public void Start_New_ReturnsTrue_Active()
    {
        var timers = new BuffTimers();

        Assert.True(timers.Start(BuffKind.Speed, 10f));

        Assert.True(timers.IsActive(BuffKind.Speed));
        Assert.False(timers.IsActive(BuffKind.DoubleDamage));
        Assert.Equal(10f, timers.Remaining(BuffKind.Speed));
        Assert.Equal(0f, timers.Remaining(BuffKind.DoubleDamage));
        Assert.True(timers.Any);
    }

    [Fact]
    public void Start_Again_ReturnsFalse_RefreshesToFullDuration()
    {
        var timers = new BuffTimers();
        timers.Start(BuffKind.Speed, 10f);
        timers.Tick(7f);

        Assert.False(timers.Start(BuffKind.Speed, 10f));

        Assert.Equal(10f, timers.Remaining(BuffKind.Speed));
    }

    [Fact]
    public void Start_Again_ShorterDuration_KeepsLonger()
    {
        var timers = new BuffTimers();
        timers.Start(BuffKind.Speed, 10f);

        timers.Start(BuffKind.Speed, 3f);

        Assert.Equal(10f, timers.Remaining(BuffKind.Speed));
    }

    [Fact]
    public void Tick_CountsDown_ExpiresAtZero()
    {
        var timers = new BuffTimers();
        timers.Start(BuffKind.DoubleDamage, 1f);

        Assert.Empty(timers.Tick(0.4f));
        Assert.Equal(0.6f, timers.Remaining(BuffKind.DoubleDamage), 4);

        Assert.Equal(new[] { BuffKind.DoubleDamage }, timers.Tick(0.6f));
        Assert.False(timers.IsActive(BuffKind.DoubleDamage));
        Assert.False(timers.Any);
        Assert.Empty(timers.Tick(1f));
    }

    [Fact]
    public void Tick_SeveralExpire_InEnumOrder()
    {
        var timers = new BuffTimers();
        timers.Start(BuffKind.Speed, 1f);
        timers.Start(BuffKind.DoubleDamage, 1f);

        Assert.Equal(new[] { BuffKind.DoubleDamage, BuffKind.Speed }, timers.Tick(2f));
    }

    [Fact]
    public void Tick_OnlyExpiredReturned()
    {
        var timers = new BuffTimers();
        timers.Start(BuffKind.Speed, 1f);
        timers.Start(BuffKind.DoubleDamage, 5f);

        Assert.Equal(new[] { BuffKind.Speed }, timers.Tick(1.5f));
        Assert.Equal(new[] { BuffKind.DoubleDamage }, timers.Active);
    }

    [Fact]
    public void Clear_ReturnsActive_AndStopsAll()
    {
        var timers = new BuffTimers();
        timers.Start(BuffKind.Speed, 1f);
        timers.Start(BuffKind.DoubleDamage, 5f);

        Assert.Equal(new[] { BuffKind.DoubleDamage, BuffKind.Speed }, timers.Clear());
        Assert.False(timers.Any);
        Assert.Empty(timers.Clear());
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Start_BadDuration_Throws(float duration)
    {
        var timers = new BuffTimers();

        Assert.Throws<ArgumentOutOfRangeException>(() => timers.Start(BuffKind.Speed, duration));
        Assert.False(timers.Any);
    }

    [Fact]
    public void Start_UnknownKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BuffTimers().Start((BuffKind)99, 1f));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    public void Tick_BadDelta_Throws(float delta)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BuffTimers().Tick(delta));
    }
}
