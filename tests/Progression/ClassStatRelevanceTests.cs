using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;

namespace Game.Core.Tests.Progression;

/// <summary>
/// Какие производные видит игрок при классе героя (DESIGN.md, 6.6): прочность щита — у класса со слотом щита,
/// прочность барьера — у класса, чей приём на ПКМ её читает, без класса — всё.
/// </summary>
public class ClassStatRelevanceTests
{
    // Классы как в данных игры: воин со щитом и блоком (приём своих характеристик не читает), лучник с перекатом,
    // маг с барьером (BarrierCapacity).
    private static readonly HeroClassSpec Warrior = new(HeroClass.Warrior, hasShieldSlot: true, []);
    private static readonly HeroClassSpec Archer = new(HeroClass.Archer, hasShieldSlot: false, []);
    private static readonly HeroClassSpec Mage =
        new(HeroClass.Mage, hasShieldSlot: false, [], moveStats: [StatId.BarrierCapacity]);

    // Связи как в data/stats/hero_stat_rules.tres: Сила — урон ближнего боя и прочность щита, Интеллект — мана,
    // её восстановление, сила магии и прочность барьера, Ловкость — дальний бой и скорость атаки.
    private static readonly StatRules Rules = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        [StatId.MaxMana] = new(50f, StatId.Intelligence, 5f),
        [StatId.ManaRegen] = new(1f, StatId.Intelligence, 0.1f),
        [StatId.MagicPower] = new(0f, StatId.Intelligence, 0.02f),
        [StatId.BarrierCapacity] = new(30f, StatId.Intelligence, 2f),
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
        [StatId.ShieldDurability] = new(30f, StatId.Strength, 2f),
        [StatId.RangedPower] = new(0f, StatId.Agility, 0.02f),
        [StatId.AttackSpeed] = new(1f, StatId.Agility, 0.01f),
    });

    private static IEnumerable<StatId> AllStats => Enum.GetValues<StatId>();

    // Всё, кроме названных: проверяет каждое StatId, а не только две строки, о которых речь.
    private static void AssertShownExcept(HeroClassSpec? heroClass, params StatId[] hidden)
    {
        foreach (StatId id in AllStats)
            Assert.True(ClassStatRelevance.IsShown(id, heroClass) == !hidden.Contains(id), $"{id} у {heroClass?.Class}");
    }

    [Fact]
    public void Warrior_SeesShield_NotBarrier() => AssertShownExcept(Warrior, StatId.BarrierCapacity);

    [Fact]
    public void Archer_SeesNeitherShieldNorBarrier() =>
        AssertShownExcept(Archer, StatId.ShieldDurability, StatId.BarrierCapacity);

    [Fact]
    public void Mage_SeesBarrier_NotShield() => AssertShownExcept(Mage, StatId.ShieldDurability);

    [Fact]
    public void NoClass_SeesEverything() => AssertShownExcept(null);

    [Fact]
    public void NewClassWithShieldAndBarrier_SeesBoth()
    {
        // Класс, которого нет в данных: решает не номер, а слот щита и характеристики приёма.
        var paladin = new HeroClassSpec(HeroClass.Archer, hasShieldSlot: true, [], moveStats: [StatId.BarrierCapacity]);

        AssertShownExcept(paladin);
    }

    [Fact]
    public void MoveReadingShieldDurability_ShowsItWithoutShieldSlot()
    {
        // Приём без щита-предмета, который всё же читает прочность щита: строка видна по приёму.
        var spec = new HeroClassSpec(HeroClass.Mage, hasShieldSlot: false, [], moveStats: [StatId.ShieldDurability]);

        AssertShownExcept(spec, StatId.BarrierCapacity);
    }

    [Fact]
    public void ShownDerivedFrom_FiltersByClass_KeepsOrder()
    {
        Assert.Equal([StatId.MeleePower, StatId.ShieldDurability], ClassStatRelevance.ShownDerivedFrom(Rules, StatId.Strength, Warrior));
        Assert.Equal([StatId.MeleePower], ClassStatRelevance.ShownDerivedFrom(Rules, StatId.Strength, Mage));
        Assert.Equal([StatId.MaxMana, StatId.ManaRegen, StatId.MagicPower],
            ClassStatRelevance.ShownDerivedFrom(Rules, StatId.Intelligence, Warrior));
        Assert.Equal([StatId.MaxMana, StatId.ManaRegen, StatId.MagicPower, StatId.BarrierCapacity],
            ClassStatRelevance.ShownDerivedFrom(Rules, StatId.Intelligence, Mage));
        Assert.Equal([StatId.MaxMana, StatId.ManaRegen, StatId.MagicPower, StatId.BarrierCapacity],
            ClassStatRelevance.ShownDerivedFrom(Rules, StatId.Intelligence, null));
        Assert.Equal([StatId.AttackSpeed, StatId.RangedPower], ClassStatRelevance.ShownDerivedFrom(Rules, StatId.Agility, Archer));
    }

    [Fact]
    public void ShownDerivedFrom_AllLinksClassBound_IsEmpty()
    {
        // Основная, которая растит только прочность щита: лучнику она ничего не даёт, воину — даёт.
        var rules = new StatRules(new Dictionary<StatId, DerivedStatRule>
        {
            [StatId.ShieldDurability] = new(30f, StatId.Strength, 2f),
        });

        Assert.Empty(ClassStatRelevance.ShownDerivedFrom(rules, StatId.Strength, Archer));
        Assert.Equal([StatId.ShieldDurability], ClassStatRelevance.ShownDerivedFrom(rules, StatId.Strength, Warrior));
        Assert.Equal([StatId.ShieldDurability], rules.DerivedFrom(StatId.Strength));
    }

    [Fact]
    public void MoveStats_CopiedWithoutRepeats_PrimaryRefused()
    {
        var stats = new List<StatId> { StatId.BarrierCapacity, StatId.BarrierCapacity };
        var spec = new HeroClassSpec(HeroClass.Mage, false, [], moveStats: stats);
        stats.Add(StatId.ShieldDurability);

        Assert.Equal([StatId.BarrierCapacity], spec.MoveStats);
        Assert.Empty(Warrior.MoveStats);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HeroClassSpec(HeroClass.Mage, false, [], moveStats: [StatId.Intelligence]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HeroClassSpec(HeroClass.Mage, false, [], moveStats: [(StatId)999]));
    }

    [Fact]
    public void Profile_ClassSpec_FollowsClass_NullWithoutClasses()
    {
        var levels = new LevelRules(100, 50, 3, new Dictionary<StatId, float>());
        var difficulty = new DifficultyRules([new TierSpec(1, 1, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })]);
        var withClasses = new ProfileRules(Rules, levels, difficulty, 5, [Warrior, Archer, Mage], HeroClass.Mage, 0.7f);
        var noClasses = new ProfileRules(Rules, levels, difficulty, 5);

        Assert.Same(Mage, new HeroProfile(withClasses).ClassSpec);
        Assert.Null(new HeroProfile(noClasses).ClassSpec);
    }
}
