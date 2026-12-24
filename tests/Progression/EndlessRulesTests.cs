using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Rooms;

namespace Game.Core.Tests.Progression;

public class EndlessRulesTests
{
    private static readonly DifficultyRules Difficulty = new(
    [
        new TierSpec(1.5f, 1.25f, new Dictionary<Rarity, float> { [Rarity.Common] = 1f }),
        new TierSpec(3f, 2f, new Dictionary<Rarity, float> { [Rarity.Common] = 1f }),
    ]);

    private static readonly EndlessEnemySpec Minion = new("skeleton_minion", 2, 1, EndlessEnemyRole.Regular);
    private static readonly EndlessEnemySpec Rat = new("rat", 1, 1, EndlessEnemyRole.Regular);
    private static readonly EndlessEnemySpec Warrior = new("skeleton_warrior", 3, 1, EndlessEnemyRole.Regular);
    private static readonly EndlessEnemySpec Elite = new("skeleton_elite", 6, 5, EndlessEnemyRole.Elite);
    private static readonly EndlessEnemySpec Boss = new("skeleton_boss", 20, 10, EndlessEnemyRole.Boss);

    // Именованные аргументы: так видно, какое число что значит, как в designated initializers C++20.
    private static EndlessRulesSpec Spec(
        IReadOnlyList<EndlessEnemySpec>? enemies = null,
        int firstRoomBudget = 4,
        int budgetPerRoom = 2,
        int maxEnemiesPerRoom = 12,
        int bossPeriod = 10,
        int eliteFromDepth = 5,
        int roomsPerTier = 3,
        IReadOnlyList<float>? exitCountWeights = null) =>
        new(enemies ?? [Minion, Warrior, Rat, Elite, Boss],
            firstRoomBudget, budgetPerRoom, maxEnemiesPerRoom, bossPeriod, eliteFromDepth, roomsPerTier,
            healthGrowthPastLastTier: 1.05f, damageGrowthPastLastTier: 1.03f, groupDelay: 2f, spawnInterval: 0.5f,
            exitCountWeights: exitCountWeights ?? [1f, 2f, 1f]);

    private static EndlessRules Rules(EndlessRulesSpec? spec = null) => new(spec ?? Spec(), Difficulty);

    private static string SingleError(EndlessRulesSpec spec) => Assert.Single(Rules(spec).Validate());

    // ---------- Перечисление и данные ----------

    [Fact]
    public void Role_NumbersFixed()
    {
        Assert.Equal(1, (int)EndlessEnemyRole.Regular);
        Assert.Equal(2, (int)EndlessEnemyRole.Elite);
        Assert.Equal(3, (int)EndlessEnemyRole.Boss);
        Assert.Equal(3, Enum.GetValues<EndlessEnemyRole>().Length);
    }

    [Fact]
    public void Spec_CopiesLists()
    {
        var enemies = new List<EndlessEnemySpec> { Rat };
        var weights = new List<float> { 1f, 1f, 1f };
        var spec = new EndlessRulesSpec(enemies, 1, 1, 1, 0, 1, 1, 1f, 1f, 0f, 0f, weights);

        enemies.Add(Minion);
        weights[0] = 9f;

        Assert.Equal([Rat], spec.Enemies);
        Assert.Equal([1f, 1f, 1f], spec.ExitCountWeights);
    }

    [Fact]
    public void Constructor_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new EndlessRules(null!, Difficulty));
        Assert.Throws<ArgumentNullException>(() => new EndlessRules(Spec(), null!));
    }

    // ---------- Validate ----------

    [Fact]
    public void Validate_GoodData_NoErrors()
    {
        Assert.Empty(Rules().Validate());
        Assert.Empty(Rules(Spec(enemies: [Rat], bossPeriod: 0)).Validate());
    }

    [Fact]
    public void Validate_EmptyEnemies()
    {
        Assert.Contains("пуст", SingleError(Spec(enemies: [])));
    }

    [Fact]
    public void Validate_CostNotPositive()
    {
        Assert.Contains("цена 0", SingleError(Spec(enemies: [Rat, Elite with { Cost = 0 }, Boss])));
        Assert.Contains("цена -2", SingleError(Spec(enemies: [Rat, Elite with { Cost = -2 }, Boss])));
    }

    [Fact]
    public void Validate_MinDepthBelowOne()
    {
        Assert.Contains("меньше 1", SingleError(Spec(enemies: [Rat, Elite with { MinDepth = 0 }, Boss])));
    }

    [Fact]
    public void Validate_NoRegularFromDepthOne()
    {
        string error = SingleError(Spec(enemies: [Rat with { MinDepth = 2 }, Elite with { MinDepth = 1 }, Boss]));
        Assert.Contains("Нет обычного врага с глубины 1", error);
    }

    [Fact]
    public void Validate_FirstBudgetBelowCheapest()
    {
        // Самый дешёвый обычный с глубины 1 — Minion за 2: бюджета 1 на него не хватает.
        string error = SingleError(Spec(enemies: [Minion, Warrior, Elite, Boss], firstRoomBudget: 1));
        Assert.Contains("меньше цены самого дешёвого", error);
        Assert.Empty(Rules(Spec(enemies: [Minion, Warrior, Elite, Boss], firstRoomBudget: 2)).Validate());
    }

    [Fact]
    public void Validate_BudgetPerRoomNegative()
    {
        Assert.Contains("Прирост бюджета", SingleError(Spec(budgetPerRoom: -1)));
        Assert.Empty(Rules(Spec(budgetPerRoom: 0)).Validate());
    }

    [Fact]
    public void Validate_MaxEnemiesBelowOne()
    {
        Assert.Contains("Потолок врагов", SingleError(Spec(maxEnemiesPerRoom: 0)));
    }

    [Fact]
    public void Validate_RoomsPerTierBelowOne()
    {
        Assert.Contains("Комнат на ступень", SingleError(Spec(roomsPerTier: 0)));
    }

    [Fact]
    public void Validate_BossPeriodNegative()
    {
        Assert.Contains("Период босса -1", SingleError(Spec(bossPeriod: -1)));
    }

    [Fact]
    public void Validate_BossEnemyWithoutBossPeriod()
    {
        Assert.Contains("враг-босс", SingleError(Spec(bossPeriod: 0)));
    }

    [Fact]
    public void Validate_BossPeriodWithoutBossEnemy()
    {
        string error = SingleError(Spec(enemies: [Rat, Minion, Elite], bossPeriod: 10));
        Assert.Contains("врага-босса в списке нет", error);
    }

    public static TheoryData<float[]> BadExitWeights => new()
    {
        new float[0],
        new[] { 1f, 1f },
        new[] { 1f, 1f, 1f, 1f },
        new[] { 1f, -1f, 1f },
        new[] { float.NaN, 1f, 1f },
        new[] { 1f, 1f, float.PositiveInfinity },
        new[] { 0f, 0f, 0f },
    };

    [Theory]
    [MemberData(nameof(BadExitWeights))]
    public void Validate_ExitWeights_SameRulesAsRoomPlanner(float[] weights)
    {
        string error = SingleError(Spec(exitCountWeights: weights));
        Assert.Equal(Assert.Single(RoomPlanner.ValidateExitCountWeights(weights)), error);
    }

    [Fact]
    public void Validate_ExitWeightsWithZeros_Ok()
    {
        Assert.Empty(Rules(Spec(exitCountWeights: [0f, 3f, 0f])).Validate());
    }

    [Fact]
    public void BadData_MethodsThrowInvalidOperation()
    {
        EndlessRules rules = Rules(Spec(enemies: []));

        var e = Assert.Throws<InvalidOperationException>(() => rules.EncounterAt(1, new Random(1)));
        Assert.Contains("пуст", e.Message);
        Assert.Throws<InvalidOperationException>(() => rules.TierAt(1));
        Assert.Throws<InvalidOperationException>(() => rules.TierNumberAt(1));
        Assert.Throws<InvalidOperationException>(() => rules.ItemLevelAt(1));
        Assert.Throws<InvalidOperationException>(() => rules.BudgetAt(1));
        Assert.Throws<InvalidOperationException>(() => rules.IsBossRoom(1));
    }

    // ---------- Методы по глубине ----------

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(30)]
    public void EncounterAt_OneCheapestRegular_FirstTierMultipliers(int depth)
    {
        EncounterSpec encounter = Rules().EncounterAt(depth, new Random(1));

        EncounterGroup group = Assert.Single(encounter.Groups);
        Assert.Equal(Rat.EnemyId, group.EnemyId);
        Assert.Equal(1, group.Count);
        Assert.Equal(0f, group.StartDelay);
        Assert.Equal(0.5f, group.SpawnInterval);
        Assert.Equal(1.5f, encounter.HealthMultiplier);
        Assert.Equal(1.25f, encounter.DamageMultiplier);
        Assert.Equal(depth % 10 == 0, encounter.IsBoss);
    }

    [Fact]
    public void EncounterAt_CheapestOpenOnDepth()
    {
        // Крыса дешевле, но открывается с глубины 3: на глубинах 1–2 самый дешёвый открытый — Minion.
        EndlessRules rules = Rules(Spec(enemies: [Warrior, Minion, Rat with { MinDepth = 3 }], bossPeriod: 0));

        Assert.Equal(Minion.EnemyId, Assert.Single(rules.EncounterAt(2, new Random(1)).Groups).EnemyId);
        Assert.Equal(Rat.EnemyId, Assert.Single(rules.EncounterAt(3, new Random(1)).Groups).EnemyId);
    }

    [Fact]
    public void EncounterAt_BossRoom_IsBoss()
    {
        Assert.True(Rules().EncounterAt(10, new Random(1)).IsBoss);
        Assert.False(Rules().EncounterAt(9, new Random(1)).IsBoss);
    }

    [Fact]
    public void EncounterAt_NullRandom_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Rules().EncounterAt(1, null!));
    }

    [Fact]
    public void Tier_StubFirstTier()
    {
        EndlessRules rules = Rules();

        Assert.Same(Difficulty.Tier(1), rules.TierAt(7));
        Assert.Equal(1, rules.TierNumberAt(7));
        Assert.Equal(1, rules.ItemLevelAt(7));
    }

    [Fact]
    public void BudgetAt_GrowsByRoom()
    {
        EndlessRules rules = Rules(Spec(firstRoomBudget: 4, budgetPerRoom: 3));

        Assert.Equal(4, rules.BudgetAt(1));
        Assert.Equal(7, rules.BudgetAt(2));
        Assert.Equal(31, rules.BudgetAt(10));
        Assert.Equal(int.MaxValue, rules.BudgetAt(int.MaxValue));
    }

    [Fact]
    public void IsBossRoom_PeriodTen()
    {
        EndlessRules rules = Rules(Spec(bossPeriod: 10));

        Assert.Equal([10, 20, 30], Enumerable.Range(1, 30).Where(rules.IsBossRoom));
    }

    [Fact]
    public void IsBossRoom_PeriodZero_Never()
    {
        EndlessRules rules = Rules(Spec(enemies: [Rat, Minion], bossPeriod: 0));

        Assert.DoesNotContain(Enumerable.Range(1, 50), rules.IsBossRoom);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void DepthBelowOne_Throws(int depth)
    {
        EndlessRules rules = Rules();

        Assert.Throws<ArgumentOutOfRangeException>(() => rules.EncounterAt(depth, new Random(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.TierAt(depth));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.TierNumberAt(depth));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.ItemLevelAt(depth));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.BudgetAt(depth));
        Assert.Throws<ArgumentOutOfRangeException>(() => rules.IsBossRoom(depth));
    }
}
