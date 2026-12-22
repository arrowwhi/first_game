using Game.Core.Progression;
using Game.Core.Stats;

namespace Game.Core.Tests.Progression;

public class HeroLevelTests
{
    // Стоимость уровней: 1→2 — 100, 2→3 — 150, 3→4 — 200. Три очка за уровень.
    private static readonly LevelRules Rules = new(baseCost: 100, costPerLevel: 50, pointsPerLevel: 3,
        new Dictionary<StatId, float> { [StatId.Endurance] = 2f, [StatId.Strength] = 1f });

    // Здоровье = 100 + 10 за единицу Выносливости.
    private static readonly StatRules StatRules = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
    });

    [Fact]
    public void New_Level1_NoExperienceNoPoints()
    {
        var hero = new HeroLevel(Rules);

        Assert.Equal(1, hero.Level);
        Assert.Equal(0, hero.Experience);
        Assert.Equal(100, hero.ExperienceToNext);
        Assert.Equal(0, hero.UnspentPoints);
        Assert.All(hero.Allocated.Values, points => Assert.Equal(0, points));
        Assert.Equal(4, hero.Allocated.Count);
    }

    [Fact]
    public void AddExperience_ReturnsGainedLevels()
    {
        var hero = new HeroLevel(Rules);

        Assert.Equal(0, hero.AddExperience(0));
        Assert.Equal(0, hero.AddExperience(99));
        // 99 + 1 = 100: ровно стоимость уровня 1 → 2.
        Assert.Equal(1, hero.AddExperience(1));
        // С уровня 2: 150 за уровень 3, 200 за уровень 4, остаток 10.
        Assert.Equal(2, hero.AddExperience(360));
        Assert.Equal(4, hero.Level);
        Assert.Equal(10, hero.Experience);
    }

    [Fact]
    public void AddExperience_ReturnedLevels_MatchLeveledUpDelta()
    {
        var hero = new HeroLevel(Rules);
        int before = hero.Level;
        int reported = 0;
        hero.LeveledUp += level => reported = level;

        int gained = hero.AddExperience(260);

        Assert.Equal(hero.Level - before, gained);
        Assert.Equal(before + gained, reported);
        Assert.Equal(gained * Rules.PointsPerLevel, hero.UnspentPoints);
    }

    [Fact]
    public void AddExperience_BelowCost_NoLevel()
    {
        var hero = new HeroLevel(Rules);
        int levelUps = 0;
        hero.LeveledUp += _ => levelUps++;

        hero.AddExperience(99);

        Assert.Equal(1, hero.Level);
        Assert.Equal(99, hero.Experience);
        Assert.Equal(0, levelUps);
    }

    [Fact]
    public void AddExperience_ExactCost_LevelUp_ExperienceResets()
    {
        var hero = new HeroLevel(Rules);

        hero.AddExperience(100);

        Assert.Equal(2, hero.Level);
        Assert.Equal(0, hero.Experience);
        Assert.Equal(150, hero.ExperienceToNext);
        Assert.Equal(3, hero.UnspentPoints);
    }

    [Fact]
    public void AddExperience_Large_SeveralLevels_OneEventEach()
    {
        var hero = new HeroLevel(Rules);
        var levels = new List<int>();
        int experienceEvents = 0;
        int pointEvents = 0;
        hero.LeveledUp += levels.Add;
        hero.ExperienceChanged += () => experienceEvents++;
        hero.PointsChanged += () => pointEvents++;

        // 260 = 100 (1→2) + 150 (2→3) + 10 остатка.
        hero.AddExperience(260);

        Assert.Equal(3, hero.Level);
        Assert.Equal(10, hero.Experience);
        Assert.Equal(6, hero.UnspentPoints);
        Assert.Equal(new[] { 3 }, levels);
        Assert.Equal(1, experienceEvents);
        Assert.Equal(1, pointEvents);
    }

    [Fact]
    public void AddExperience_InParts_SameAsAtOnce()
    {
        var parts = new HeroLevel(Rules);
        parts.AddExperience(60);
        parts.AddExperience(60);
        parts.AddExperience(140);

        Assert.Equal(3, parts.Level);
        Assert.Equal(10, parts.Experience);
        Assert.Equal(6, parts.UnspentPoints);
    }

    [Fact]
    public void AddExperience_StateIsNewInsideEvents()
    {
        var hero = new HeroLevel(Rules);
        (int level, int experience, int points) seen = default;
        hero.LeveledUp += _ => seen = (hero.Level, hero.Experience, hero.UnspentPoints);

        hero.AddExperience(260);

        Assert.Equal((3, 10, 6), seen);
    }

    [Fact]
    public void AddExperience_Zero_NoEvents()
    {
        var hero = new HeroLevel(Rules);
        int events = 0;
        hero.ExperienceChanged += () => events++;

        hero.AddExperience(0);

        Assert.Equal(0, events);
    }

    [Fact]
    public void AddExperience_Negative_Throws()
    {
        var hero = new HeroLevel(Rules);

        Assert.Throws<ArgumentOutOfRangeException>(() => hero.AddExperience(-1));
        Assert.Equal(0, hero.Experience);
    }

    [Fact]
    public void TryAllocate_SpendsPoints()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);
        int events = 0;
        hero.PointsChanged += () => events++;

        Assert.True(hero.TryAllocate(StatId.Endurance, 2));
        Assert.True(hero.TryAllocate(StatId.Agility, 1));

        Assert.Equal(0, hero.UnspentPoints);
        Assert.Equal(2, hero.AllocatedTo(StatId.Endurance));
        Assert.Equal(1, hero.AllocatedTo(StatId.Agility));
        Assert.Equal(2, events);
    }

    [Fact]
    public void TryAllocate_MoreThanUnspent_Refused_NothingChanges()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);
        int events = 0;
        hero.PointsChanged += () => events++;

        Assert.False(hero.TryAllocate(StatId.Strength, 4));

        Assert.Equal(3, hero.UnspentPoints);
        Assert.Equal(0, hero.AllocatedTo(StatId.Strength));
        Assert.Equal(0, events);
    }

    [Fact]
    public void TryAllocate_Derived_Throws()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);

        var ex = Assert.Throws<ArgumentException>(() => hero.TryAllocate(StatId.MaxHealth, 1));
        Assert.Equal("primary", ex.ParamName);
        Assert.Equal(3, hero.UnspentPoints);
    }

    [Fact]
    public void TryAllocate_ZeroOrNegative_Throws()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);

        Assert.Throws<ArgumentOutOfRangeException>(() => hero.TryAllocate(StatId.Strength, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => hero.TryAllocate(StatId.Strength, -1));
    }

    [Fact]
    public void ResetAllocation_ReturnsAllPoints()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);
        hero.TryAllocate(StatId.Strength, 2);
        int events = 0;
        hero.PointsChanged += () => events++;

        Assert.Equal(2, hero.ResetAllocation());

        Assert.Equal(3, hero.UnspentPoints);
        Assert.Equal(0, hero.AllocatedTo(StatId.Strength));
        Assert.Equal(1, events);
        Assert.Equal(0, hero.ResetAllocation());
        Assert.Equal(1, events);
    }

    [Fact]
    public void ApplyTo_SetsStartingBasePlusPoints()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);
        hero.TryAllocate(StatId.Endurance, 3);
        var stats = new StatBlock(StatRules);

        hero.ApplyTo(stats);

        Assert.Equal(5f, stats.Get(StatId.Endurance));
        Assert.Equal(1f, stats.Get(StatId.Strength));
        Assert.Equal(0f, stats.Get(StatId.Agility));
        Assert.Equal(150f, stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void ApplyTo_Twice_SameValues()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);
        hero.TryAllocate(StatId.Endurance, 3);
        var stats = new StatBlock(StatRules);

        hero.ApplyTo(stats);
        int events = 0;
        stats.Changed += _ => events++;
        hero.ApplyTo(stats);

        Assert.Equal(5f, stats.Get(StatId.Endurance));
        Assert.Equal(150f, stats.Get(StatId.MaxHealth));
        Assert.Equal(0, events);
    }

    [Fact]
    public void ApplyTo_AfterAllocation_DerivedRecalculated()
    {
        var hero = new HeroLevel(Rules);
        hero.AddExperience(100);
        var stats = new StatBlock(StatRules);
        hero.ApplyTo(stats);
        Assert.Equal(120f, stats.Get(StatId.MaxHealth));

        hero.TryAllocate(StatId.Endurance, 1);
        hero.ApplyTo(stats);

        Assert.Equal(3f, stats.Get(StatId.Endurance));
        Assert.Equal(130f, stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void ApplyTo_KeepsItemModifiers()
    {
        var hero = new HeroLevel(Rules);
        var stats = new StatBlock(StatRules);
        var item = new object();
        stats.AddModifier(new Modifier(StatId.Endurance, ModifierKind.Flat, 4f, item));

        hero.ApplyTo(stats);
        hero.ApplyTo(stats);

        // База 2 из стартовых, +4 от предмета.
        Assert.Equal(6f, stats.Get(StatId.Endurance));
        Assert.Equal(160f, stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void ApplyTo_OneBatch_OneEventPerStat()
    {
        var hero = new HeroLevel(Rules);
        var stats = new StatBlock(StatRules);
        var changed = new List<StatId>();
        stats.Changed += changed.Add;

        hero.ApplyTo(stats);

        // Стартовые Выносливость 2 и Сила 1: меняются они и здоровье, по одному событию.
        Assert.Equal(new[] { StatId.MaxHealth, StatId.Strength, StatId.Endurance }, changed);
    }

    [Fact]
    public void FromState_RestoresEverything()
    {
        var hero = HeroLevel.FromState(Rules, level: 3, experience: 10, unspentPoints: 2,
            new Dictionary<StatId, int> { [StatId.Agility] = 4 });

        Assert.Equal(3, hero.Level);
        Assert.Equal(10, hero.Experience);
        Assert.Equal(200, hero.ExperienceToNext);
        Assert.Equal(2, hero.UnspentPoints);
        Assert.Equal(4, hero.AllocatedTo(StatId.Agility));
        Assert.Equal(0, hero.AllocatedTo(StatId.Strength));
    }

    [Fact]
    public void FromState_ThenAddExperience_Continues()
    {
        var hero = HeroLevel.FromState(Rules, 3, 10, 0, new Dictionary<StatId, int>());

        hero.AddExperience(190);

        Assert.Equal(4, hero.Level);
        Assert.Equal(0, hero.Experience);
        Assert.Equal(3, hero.UnspentPoints);
    }

    [Fact]
    public void FromState_ExperienceAboveCost_LevelsUpWithoutEvents()
    {
        // Сохранение со старого баланса: 120 опыта на уровне 1, а переход 1→2 теперь стоит 100.
        var hero = HeroLevel.FromState(Rules, 1, 120, 1, new Dictionary<StatId, int>());
        // FromState — фабрика: подписаться до её возврата нельзя, поэтому события, если бы они были,
        // ушли бы в пустоту. Проверяем, что и после подписки ничего не приходит задним числом.
        int events = 0;
        hero.LeveledUp += _ => events++;
        hero.ExperienceChanged += () => events++;
        hero.PointsChanged += () => events++;

        Assert.Equal(2, hero.Level);
        Assert.Equal(20, hero.Experience);
        Assert.Equal(150, hero.ExperienceToNext);
        Assert.Equal(4, hero.UnspentPoints);
        Assert.Equal(0, events);
    }

    [Fact]
    public void FromState_ExperienceForSeveralLevels_AllApplied()
    {
        // 380 = 150 (2→3) + 200 (3→4) + 30 остатка.
        var hero = HeroLevel.FromState(Rules, 2, 380, 0, new Dictionary<StatId, int> { [StatId.Strength] = 3 });

        Assert.Equal(4, hero.Level);
        Assert.Equal(30, hero.Experience);
        Assert.Equal(6, hero.UnspentPoints);
        Assert.Equal(3, hero.AllocatedTo(StatId.Strength));
    }

    [Fact]
    public void FromState_BadValues_Throw()
    {
        var none = new Dictionary<StatId, int>();

        Assert.Throws<ArgumentOutOfRangeException>(() => HeroLevel.FromState(Rules, 0, 0, 0, none));
        Assert.Throws<ArgumentOutOfRangeException>(() => HeroLevel.FromState(Rules, 1, -1, 0, none));
        Assert.Throws<ArgumentOutOfRangeException>(() => HeroLevel.FromState(Rules, 1, 0, -1, none));
        Assert.Throws<ArgumentException>(() =>
            HeroLevel.FromState(Rules, 1, 0, 0, new Dictionary<StatId, int> { [StatId.Armor] = 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HeroLevel.FromState(Rules, 1, 0, 0, new Dictionary<StatId, int> { [StatId.Strength] = -1 }));
    }

    [Fact]
    public void Allocated_IsReadOnlyView()
    {
        var hero = new HeroLevel(Rules);

        Assert.False(hero.Allocated is Dictionary<StatId, int>);
    }
}
