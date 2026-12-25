using Game.Core.Combat;

namespace Game.Core.Tests.Combat;

public class LowHealthTriggerTests
{
    // Порог 30 %, действует 5 с, не чаще раза в 30 с.
    private static bool Change(LowHealthTrigger trigger, float health) => trigger.HealthChanged(health, 100f, 0.3f, 5f, 30f);

    [Fact]
    public void Fires_OnlyWhenFallingBelow()
    {
        var trigger = new LowHealthTrigger();
        Assert.False(Change(trigger, 30f));
        Assert.True(Change(trigger, 29f));
        Assert.True(trigger.IsActive);
        Assert.False(Change(trigger, 10f));
    }

    [Fact]
    public void ActiveAndCooldown_RunFromFiring()
    {
        var trigger = new LowHealthTrigger();
        Change(trigger, 29f);
        int ended = Enumerable.Range(1, 400).First(_ => trigger.Tick(1f / 60f));
        Assert.Equal(300, ended);
        Change(trigger, 100f);
        Assert.False(Change(trigger, 20f));
        Assert.Equal(25f, trigger.CooldownLeft, 2);
        trigger.Tick(25.01f);
        // Перезарядка кончилась ниже порога: ждём нового падения.
        Assert.False(Change(trigger, 19f));
        Change(trigger, 80f);
        Assert.True(Change(trigger, 19f));
    }

    [Fact]
    public void DeathAndTakenBelow_DoNotFire()
    {
        var trigger = new LowHealthTrigger();
        Assert.False(Change(trigger, 0f));
        Assert.Equal(0f, trigger.CooldownLeft);

        trigger.Reset(20f, 100f, 0.3f);
        Assert.False(Change(trigger, 15f));
    }
}
