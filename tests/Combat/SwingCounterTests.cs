using Game.Core.Combat;

namespace Game.Core.Tests.Combat;

public class SwingCounterTests
{
    private static bool[] Swings(SwingCounter counter, int count, int every) =>
        Enumerable.Range(0, count).Select(_ => counter.Swing(every)).ToArray();

    [Fact]
    public void EveryThirdSwing_ThenCountsAnew() =>
        Assert.Equal([false, false, true, false, false, true], Swings(new SwingCounter(), 6, 3));

    [Fact]
    public void EverySecond_AlsoWhenNumberDropsMidCount()
    {
        var counter = new SwingCounter();
        Swings(counter, 2, 3);
        Assert.Equal([true, false, true], Swings(counter, 3, 2));
    }

    [Fact]
    public void Idle_ResetsAfterTime_AndOnlyThen()
    {
        var counter = new SwingCounter();
        Swings(counter, 2, 3);
        for (int i = 0; i < 119; i++)
            counter.Idle(1f / 60f, 2f);
        Assert.Equal(2, counter.Count);
        counter.Idle(1f / 60f, 2f);
        Assert.Equal(0, counter.Count);
    }

    [Fact]
    public void SwingAndKeepAlive_RestartIdle()
    {
        var counter = new SwingCounter();
        counter.Swing(3);
        counter.Idle(1.9f, 2f);
        counter.KeepAlive();
        counter.Idle(1.9f, 2f);
        counter.Swing(3);
        counter.Idle(1.9f, 2f);
        Assert.True(counter.Swing(3));
    }

    [Fact]
    public void BadArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SwingCounter().Swing(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SwingCounter().Idle(-1f, 2f));
    }
}
