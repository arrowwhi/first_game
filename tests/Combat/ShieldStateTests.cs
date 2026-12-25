using Game.Core.Combat;

namespace Game.Core.Tests.Combat;

public class ShieldStateTests
{
    private static readonly ShieldRules Rules = new(blockAngleDegrees: 120f, regenDelay: 2f, regenPerSecond: 10f, breakDuration: 3f);

    private static ShieldState Raised(float max = 50f)
    {
        var shield = new ShieldState(Rules, max);
        Assert.True(shield.Raise());
        return shield;
    }

    [Fact]
    public void New_FullLoweredNotBroken()
    {
        var shield = new ShieldState(Rules, 50f);

        Assert.Equal(50f, shield.MaxDurability);
        Assert.Equal(50f, shield.Durability);
        Assert.False(shield.IsRaised);
        Assert.False(shield.IsBroken);
        Assert.Equal(0f, shield.BrokenTimeLeft);
        Assert.Same(Rules, shield.Rules);
    }

    [Fact]
    public void New_BadArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new ShieldState(null!, 50f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShieldState(Rules, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShieldState(Rules, float.NaN));
    }

    [Fact]
    public void RaiseLower_ChangeStateAndRaiseEvents()
    {
        var shield = new ShieldState(Rules, 50f);
        var seen = new List<bool>();
        shield.RaisedChanged += seen.Add;

        Assert.True(shield.Raise());
        Assert.True(shield.Raise());
        shield.Lower();
        shield.Lower();

        Assert.False(shield.IsRaised);
        Assert.Equal(new[] { true, false }, seen);
    }

    [Fact]
    public void Absorb_Raised_TakesDurability_NothingPasses()
    {
        var shield = Raised();
        var seen = new List<(float, float)>();
        shield.DurabilityChanged += (c, m) => seen.Add((c, m));

        Assert.Equal(0f, shield.Absorb(10f));

        Assert.Equal(40f, shield.Durability);
        Assert.True(shield.IsRaised);
        Assert.Equal(new[] { (40f, 50f) }, seen);
    }

    [Fact]
    public void Absorb_Lowered_AllPasses()
    {
        var shield = new ShieldState(Rules, 50f);

        Assert.Equal(10f, shield.Absorb(10f));
        Assert.Equal(50f, shield.Durability);
    }

    [Fact]
    public void Absorb_NotPositive_NothingHappens()
    {
        var shield = Raised();

        Assert.Equal(0f, shield.Absorb(0f));
        Assert.Equal(0f, shield.Absorb(-5f));
        Assert.Equal(50f, shield.Durability);
    }

    [Fact]
    public void Absorb_ExactRemainder_Breaks_NothingPasses()
    {
        var shield = Raised(20f);

        Assert.Equal(0f, shield.Absorb(20f));

        Assert.Equal(0f, shield.Durability);
        Assert.True(shield.IsBroken);
        Assert.False(shield.IsRaised);
    }

    [Fact]
    public void Absorb_MoreThanRemainder_Breaks_ExcessPasses()
    {
        var shield = Raised(20f);
        int broken = 0;
        var raised = new List<bool>();
        shield.Broken += () => broken++;
        shield.RaisedChanged += raised.Add;

        Assert.Equal(15f, shield.Absorb(35f));

        Assert.Equal(0f, shield.Durability);
        Assert.True(shield.IsBroken);
        Assert.Equal(3f, shield.BrokenTimeLeft);
        Assert.False(shield.IsRaised);
        Assert.Equal(1, broken);
        Assert.Equal(new[] { false }, raised);
    }

    [Fact]
    public void Broken_CannotRaise_AbsorbsNothing()
    {
        var shield = Raised(10f);
        shield.Absorb(10f);

        Assert.False(shield.Raise());
        Assert.False(shield.IsRaised);
        Assert.Equal(7f, shield.Absorb(7f));
    }

    [Fact]
    public void Broken_RecoversAfterBreakDuration_Full()
    {
        var shield = Raised(10f);
        shield.Absorb(10f);
        int recovered = 0;
        shield.Recovered += () => recovered++;

        shield.Tick(2.9f);
        Assert.True(shield.IsBroken);
        Assert.Equal(0.1f, shield.BrokenTimeLeft, 4);
        Assert.False(shield.Raise());
        Assert.Equal(0f, shield.Durability);

        shield.Tick(0.2f);
        Assert.False(shield.IsBroken);
        Assert.Equal(0f, shield.BrokenTimeLeft);
        Assert.Equal(10f, shield.Durability);
        Assert.Equal(1, recovered);
        Assert.True(shield.Raise());
    }

    [Fact]
    public void ZeroBreakDuration_RecoversAtOnce()
    {
        var rules = new ShieldRules(120f, 2f, 10f, 0f);
        var shield = new ShieldState(rules, 10f);
        shield.Raise();

        shield.Absorb(10f);

        Assert.False(shield.IsBroken);
        Assert.False(shield.IsRaised);
        Assert.Equal(10f, shield.Durability);
    }

    [Fact]
    public void Regen_NotBeforeDelay_AfterLowering()
    {
        var shield = Raised();
        shield.Absorb(30f);
        shield.Lower();

        shield.Tick(1f);
        shield.Tick(0.99f);
        Assert.Equal(20f, shield.Durability);

        // Задержка кончается на середине шага: растёт только остаток 0,51 с.
        shield.Tick(0.52f);
        Assert.Equal(25.1f, shield.Durability, 3);
    }

    [Fact]
    public void Regen_RateAndCapAtMax()
    {
        var shield = Raised();
        shield.Absorb(30f);
        shield.Lower();
        shield.Tick(2f);
        var seen = new List<float>();
        shield.DurabilityChanged += (c, _) => seen.Add(c);

        shield.Tick(1f);
        Assert.Equal(30f, shield.Durability, 3);

        shield.Tick(10f);
        Assert.Equal(50f, shield.Durability);

        // Полный щит событий больше не шлёт.
        shield.Tick(1f);
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void Regen_NoneWhileRaised()
    {
        var shield = Raised();
        shield.Absorb(30f);

        shield.Tick(10f);

        Assert.Equal(20f, shield.Durability);
    }

    [Fact]
    public void Regen_RaiseResetsDelay()
    {
        var shield = Raised();
        shield.Absorb(30f);
        shield.Lower();
        shield.Tick(1.5f);

        shield.Raise();
        shield.Lower();
        shield.Tick(1.5f);
        Assert.Equal(20f, shield.Durability);

        shield.Tick(1f);
        Assert.Equal(25f, shield.Durability, 3);
    }

    [Fact]
    public void Regen_BlockResetsDelay()
    {
        var shield = Raised();
        shield.Absorb(10f);
        shield.Tick(5f);
        shield.Absorb(10f);
        shield.Lower();

        shield.Tick(1.9f);
        Assert.Equal(30f, shield.Durability);

        shield.Tick(0.2f);
        Assert.Equal(31f, shield.Durability, 3);
    }

    [Fact]
    public void SetMax_Lower_ClampsCurrent()
    {
        var shield = new ShieldState(Rules, 50f);
        var seen = new List<(float, float)>();
        shield.DurabilityChanged += (c, m) => seen.Add((c, m));

        shield.SetMaxDurability(30f);

        Assert.Equal(30f, shield.MaxDurability);
        Assert.Equal(30f, shield.Durability);
        Assert.Equal(new[] { (30f, 30f) }, seen);
    }

    [Fact]
    public void SetMax_Higher_CurrentDoesNotJump_RegenFills()
    {
        var shield = new ShieldState(Rules, 20f);

        shield.SetMaxDurability(40f);
        Assert.Equal(20f, shield.Durability);
        Assert.Equal(40f, shield.MaxDurability);

        // Новый щит давно опущен: восстановление идёт без задержки.
        shield.Tick(1f);
        Assert.Equal(30f, shield.Durability, 3);
    }

    [Fact]
    public void SetMax_Same_NoEvent_Bad_Throws()
    {
        var shield = new ShieldState(Rules, 50f);
        int events = 0;
        shield.DurabilityChanged += (_, _) => events++;

        shield.SetMaxDurability(50f);

        Assert.Equal(0, events);
        Assert.Throws<ArgumentOutOfRangeException>(() => shield.SetMaxDurability(-1f));
    }

    [Fact]
    public void SetMax_Zero_WhileRaised_Lowers_NotBroken()
    {
        var shield = Raised();
        var raised = new List<bool>();
        int broken = 0;
        shield.RaisedChanged += raised.Add;
        shield.Broken += () => broken++;

        shield.SetMaxDurability(0f);

        Assert.False(shield.IsRaised);
        Assert.False(shield.IsBroken);
        Assert.Equal(0f, shield.BrokenTimeLeft);
        Assert.Equal(0f, shield.Durability);
        Assert.Equal(new[] { false }, raised);
        Assert.Equal(0, broken);
        Assert.False(shield.Raise());
    }

    [Fact]
    public void ZeroMax_CannotRaise()
    {
        var shield = new ShieldState(Rules, 0f);

        Assert.False(shield.Raise());
    }

    [Fact]
    public void Reset_FullNotBrokenLowered()
    {
        var shield = Raised(10f);
        shield.Absorb(15f);
        int recovered = 0;
        shield.Recovered += () => recovered++;

        shield.Reset();

        Assert.False(shield.IsBroken);
        Assert.False(shield.IsRaised);
        Assert.Equal(10f, shield.Durability);
        Assert.Equal(0f, shield.BrokenTimeLeft);
        Assert.Equal(1, recovered);
        Assert.True(shield.Raise());
    }

    [Fact]
    public void Reset_RaisedShield_Lowers()
    {
        var shield = Raised();
        shield.Absorb(5f);

        shield.Reset();

        Assert.False(shield.IsRaised);
        Assert.Equal(50f, shield.Durability);
    }

    [Fact]
    public void Tick_BadStep_Throws()
    {
        var shield = new ShieldState(Rules, 50f);

        Assert.Throws<ArgumentOutOfRangeException>(() => shield.Tick(-0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => shield.Tick(float.NaN));
    }

    [Fact]
    public void Restore_UpToMax_AlsoRaised()
    {
        ShieldState shield = Raised();
        shield.Absorb(30f);
        int events = 0;
        shield.DurabilityChanged += (_, _) => events++;

        Assert.Equal(10f, shield.Restore(10f));
        Assert.Equal(30f, shield.Durability);
        Assert.True(shield.IsRaised);
        Assert.Equal(20f, shield.Restore(100f));
        Assert.Equal(0f, shield.Restore(5f));
        Assert.Equal(50f, shield.Durability);
        Assert.Equal(2, events);
    }

    [Fact]
    public void Restore_DoesNotMendBroken_AndRejectsBadNumbers()
    {
        ShieldState shield = Raised();
        shield.Absorb(60f);

        Assert.Equal(0f, shield.Restore(40f));
        Assert.True(shield.IsBroken);
        Assert.Equal(0f, shield.Durability);
        Assert.Throws<ArgumentOutOfRangeException>(() => shield.Restore(-1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => shield.Restore(float.NaN));
    }
}
