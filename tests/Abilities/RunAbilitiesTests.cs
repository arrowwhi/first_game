using Game.Core.Abilities;

namespace Game.Core.Tests.Abilities;

public class RunAbilitiesTests
{
    // Пределы — данные, а не особые случаи в коде: числовая 3, меняющая механику 1, доп. жизнь 2.
    private static readonly AbilitySpec CritChance = new("crit_chance", AbilityKind.Passive, null, 3, 1f);
    private static readonly AbilitySpec Ricochet = new("ricochet", AbilityKind.Passive, null, 1, 1f);
    private static readonly AbilitySpec ExtraLife = new("extra_life", AbilityKind.Passive, null, 2, 0.2f);

    private static readonly AbilitySpec Fireball = new("fireball", AbilityKind.Active, null, 1, 1f);
    private static readonly AbilitySpec Heal = new("heal", AbilityKind.Active, null, 1, 1f);
    private static readonly AbilitySpec IceWave = new("ice_wave", AbilityKind.Active, null, 1, 1f);

    [Theory]
    [InlineData("crit_chance", 3)]
    [InlineData("ricochet", 1)]
    [InlineData("extra_life", 2)]
    public void Take_UpToMaxTakes_ThenCanTakeIsFalseAndTakeThrows(string id, int limit)
    {
        AbilitySpec spec = new[] { CritChance, Ricochet, ExtraLife }.Single(s => s.Id == id);
        var run = new RunAbilities();

        for (int i = 1; i <= limit; i++)
        {
            Assert.True(run.CanTake(spec));
            run.Take(spec);
            Assert.Equal(i, run.TimesTaken(id));
        }

        Assert.False(run.CanTake(spec));
        Assert.Throws<InvalidOperationException>(() => run.Take(spec));
        Assert.Equal(limit, run.TimesTaken(id));
    }

    [Fact]
    public void TimesTaken_NotTaken_IsZero()
    {
        var run = new RunAbilities();

        Assert.Equal(0, run.TimesTaken("crit_chance"));
    }

    [Fact]
    public void Take_Passive_DoesNotOccupySlots()
    {
        var run = new RunAbilities();

        run.Take(CritChance);

        Assert.Null(run.GetSlot(ActiveSlot.Q));
        Assert.Null(run.GetSlot(ActiveSlot.E));
        Assert.False(run.NeedsSlotChoice(CritChance));
    }

    [Fact]
    public void Take_PassiveWithReplace_Throws()
    {
        var run = new RunAbilities();

        Assert.Throws<ArgumentException>(() => run.Take(CritChance, ActiveSlot.Q));
        Assert.Equal(0, run.TimesTaken(CritChance.Id));
    }

    [Fact]
    public void Take_Actives_FillQThenE()
    {
        var run = new RunAbilities();

        run.Take(Fireball);
        Assert.Same(Fireball, run.GetSlot(ActiveSlot.Q));
        Assert.Null(run.GetSlot(ActiveSlot.E));

        run.Take(Heal);
        Assert.Same(Fireball, run.GetSlot(ActiveSlot.Q));
        Assert.Same(Heal, run.GetSlot(ActiveSlot.E));
    }

    [Fact]
    public void Take_ActiveWithReplace_WhileSlotIsFree_Throws()
    {
        var run = new RunAbilities();

        Assert.Throws<ArgumentException>(() => run.Take(Fireball, ActiveSlot.E));
        Assert.Null(run.GetSlot(ActiveSlot.Q));
        Assert.Equal(0, run.TimesTaken(Fireball.Id));
    }

    [Fact]
    public void NeedsSlotChoice_OnlyForActive_WhenBothSlotsBusy()
    {
        var run = new RunAbilities();
        Assert.False(run.NeedsSlotChoice(IceWave));

        run.Take(Fireball);
        Assert.False(run.NeedsSlotChoice(IceWave));

        run.Take(Heal);
        Assert.True(run.NeedsSlotChoice(IceWave));
        Assert.False(run.NeedsSlotChoice(CritChance));
    }

    [Fact]
    public void Take_ThirdActive_WithoutReplace_Throws_AndChangesNothing()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        run.Take(Heal);

        Assert.Throws<ArgumentException>(() => run.Take(IceWave));

        Assert.Same(Fireball, run.GetSlot(ActiveSlot.Q));
        Assert.Same(Heal, run.GetSlot(ActiveSlot.E));
        Assert.Equal(0, run.TimesTaken(IceWave.Id));
    }

    [Fact]
    public void Take_ThirdActive_WithReplaceE_ReplacesE_KeepsQ()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        run.Take(Heal);

        run.Take(IceWave, ActiveSlot.E);

        Assert.Same(Fireball, run.GetSlot(ActiveSlot.Q));
        Assert.Same(IceWave, run.GetSlot(ActiveSlot.E));
        Assert.Equal(1, run.TimesTaken(IceWave.Id));
    }

    [Fact]
    public void Take_ReplacedActive_StaysTaken()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        run.Take(Heal);

        run.Take(IceWave, ActiveSlot.Q);

        // Огненный шар ушёл из слота, но остаётся взятым: снова его взять нельзя.
        Assert.Equal(1, run.TimesTaken(Fireball.Id));
        Assert.False(run.CanTake(Fireball));
        Assert.Throws<InvalidOperationException>(() => run.Take(Fireball, ActiveSlot.E));
    }

    [Fact]
    public void Take_UnknownSlot_Throws()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        run.Take(Heal);

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => run.Take(IceWave, (ActiveSlot)3));
        // Имя параметра — как у публичного Take, а не у внутреннего помощника.
        Assert.Equal("replace", error.ParamName);
        Assert.Equal(0, run.TimesTaken(IceWave.Id));
    }

    [Fact]
    public void GetSlot_UnknownSlot_ThrowsWithSlotParamName()
    {
        var run = new RunAbilities();

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => run.GetSlot((ActiveSlot)3));
        Assert.Equal("slot", error.ParamName);
    }

    [Fact]
    public void Taken_ReportsAbilityAndNewCount()
    {
        var run = new RunAbilities();
        var events = new List<(AbilitySpec Spec, int Times)>();
        run.Taken += (spec, times) => events.Add((spec, times));

        run.Take(CritChance);
        run.Take(CritChance);
        run.Take(Ricochet);

        Assert.Equal([(CritChance, 1), (CritChance, 2), (Ricochet, 1)], events);
    }

    [Fact]
    public void Take_Passive_DoesNotRaiseSlotChanged()
    {
        var run = new RunAbilities();
        int slotEvents = 0;
        run.SlotChanged += (_, _) => slotEvents++;

        run.Take(CritChance);

        Assert.Equal(0, slotEvents);
    }

    [Fact]
    public void SlotChanged_ReportsSlotAndNewContent()
    {
        var run = new RunAbilities();
        var events = new List<(ActiveSlot Slot, AbilitySpec? Spec)>();
        run.SlotChanged += (slot, spec) => events.Add((slot, spec));

        run.Take(Fireball);
        run.Take(Heal);
        run.Take(IceWave, ActiveSlot.Q);

        Assert.Equal([(ActiveSlot.Q, Fireball), (ActiveSlot.E, Heal), (ActiveSlot.Q, IceWave)], events);
    }

    [Fact]
    public void Events_ComeAfterStateIsUpdated_TakenFirst()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        run.Take(Heal);
        var order = new List<string>();
        run.Taken += (spec, _) =>
        {
            order.Add("taken");
            Assert.Equal(1, run.TimesTaken(spec.Id));
            Assert.Same(IceWave, run.GetSlot(ActiveSlot.E));
        };
        run.SlotChanged += (_, _) =>
        {
            order.Add("slot");
            Assert.Equal(1, run.TimesTaken(IceWave.Id));
            Assert.Same(IceWave, run.GetSlot(ActiveSlot.E));
        };

        run.Take(IceWave, ActiveSlot.E);

        Assert.Equal(["taken", "slot"], order);
    }
}
