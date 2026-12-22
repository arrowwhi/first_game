using Game.Core.Stats;

namespace Game.Core.Tests.Stats;

public class StatRulesTests
{
    [Theory]
    [InlineData(StatId.MeleePower, StatId.Strength)]
    [InlineData(StatId.ShieldDurability, StatId.Strength)]
    [InlineData(StatId.RangedPower, StatId.Agility)]
    [InlineData(StatId.AttackSpeed, StatId.Agility)]
    [InlineData(StatId.MagicPower, StatId.Intelligence)]
    [InlineData(StatId.MaxMana, StatId.Intelligence)]
    [InlineData(StatId.ManaRegen, StatId.Intelligence)]
    [InlineData(StatId.BarrierCapacity, StatId.Intelligence)]
    [InlineData(StatId.MaxHealth, StatId.Endurance)]
    [InlineData(StatId.HealthRegen, StatId.Endurance)]
    public void Default_LinksDerivedToPrimary_AsInDesignTable(StatId derived, StatId primary)
    {
        DerivedStatRule rule = StatRules.Default.For(derived);

        Assert.Equal(primary, rule.Primary);
        Assert.True(rule.PerPoint > 0f);
    }

    [Theory]
    [InlineData(StatId.Armor)]
    [InlineData(StatId.MoveSpeed)]
    [InlineData(StatId.CritChance)]
    [InlineData(StatId.ExtraLives)]
    public void Default_UnlinkedDerivedHaveOnlyBase(StatId derived)
    {
        Assert.Null(StatRules.Default.For(derived).Primary);
    }

    [Fact]
    public void Constructor_RejectsPrimaryAsKey()
    {
        var derived = new Dictionary<StatId, DerivedStatRule> { [StatId.Strength] = new(1f) };

        Assert.Throws<ArgumentException>(() => new StatRules(derived));
    }

    [Fact]
    public void Constructor_RejectsLinkToDerived()
    {
        var derived = new Dictionary<StatId, DerivedStatRule> { [StatId.MaxHealth] = new(1f, StatId.Armor, 1f) };

        Assert.Throws<ArgumentException>(() => new StatRules(derived));
    }

    [Fact]
    public void For_UnlistedDerived_ReturnsZeroBaseWithoutLink()
    {
        var rules = new StatRules(new Dictionary<StatId, DerivedStatRule>());

        Assert.Equal(new DerivedStatRule(0f), rules.For(StatId.Armor));
    }

    [Fact]
    public void DerivedFrom_ListsLinkedDerivedInIdOrder_SkipsZeroPerPoint()
    {
        var rules = new StatRules(new Dictionary<StatId, DerivedStatRule>
        {
            [StatId.ShieldDurability] = new(0f, StatId.Strength, 2f),
            [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
            [StatId.Armor] = new(5f, StatId.Strength, 0f),
            [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        });

        Assert.Equal(new[] { StatId.MeleePower, StatId.ShieldDurability }, rules.DerivedFrom(StatId.Strength));
        Assert.Equal(new[] { StatId.MaxHealth }, rules.DerivedFrom(StatId.Endurance));
        Assert.Empty(rules.DerivedFrom(StatId.Agility));
    }

    [Fact]
    public void StatBlock_ExposesItsRules()
    {
        var rules = new StatRules(new Dictionary<StatId, DerivedStatRule>());

        Assert.Same(rules, new StatBlock(rules).Rules);
    }
}
