using Game.Core.Stats;

namespace Game.Core.Tests.Stats;

public class StatBlockTests
{
    private static readonly object Item = new();

    // Несколько производных на каждую из трёх основных: проверяем, что соседи согласованы.
    private static readonly StatRules LinkedRules = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
        [StatId.ShieldDurability] = new(50f, StatId.Strength, 5f),
        [StatId.MagicPower] = new(0f, StatId.Intelligence, 0.03f),
        [StatId.MaxMana] = new(50f, StatId.Intelligence, 5f),
        [StatId.ManaRegen] = new(1f, StatId.Intelligence, 0.1f),
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        [StatId.HealthRegen] = new(0f, StatId.Endurance, 0.2f),
    });

    // Свои простые числа, чтобы тесты не зависели от черновых значений StatRules.Default.
    private static readonly StatRules Rules = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
        [StatId.ShieldDurability] = new(50f, StatId.Strength, 5f),
        [StatId.MoveSpeed] = new(6f),
    });

    [Fact]
    public void NewBlock_PrimariesAreZero_DerivedTakeBaseFromRules()
    {
        var block = new StatBlock(Rules);

        Assert.Equal(0f, block.Get(StatId.Strength));
        Assert.Equal(100f, block.Get(StatId.MaxHealth));
        Assert.Equal(6f, block.Get(StatId.MoveSpeed));
        Assert.Equal(0f, block.Get(StatId.Armor)); // в правилах не указана → 0
    }

    [Fact]
    public void SetBase_OnPrimary_RecalculatesDependentDerived()
    {
        var block = new StatBlock(Rules);

        block.SetBase(StatId.Endurance, 5f);

        Assert.Equal(150f, block.Get(StatId.MaxHealth));
    }

    [Fact]
    public void SetBase_OnDerived_Throws()
    {
        var block = new StatBlock(Rules);

        Assert.Throws<ArgumentException>(() => block.SetBase(StatId.MaxHealth, 10f));
    }

    [Fact]
    public void GetBase_Primary_IsSetBaseValue_WithoutModifiers()
    {
        var block = new StatBlock(Rules);
        block.SetBase(StatId.Strength, 10f);
        block.AddModifier(new Modifier(StatId.Strength, ModifierKind.Flat, 5f, Item));

        Assert.Equal(10f, block.GetBase(StatId.Strength));
        Assert.Equal(15f, block.Get(StatId.Strength));
    }

    [Fact]
    public void GetBase_Derived_IsFromRules_WithoutOwnModifiers()
    {
        var block = new StatBlock(Rules);
        block.SetBase(StatId.Endurance, 3f);
        block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Flat, 20f, Item));

        // База 100 + 3 × 10 = 130; модификатор +20 только в итоге.
        Assert.Equal(130f, block.GetBase(StatId.MaxHealth), 4);
        Assert.Equal(150f, block.Get(StatId.MaxHealth), 4);
    }

    [Fact]
    public void GetBase_Derived_FollowsPrimaryTotal_IncludingPrimaryModifiers()
    {
        var block = new StatBlock(Rules);
        block.SetBase(StatId.Strength, 10f);
        block.AddModifier(new Modifier(StatId.Strength, ModifierKind.Flat, 5f, Item));

        // База производной считается от итога основной (15), а не от её базы (10).
        Assert.Equal(125f, block.GetBase(StatId.ShieldDurability), 4);
    }

    [Fact]
    public void ModifierOnPrimary_RecalculatesAllDependentDerived()
    {
        var block = new StatBlock(Rules);
        block.SetBase(StatId.Strength, 10f);

        block.AddModifier(new Modifier(StatId.Strength, ModifierKind.Percent, 0.5f, Item));

        Assert.Equal(15f, block.Get(StatId.Strength), 4);
        Assert.Equal(0.3f, block.Get(StatId.MeleePower), 4);
        Assert.Equal(125f, block.Get(StatId.ShieldDurability), 4);
    }

    [Fact]
    public void ModifierOnDerived_SurvivesPrimaryChange()
    {
        var block = new StatBlock(Rules);
        block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Flat, 20f, Item));
        block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Percent, 0.1f, Item));

        block.SetBase(StatId.Endurance, 3f);

        // База 100 + 3 × 10 = 130; поверх (130 + 20) × 1,1 = 165.
        Assert.Equal(165f, block.Get(StatId.MaxHealth), 4);
    }

    [Fact]
    public void RemoveBySource_RemovesFromAllStats()
    {
        var block = new StatBlock(Rules);
        var other = new object();
        block.AddModifier(new Modifier(StatId.Endurance, ModifierKind.Flat, 2f, Item));
        block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Flat, 20f, Item));
        block.AddModifier(new Modifier(StatId.Armor, ModifierKind.Flat, 5f, other));

        int removed = block.RemoveBySource(Item);

        Assert.Equal(2, removed);
        Assert.Equal(0f, block.Get(StatId.Endurance));
        Assert.Equal(100f, block.Get(StatId.MaxHealth));
        Assert.Equal(5f, block.Get(StatId.Armor));
    }

    [Fact]
    public void RemoveModifier_ReturnsWhetherItWasPresent()
    {
        var block = new StatBlock(Rules);
        var modifier = new Modifier(StatId.Armor, ModifierKind.Flat, 5f, Item);
        block.AddModifier(modifier);

        Assert.True(block.RemoveModifier(modifier));
        Assert.False(block.RemoveModifier(modifier));
        Assert.Equal(0f, block.Get(StatId.Armor));
    }

    [Fact]
    public void Changed_ReportsPrimaryAndItsDerived_ButNotUnrelated()
    {
        var block = new StatBlock(Rules);
        var changed = new List<StatId>();
        block.Changed += changed.Add;

        block.SetBase(StatId.Strength, 1f);

        Assert.Equal(
            new[] { StatId.Strength, StatId.MeleePower, StatId.ShieldDurability }.Order(),
            changed.Order());
    }

    public enum PrimaryChange
    {
        SetBase,
        Modifier,
    }

    [Theory]
    [InlineData(StatId.Strength, PrimaryChange.SetBase)]
    [InlineData(StatId.Strength, PrimaryChange.Modifier)]
    [InlineData(StatId.Intelligence, PrimaryChange.SetBase)]
    [InlineData(StatId.Intelligence, PrimaryChange.Modifier)]
    [InlineData(StatId.Endurance, PrimaryChange.SetBase)]
    [InlineData(StatId.Endurance, PrimaryChange.Modifier)]
    public void Changed_EverySubscriberSeesAllLinkedDerivedAlreadyUpdated(StatId primary, PrimaryChange how)
    {
        var block = new StatBlock(LinkedRules);
        StatId[] linked = Enum.GetValues<StatId>().Where(id => LinkedRules.For(id).Primary == primary).ToArray();
        Dictionary<StatId, float> expected = linked.ToDictionary(
            id => id,
            id => LinkedRules.For(id).Base + LinkedRules.For(id).PerPoint * 10f);

        var events = new List<StatId>();
        block.Changed += id =>
        {
            events.Add(id);
            // В обработчике любого события все соседние производные и сама основная уже новые.
            Assert.Equal(10f, block.Get(primary), 4);
            foreach (StatId derived in linked)
                Assert.Equal(expected[derived], block.Get(derived), 4);
        };

        if (how == PrimaryChange.SetBase)
            block.SetBase(primary, 10f);
        else
            block.AddModifier(new Modifier(primary, ModifierKind.Flat, 10f, Item));

        // Сперва все изменившиеся производные, основная последней.
        Assert.Equal(linked.Order(), events.Take(linked.Length).Order());
        Assert.Equal(primary, events[^1]);
        Assert.Equal(linked.Length + 1, events.Count);
    }

    [Fact]
    public void RemoveBySource_OnPrimaryAndDerived_SubscribersSeeOnlyFinalValues()
    {
        var block = new StatBlock(LinkedRules);
        block.SetBase(StatId.Strength, 10f);
        block.AddModifier(new Modifier(StatId.Strength, ModifierKind.Flat, 5f, Item));
        block.AddModifier(new Modifier(StatId.MeleePower, ModifierKind.Flat, 1f, Item));
        var events = new List<StatId>();
        block.Changed += id =>
        {
            events.Add(id);
            // Ни на одном событии модификатор предмета не должен ещё висеть на MeleePower.
            Assert.Equal(10f, block.Get(StatId.Strength), 4);
            Assert.Equal(0.2f, block.Get(StatId.MeleePower), 4);
            Assert.Equal(100f, block.Get(StatId.ShieldDurability), 4);
        };

        block.RemoveBySource(Item);

        Assert.Equal([StatId.MeleePower, StatId.ShieldDurability, StatId.Strength], events);
    }

    [Fact]
    public void Changed_DoesNotFire_ForStatWhoseValueReturnedWithinOneEdit()
    {
        var block = new StatBlock(LinkedRules);
        // +1 Силы даёт MeleePower +0,02, а −0,02 прямо на MeleePower это гасит.
        block.AddModifier(new Modifier(StatId.Strength, ModifierKind.Flat, 1f, Item));
        block.AddModifier(new Modifier(StatId.MeleePower, ModifierKind.Flat, -0.02f, Item));
        var events = new List<StatId>();
        block.Changed += events.Add;

        block.RemoveBySource(Item);

        Assert.DoesNotContain(StatId.MeleePower, events);
        Assert.Contains(StatId.Strength, events);
    }

    [Fact]
    public void Changed_DoesNotFire_WhenValueStaysTheSame()
    {
        var block = new StatBlock(Rules);
        block.SetBase(StatId.Endurance, 2f);
        var changed = new List<StatId>();
        block.Changed += changed.Add;

        block.SetBase(StatId.Endurance, 2f);
        block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Flat, 0f, Item));

        Assert.Empty(changed);
    }

    [Fact]
    public void Batch_OneEventPerStat_AfterWholeBatch_WithFinalValues()
    {
        var block = new StatBlock(Rules);
        var seen = new List<(StatId, float)>();
        block.Changed += id => seen.Add((id, block.Get(id)));
        var other = new object();

        block.Batch(() =>
        {
            block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Percent, 0.5f, Item));
            Assert.Empty(seen); // внутри пакета событий нет
            block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Flat, 10f, other));
            block.SetBase(StatId.Endurance, 1f);
        });

        // Здоровье: (100 + 10 за выносливость + 10) × 1,5 = 180, одним событием.
        Assert.Equal([(StatId.MaxHealth, 180f), (StatId.Endurance, 1f)], seen);
    }

    [Fact]
    public void Batch_ReplacingModifiers_HidesIntermediateValues()
    {
        var block = new StatBlock(Rules);
        block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Percent, 0.5f, Item));
        var values = new List<float>();
        block.Changed += id => values.Add(block.Get(id));
        var replacement = new object();

        block.Batch(() =>
        {
            block.RemoveBySource(Item);
            block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Percent, 0.5f, replacement));
            block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Flat, 10f, replacement));
        });

        Assert.Equal([165f], values);
    }

    [Fact]
    public void Batch_ValueReturnedToStart_NoEvent()
    {
        var block = new StatBlock(Rules);
        var events = new List<StatId>();
        block.Changed += events.Add;

        block.Batch(() =>
        {
            block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Flat, 10f, Item));
            block.RemoveBySource(Item);
        });

        Assert.Empty(events);
    }

    [Fact]
    public void Batch_Nested_EventsOnlyAfterOuter()
    {
        var block = new StatBlock(Rules);
        var events = new List<StatId>();
        block.Changed += events.Add;

        block.Batch(() =>
        {
            block.Batch(() => block.SetBase(StatId.Strength, 2f));
            Assert.Empty(events);
        });

        Assert.Equal([StatId.MeleePower, StatId.ShieldDurability, StatId.Strength], events);
    }

    [Fact]
    public void Batch_Throws_AppliedChangesStayAndAreReported()
    {
        var block = new StatBlock(Rules);
        var events = new List<StatId>();
        block.Changed += events.Add;

        Assert.Throws<InvalidOperationException>(() => block.Batch(() =>
        {
            block.SetBase(StatId.Endurance, 1f);
            throw new InvalidOperationException();
        }));

        Assert.Equal(1f, block.Get(StatId.Endurance));
        Assert.Equal([StatId.MaxHealth, StatId.Endurance], events);
    }

    [Fact]
    public void Batch_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new StatBlock(Rules).Batch(null!));
    }
}
