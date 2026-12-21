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

    // Усиления огненного шара: числовое до трёх раз и меняющее механику один раз.
    private static readonly AbilitySpec FireballDamage =
        new("fireball_damage", AbilityKind.Upgrade, null, 3, 1f, upgrades: "fireball");
    private static readonly AbilitySpec FireballSplit =
        new("fireball_split", AbilityKind.Upgrade, null, 1, 1f, upgrades: "fireball");

    private static readonly AbilitySpec[] All =
        [CritChance, Ricochet, ExtraLife, Fireball, Heal, IceWave, FireballDamage, FireballSplit];

    // Снимок состояния: счётчики всех известных способностей и содержимое слотов.
    private static (int[] Counts, AbilitySpec? Q, AbilitySpec? E) Snapshot(RunAbilities run) =>
        (All.Select(s => run.TimesTaken(s.Id)).ToArray(), run.GetSlot(ActiveSlot.Q), run.GetSlot(ActiveSlot.E));

    // Отказ: CanTake == false, Take бросает InvalidOperationException, состояние то же, событий нет.
    private static void AssertRefused(RunAbilities run, AbilitySpec spec)
    {
        var before = Snapshot(run);
        int events = 0;
        Action<AbilitySpec, int> onTaken = (_, _) => events++;
        Action<ActiveSlot, AbilitySpec> onSlot = (_, _) => events++;
        run.Taken += onTaken;
        run.SlotFilled += onSlot;

        Assert.False(run.CanTake(spec));
        Assert.Throws<InvalidOperationException>(() => run.Take(spec));

        run.Taken -= onTaken;
        run.SlotFilled -= onSlot;
        var after = Snapshot(run);
        Assert.Equal(before.Counts, after.Counts);
        Assert.Same(before.Q, after.Q);
        Assert.Same(before.E, after.E);
        Assert.Equal(0, events);
    }

    [Theory]
    [InlineData("crit_chance", 3)]
    [InlineData("ricochet", 1)]
    [InlineData("extra_life", 2)]
    public void Take_Passive_UpToMaxTakes_ThenRefused(string id, int limit)
    {
        AbilitySpec spec = All.Single(s => s.Id == id);
        var run = new RunAbilities();

        for (int i = 1; i <= limit; i++)
        {
            Assert.True(run.CanTake(spec));
            run.Take(spec);
            Assert.Equal(i, run.TimesTaken(id));
        }

        AssertRefused(run, spec);
    }

    [Theory]
    [InlineData("fireball_damage", 3)]
    [InlineData("fireball_split", 1)]
    public void Take_Upgrade_UpToMaxTakes_ThenRefused(string id, int limit)
    {
        AbilitySpec spec = All.Single(s => s.Id == id);
        var run = new RunAbilities();
        run.Take(Fireball);

        for (int i = 1; i <= limit; i++)
        {
            Assert.True(run.CanTake(spec));
            run.Take(spec);
            Assert.Equal(i, run.TimesTaken(id));
        }

        AssertRefused(run, spec);
    }

    [Fact]
    public void TimesTaken_NotTaken_IsZero()
    {
        var run = new RunAbilities();

        Assert.Equal(0, run.TimesTaken("crit_chance"));
    }

    [Fact]
    public void Take_PassiveAndUpgrade_DoNotOccupySlots()
    {
        var run = new RunAbilities();
        run.Take(Fireball);

        run.Take(CritChance);
        run.Take(FireballDamage);

        Assert.Same(Fireball, run.GetSlot(ActiveSlot.Q));
        Assert.Null(run.GetSlot(ActiveSlot.E));
        Assert.True(run.HasFreeSlot);
    }

    [Fact]
    public void Take_Actives_FillQThenE()
    {
        var run = new RunAbilities();
        Assert.True(run.HasFreeSlot);

        run.Take(Fireball);
        Assert.Same(Fireball, run.GetSlot(ActiveSlot.Q));
        Assert.Null(run.GetSlot(ActiveSlot.E));
        Assert.True(run.HasFreeSlot);

        run.Take(Heal);
        Assert.Same(Fireball, run.GetSlot(ActiveSlot.Q));
        Assert.Same(Heal, run.GetSlot(ActiveSlot.E));
        Assert.False(run.HasFreeSlot);
    }

    [Fact]
    public void Take_ThirdActive_IsRefused()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        run.Take(Heal);

        AssertRefused(run, IceWave);
    }

    [Fact]
    public void Take_SameActiveTwice_IsRefused()
    {
        var run = new RunAbilities();
        run.Take(Fireball);

        // Слот E свободен, но огненный шар уже взят: предел 1.
        AssertRefused(run, Fireball);
    }

    [Fact]
    public void Take_UpgradeBeforeItsActive_IsRefused_AfterIsTaken()
    {
        var run = new RunAbilities();

        AssertRefused(run, FireballDamage);

        // Другая применяемая не открывает усиление огненного шара.
        run.Take(Heal);
        AssertRefused(run, FireballDamage);

        run.Take(Fireball);
        Assert.True(run.CanTake(FireballDamage));
        run.Take(FireballDamage);
        Assert.Equal(1, run.TimesTaken(FireballDamage.Id));
    }

    [Fact]
    public void SlotOf_FindsActiveById()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        run.Take(Heal);
        run.Take(CritChance);

        Assert.Equal(ActiveSlot.Q, run.SlotOf(Fireball.Id));
        Assert.Equal(ActiveSlot.E, run.SlotOf(Heal.Id));
        Assert.Null(run.SlotOf(IceWave.Id));
        Assert.Null(run.SlotOf(CritChance.Id));
    }

    [Fact]
    public void SlotOf_Null_Throws()
    {
        // Пустой слот не должен совпасть с null.
        var run = new RunAbilities();

        Assert.Throws<ArgumentNullException>(() => run.SlotOf(null!));
    }

    [Fact]
    public void CanTakeAndTake_Null_Throw()
    {
        var run = new RunAbilities();

        Assert.Throws<ArgumentNullException>(() => run.CanTake(null!));
        Assert.Throws<ArgumentNullException>(() => run.Take(null!));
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
        run.Take(Fireball);
        run.Take(FireballDamage);

        Assert.Equal([(CritChance, 1), (CritChance, 2), (Fireball, 1), (FireballDamage, 1)], events);
    }

    [Fact]
    public void Take_PassiveAndUpgrade_DoNotRaiseSlotFilled()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        int slotEvents = 0;
        run.SlotFilled += (_, _) => slotEvents++;

        run.Take(CritChance);
        run.Take(FireballDamage);

        Assert.Equal(0, slotEvents);
    }

    [Fact]
    public void SlotFilled_ReportsSlotAndAbility()
    {
        var run = new RunAbilities();
        var events = new List<(ActiveSlot Slot, AbilitySpec Spec)>();
        run.SlotFilled += (slot, spec) => events.Add((slot, spec));

        run.Take(Fireball);
        run.Take(CritChance);
        run.Take(Heal);

        Assert.Equal([(ActiveSlot.Q, Fireball), (ActiveSlot.E, Heal)], events);
    }

    [Fact]
    public void Events_ComeAfterStateIsUpdated_TakenFirst()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        var order = new List<string>();
        run.Taken += (spec, times) =>
        {
            order.Add("taken");
            Assert.Same(Heal, spec);
            Assert.Equal(1, times);
            Assert.Equal(1, run.TimesTaken(Heal.Id));
            Assert.Same(Heal, run.GetSlot(ActiveSlot.E));
        };
        run.SlotFilled += (slot, spec) =>
        {
            order.Add("slot");
            Assert.Equal(ActiveSlot.E, slot);
            Assert.Same(Heal, spec);
            Assert.Equal(1, run.TimesTaken(Heal.Id));
            Assert.Same(Heal, run.GetSlot(ActiveSlot.E));
        };

        run.Take(Heal);

        Assert.Equal(["taken", "slot"], order);
    }
}
