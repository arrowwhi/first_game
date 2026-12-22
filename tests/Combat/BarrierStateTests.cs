using Game.Core.Combat;

namespace Game.Core.Tests.Combat;

public class BarrierStateTests
{
    private const float Frame = 1f / 60f;
    private static readonly BarrierRules Rules = new(duration: 2f, manaCost: 15f, cooldown: 6f);

    // Кадров, за которые проходит seconds при 60 кадрах в секунду.
    private static void Run(BarrierState barrier, int frames)
    {
        for (int i = 0; i < frames; i++)
            barrier.Tick(Frame);
    }

    [Fact]
    public void Rules_BadNumbers_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BarrierRules(0f, 15f, 6f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BarrierRules(2f, -1f, 6f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BarrierRules(2f, 15f, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BarrierRules(float.NaN, 15f, 6f));
        Assert.Throws<ArgumentNullException>(() => new BarrierState(null!));
    }

    [Fact]
    public void New_NotActiveCanRaise()
    {
        var barrier = new BarrierState(Rules);

        Assert.False(barrier.IsActive);
        Assert.True(barrier.CanRaise);
        Assert.Equal(0f, barrier.Left);
        Assert.Equal(10f, barrier.Absorb(10f));
    }

    [Fact]
    public void Raise_SetsCapacityTimeAndCooldown()
    {
        var barrier = new BarrierState(Rules);
        float raised = -1f;
        barrier.Raised += c => raised = c;

        Assert.True(barrier.Raise(50f));

        Assert.True(barrier.IsActive);
        Assert.Equal(50f, raised);
        Assert.Equal(50f, barrier.Capacity);
        Assert.Equal(50f, barrier.Left);
        Assert.Equal(2f, barrier.TimeLeft);
        Assert.Equal(6f, barrier.CooldownLeft);
        Assert.False(barrier.CanRaise);
        Assert.False(barrier.Raise(50f));
    }

    [Fact]
    public void Raise_ZeroCapacity_Refused()
    {
        var barrier = new BarrierState(Rules);

        Assert.False(barrier.Raise(0f));
        Assert.False(barrier.IsActive);
        Assert.Equal(0f, barrier.CooldownLeft);
    }

    [Fact]
    public void Absorb_InsideCapacity_TakesAllAndKeepsActive()
    {
        var barrier = new BarrierState(Rules);
        barrier.Raise(50f);
        var absorbed = new List<(float, float)>();
        barrier.Absorbed += (a, left) => absorbed.Add((a, left));

        Assert.Equal(0f, barrier.Absorb(20f));

        Assert.True(barrier.IsActive);
        Assert.Equal(30f, barrier.Left);
        Assert.Equal([(20f, 30f)], absorbed);
    }

    [Fact]
    public void Absorb_OverCapacity_PassesRestAndBreaks()
    {
        var barrier = new BarrierState(Rules);
        barrier.Raise(50f);
        var order = new List<string>();
        barrier.Absorbed += (a, left) => order.Add($"absorbed {a} {left}");
        barrier.Ended += broken => order.Add($"ended {broken}");

        Assert.Equal(15f, barrier.Absorb(65f));

        Assert.False(barrier.IsActive);
        Assert.Equal(0f, barrier.Left);
        Assert.Equal(["absorbed 50 0", "ended True"], order);
        Assert.Equal(10f, barrier.Absorb(10f));
    }

    [Fact]
    public void Absorb_ExactlyCapacity_Breaks()
    {
        var barrier = new BarrierState(Rules);
        barrier.Raise(30f);
        bool? ended = null;
        barrier.Ended += b => ended = b;

        Assert.Equal(0f, barrier.Absorb(30f));

        Assert.False(barrier.IsActive);
        Assert.True(ended);
    }

    [Fact]
    public void Tick_ExpiresAfterDurationFrames()
    {
        var barrier = new BarrierState(Rules);
        barrier.Raise(50f);
        bool? ended = null;
        barrier.Ended += b => ended = b;

        Run(barrier, 119);
        Assert.True(barrier.IsActive);
        Run(barrier, 1);

        Assert.False(barrier.IsActive);
        Assert.False(ended);
    }

    [Fact]
    public void Tick_CooldownCountsFromRaise()
    {
        var barrier = new BarrierState(Rules);
        barrier.Raise(50f);

        Run(barrier, 359);
        Assert.False(barrier.CanRaise);
        Run(barrier, 1);

        Assert.True(barrier.CanRaise);
        Assert.True(barrier.Raise(40f));
    }

    [Fact]
    public void Cancel_EndsWithoutResettingCooldown()
    {
        var barrier = new BarrierState(Rules);
        barrier.Raise(50f);
        int ends = 0;
        barrier.Ended += _ => ends++;

        barrier.Cancel();
        barrier.Cancel();

        Assert.Equal(1, ends);
        Assert.False(barrier.IsActive);
        Assert.Equal(6f, barrier.CooldownLeft);
    }

    [Fact]
    public void Tick_BadStep_Throws()
    {
        var barrier = new BarrierState(Rules);

        Assert.Throws<ArgumentOutOfRangeException>(() => barrier.Tick(-1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => barrier.Tick(float.NaN));
    }
}
