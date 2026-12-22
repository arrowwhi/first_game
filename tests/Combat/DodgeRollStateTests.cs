using Game.Core.Combat;

namespace Game.Core.Tests.Combat;

public class DodgeRollStateTests
{
    private const float Frame = 1f / 60f;
    private static readonly DodgeRollRules Rules = new(distance: 4f, duration: 0.3f, cooldown: 2.5f);

    private static void Run(DodgeRollState roll, int frames)
    {
        for (int i = 0; i < frames; i++)
            roll.Tick(Frame);
    }

    [Fact]
    public void Rules_SpeedCoversDistanceInDuration()
    {
        Assert.Equal(4f / 0.3f, Rules.Speed, 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => new DodgeRollRules(0f, 0.3f, 2.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DodgeRollRules(4f, 0f, 2.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DodgeRollRules(4f, 0.3f, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DodgeRollRules(float.PositiveInfinity, 0.3f, 2.5f));
        Assert.Throws<ArgumentNullException>(() => new DodgeRollState(null!));
    }

    [Fact]
    public void Start_RollsFor18FramesAt60Fps()
    {
        var roll = new DodgeRollState(Rules);
        int ends = 0;
        roll.Ended += () => ends++;

        Assert.True(roll.Start());
        Assert.True(roll.IsRolling);
        Run(roll, 17);
        Assert.True(roll.IsRolling);
        Run(roll, 1);

        Assert.False(roll.IsRolling);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void Start_RefusedDuringRollAndCooldown()
    {
        var roll = new DodgeRollState(Rules);
        roll.Start();

        Assert.False(roll.Start());
        Run(roll, 18);
        Assert.False(roll.CanStart);
        Assert.False(roll.Start());
        Run(roll, 150 - 18 - 1);
        Assert.False(roll.CanStart);
        Run(roll, 1);

        Assert.True(roll.CanStart);
        Assert.True(roll.Start());
    }

    [Fact]
    public void Cancel_EndsOnceKeepsCooldown()
    {
        var roll = new DodgeRollState(Rules);
        roll.Start();
        int ends = 0;
        roll.Ended += () => ends++;

        roll.Cancel();
        roll.Cancel();

        Assert.Equal(1, ends);
        Assert.False(roll.IsRolling);
        Assert.Equal(2.5f, roll.CooldownLeft);
    }
}
