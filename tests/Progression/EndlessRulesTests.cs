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
        float healthGrowth = 1.05f,
        float damageGrowth = 1.03f,
        float groupDelay = 2f,
        float spawnInterval = 0.5f,
        IReadOnlyList<float>? exitCountWeights = null) =>
        new(enemies ?? [Minion, Warrior, Rat, Elite, Boss],
            firstRoomBudget, budgetPerRoom, maxEnemiesPerRoom, bossPeriod, eliteFromDepth, roomsPerTier,
            healthGrowthPastLastTier: healthGrowth, damageGrowthPastLastTier: damageGrowth,
            groupDelay: groupDelay, spawnInterval: spawnInterval,
            exitCountWeights: exitCountWeights ?? [1f, 2f, 1f]);

    private static EndlessRules Rules(EndlessRulesSpec? spec = null, DifficultyRules? difficulty = null) =>
        new(spec ?? Spec(), difficulty ?? Difficulty);

    private static readonly Dictionary<Rarity, float> CommonOnly = new() { [Rarity.Common] = 1f };

    // Ступени только с множителями здоровья и урона; остальное — как у первой ступени.
    private static DifficultyRules Tiers(params (float Health, float Damage)[] tiers) =>
        new(tiers.Select(t => new TierSpec(t.Health, t.Damage, CommonOnly)));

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

    [Fact]
    public void Validate_EmptyEnemyId()
    {
        Assert.Contains("пустой Id", SingleError(Spec(enemies: [Rat, Minion with { EnemyId = " " }, Elite, Boss])));
        Assert.Contains("пустой Id", SingleError(Spec(enemies: [Rat, Minion with { EnemyId = null! }, Elite, Boss])));
    }

    [Fact]
    public void Validate_RepeatedEnemyId()
    {
        string error = SingleError(Spec(enemies: [Rat, Minion with { EnemyId = Rat.EnemyId }, Elite, Boss]));
        Assert.Contains("повторяется", error);
    }

    [Fact]
    public void Validate_RoleOutsideEnum()
    {
        string error = SingleError(Spec(enemies: [Rat, Elite with { Role = (EndlessEnemyRole)9 }, Boss]));
        Assert.Contains("неизвестная роль 9", error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Validate_EliteFromDepthBelowOne(int depth)
    {
        Assert.Contains("элиты", SingleError(Spec(eliteFromDepth: depth)));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validate_BadGroupDelay(float seconds)
    {
        Assert.Contains("Задержка между группами", SingleError(Spec(groupDelay: seconds)));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    public void Validate_BadSpawnInterval(float seconds)
    {
        Assert.Contains("Шаг появления", SingleError(Spec(spawnInterval: seconds)));
    }

    [Fact]
    public void Validate_ZeroDelays_Ok()
    {
        Assert.Empty(Rules(Spec(groupDelay: 0f, spawnInterval: 0f)).Validate());
    }

    [Theory]
    [InlineData(0.99f)]
    [InlineData(0f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validate_BadGrowth(float growth)
    {
        Assert.Contains("Рост здоровья", SingleError(Spec(healthGrowth: growth)));
        Assert.Contains("Рост урона", SingleError(Spec(damageGrowth: growth)));
    }

    [Fact]
    public void Validate_GrowthOne_Ok()
    {
        Assert.Empty(Rules(Spec(healthGrowth: 1f, damageGrowth: 1f)).Validate());
    }

    [Fact]
    public void Validate_TierHealthDecreasing()
    {
        string error = Assert.Single(Rules(difficulty: Tiers((1f, 1f), (2f, 1.5f), (1.8f, 2f))).Validate());
        Assert.Contains("здоровья ступени 3", error);
    }

    [Fact]
    public void Validate_TierDamageDecreasing()
    {
        string error = Assert.Single(Rules(difficulty: Tiers((1f, 1.2f), (2f, 1.1f))).Validate());
        Assert.Contains("урона ступени 2", error);
    }

    [Fact]
    public void Validate_EqualNeighbourTiers_Ok()
    {
        Assert.Empty(Rules(difficulty: Tiers((1f, 1f), (2f, 2f), (2f, 2f), (3f, 2f))).Validate());
    }

    [Fact]
    public void Validate_BossNotOpenByFirstBossRoom()
    {
        // Первая комната босса — 10-я, а босс открывается только с 11-й.
        string error = SingleError(Spec(enemies: [Rat, Elite, Boss with { MinDepth = 11 }], bossPeriod: 10));
        Assert.Contains("самый ранний босс", error);
        // Хватает одного раннего босса среди нескольких.
        var lateBoss = new EndlessEnemySpec("late_boss", 30, 40, EndlessEnemyRole.Boss);
        Assert.Empty(Rules(Spec(enemies: [Rat, Boss, lateBoss], bossPeriod: 10)).Validate());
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

    // ---------- Ступень по глубине ----------

    private const double Tolerance = 1e-5;

    [Fact]
    public void TierNumberAt_EveryRoomsPerTier_UpToMaxTier()
    {
        EndlessRules rules = Rules(Spec(roomsPerTier: 3));

        Assert.Equal([1, 1, 1, 2, 2, 2, 2], Enumerable.Range(1, 7).Select(rules.TierNumberAt));
        Assert.Equal(2, rules.TierNumberAt(1000));
        Assert.Equal(2, rules.TierNumberAt(int.MaxValue));
    }

    [Fact]
    public void ItemLevelAt_EqualsTierNumber()
    {
        EndlessRules rules = Rules(Spec(roomsPerTier: 2), Tiers((1f, 1f), (2f, 2f), (3f, 3f)));

        Assert.Equal([1, 1, 2, 2, 3, 3, 3], Enumerable.Range(1, 7).Select(rules.ItemLevelAt));
    }

    [Fact]
    public void TierAt_LinearInsideTier_ThenGrowthFromLastTierStart()
    {
        // Ступени 1.5/1.25 → 3/2, по 3 комнаты; последняя ступень начинается с 4-й комнаты.
        EndlessRules rules = Rules(Spec(roomsPerTier: 3, healthGrowth: 1.05f, damageGrowth: 1.03f));
        double[] health = [1.5, 2.0, 2.5, 3.0, 3.0 * 1.05, 3.0 * 1.05 * 1.05];
        double[] damage = [1.25, 1.5, 1.75, 2.0, 2.0 * 1.03, 2.0 * 1.03 * 1.03];

        for (int depth = 1; depth <= health.Length; depth++)
        {
            TierSpec tier = rules.TierAt(depth);
            Assert.Equal(health[depth - 1], tier.EnemyHealthMultiplier, Tolerance);
            Assert.Equal(damage[depth - 1], tier.EnemyDamageMultiplier, Tolerance);
        }
    }

    [Fact]
    public void TierAt_OneTier_GrowthFromFirstRoom()
    {
        EndlessRules rules = Rules(Spec(roomsPerTier: 5, healthGrowth: 1.1f), Tiers((2f, 1f)));

        Assert.Equal(2f, rules.TierAt(1).EnemyHealthMultiplier);
        Assert.Equal(2.0 * 1.1 * 1.1, rules.TierAt(3).EnemyHealthMultiplier, Tolerance);
    }

    [Fact]
    public void TierAt_GrowthOne_StaysAtLastTier()
    {
        EndlessRules rules = Rules(Spec(healthGrowth: 1f, damageGrowth: 1f));

        Assert.Equal(3f, rules.TierAt(500).EnemyHealthMultiplier);
        Assert.Equal(2f, rules.TierAt(int.MaxValue).EnemyDamageMultiplier);
    }

    [Theory]
    [InlineData(100_000)]
    [InlineData(int.MaxValue)]
    public void TierAt_HugeDepth_CappedAndFinite(int depth)
    {
        TierSpec tier = Rules(Spec(healthGrowth: 1.05f, damageGrowth: 1.03f)).TierAt(depth);

        Assert.Equal(EndlessRules.MaxEnemyMultiplier, tier.EnemyHealthMultiplier);
        Assert.Equal(EndlessRules.MaxEnemyMultiplier, tier.EnemyDamageMultiplier);
    }

    [Fact]
    public void TierAt_RarityExperienceGold_FromTierNumberWithoutSmoothing()
    {
        var first = new TierSpec(1f, 1f, CommonOnly, 1f, 1f);
        var second = new TierSpec(2f, 2f, new Dictionary<Rarity, float> { [Rarity.Rare] = 1f }, 1.5f, 2f);
        EndlessRules rules = Rules(Spec(roomsPerTier: 3), new DifficultyRules([first, second]));

        TierSpec late = rules.TierAt(3);
        TierSpec next = rules.TierAt(4);
        TierSpec deep = rules.TierAt(50);

        Assert.Equal(first.LootRarityWeights, late.LootRarityWeights);
        Assert.Equal((1f, 1f), (late.ExperienceMultiplier, late.GoldMultiplier));
        Assert.Equal(1.0 + 2.0 / 3.0, late.EnemyHealthMultiplier, Tolerance);
        Assert.Equal(second.LootRarityWeights, next.LootRarityWeights);
        Assert.Equal((1.5f, 2f), (next.ExperienceMultiplier, next.GoldMultiplier));
        Assert.Equal(second.LootRarityWeights, deep.LootRarityWeights);
        Assert.Equal((1.5f, 2f), (deep.ExperienceMultiplier, deep.GoldMultiplier));
    }

    // Наборы ступеней для проверки монотонности: одна ступень, пять, равные соседние.
    private static readonly Dictionary<string, DifficultyRules> TierSets = new()
    {
        ["one"] = Tiers((1.5f, 1.25f)),
        ["five"] = Tiers((1f, 1f), (1.5f, 1.2f), (2.5f, 1.6f), (4f, 2.2f), (6f, 3f)),
        ["equal"] = Tiers((1f, 1f), (2f, 2f), (2f, 2f), (3f, 2f)),
    };

    public static TheoryData<string, int, float> MonotonicCases()
    {
        var data = new TheoryData<string, int, float>();
        foreach (string set in TierSets.Keys)
        {
            foreach (int roomsPerTier in new[] { 1, 3, 7 })
            {
                data.Add(set, roomsPerTier, 1f);
                data.Add(set, roomsPerTier, 1.05f);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(MonotonicCases))]
    public void ByDepth_NeverDecreases_AndTierStartEqualsTier(string set, int roomsPerTier, float growth)
    {
        DifficultyRules difficulty = TierSets[set];
        EndlessRules rules = Rules(Spec(roomsPerTier: roomsPerTier, healthGrowth: growth, damageGrowth: growth), difficulty);
        TierSpec previous = rules.TierAt(1);
        int previousBudget = rules.BudgetAt(1);
        int previousNumber = rules.TierNumberAt(1);

        for (int depth = 1; depth <= 1000; depth++)
        {
            TierSpec tier = rules.TierAt(depth);
            int number = rules.TierNumberAt(depth);
            int budget = rules.BudgetAt(depth);

            Assert.True(tier.EnemyHealthMultiplier >= previous.EnemyHealthMultiplier, $"Здоровье убыло на глубине {depth}.");
            Assert.True(tier.EnemyDamageMultiplier >= previous.EnemyDamageMultiplier, $"Урон убыл на глубине {depth}.");
            Assert.True(budget >= previousBudget, $"Бюджет убыл на глубине {depth}.");
            Assert.InRange(number, previousNumber, difficulty.MaxTier);

            // Первая комната ступени (кроме последней с ростом — там тоже n = 0) даёт ровно множитель ступени.
            if ((depth - 1) % roomsPerTier == 0 && 1 + (depth - 1) / roomsPerTier <= difficulty.MaxTier)
            {
                TierSpec exact = difficulty.Tier(number);
                Assert.Equal(exact.EnemyHealthMultiplier, tier.EnemyHealthMultiplier);
                Assert.Equal(exact.EnemyDamageMultiplier, tier.EnemyDamageMultiplier);
            }

            previous = tier;
            previousBudget = budget;
            previousNumber = number;
        }
    }

    // ---------- Состав комнаты ----------

    private static readonly EndlessEnemySpec Archer = new("skeleton_archer", 3, 4, EndlessEnemyRole.Regular);
    private static readonly EndlessEnemySpec EliteMage = new("elite_mage", 8, 12, EndlessEnemyRole.Elite);
    private static readonly EndlessEnemySpec BossTwo = new("boss_two", 25, 20, EndlessEnemyRole.Boss);

    // Набор для проверок состава: элита открыта по MinDepth с 5, но EliteFromDepth = 7; второй босс с 20.
    private static EndlessRulesSpec MixSpec(int maxEnemiesPerRoom = 12) => Spec(
        enemies: [Rat, Minion, Warrior, Archer, Elite, EliteMage, Boss, BossTwo],
        firstRoomBudget: 4, budgetPerRoom: 2, maxEnemiesPerRoom: maxEnemiesPerRoom,
        bossPeriod: 10, eliteFromDepth: 7, groupDelay: 2f, spawnInterval: 0.5f);

    private static int CountOf(EncounterSpec encounter) => encounter.Groups.Sum(g => g.Count);

    private static int CostOf(EncounterSpec encounter, EndlessRulesSpec spec, Func<EndlessEnemySpec, bool> which) =>
        encounter.Groups.Sum(g =>
        {
            EndlessEnemySpec enemy = spec.Enemies.Single(e => e.EnemyId == g.EnemyId);
            return which(enemy) ? enemy.Cost * g.Count : 0;
        });

    [Fact]
    public void EncounterAt_ManyDepthsAndSeeds_RulesHold()
    {
        EndlessRulesSpec spec = MixSpec();
        EndlessRules rules = Rules(spec);
        Dictionary<string, EndlessEnemySpec> byId = spec.Enemies.ToDictionary(e => e.EnemyId);
        var seen = new HashSet<string>();

        for (int seed = 0; seed < 5; seed++)
        {
            var random = new Random(seed);
            for (int depth = 1; depth <= 300; depth++)
            {
                EncounterSpec encounter = rules.EncounterAt(depth, random);
                bool bossRoom = rules.IsBossRoom(depth);
                string where = $"Зерно {seed}, глубина {depth}";

                Assert.Equal(bossRoom, encounter.IsBoss);
                Assert.Equal(rules.TierAt(depth).EnemyHealthMultiplier, encounter.HealthMultiplier);
                Assert.Equal(rules.TierAt(depth).EnemyDamageMultiplier, encounter.DamageMultiplier);

                int count = CountOf(encounter);
                Assert.InRange(count, 1, spec.MaxEnemiesPerRoom);
                Assert.Equal(encounter.Groups.Count, encounter.Groups.Select(g => g.EnemyId).Distinct().Count());

                for (int i = 0; i < encounter.Groups.Count; i++)
                {
                    EncounterGroup group = encounter.Groups[i];
                    EndlessEnemySpec enemy = byId[group.EnemyId];
                    seen.Add(enemy.EnemyId);
                    Assert.True(group.Count >= 1, where);
                    Assert.Equal(i * spec.GroupDelay, group.StartDelay);
                    Assert.Equal(spec.SpawnInterval, group.SpawnInterval);
                    Assert.True(enemy.MinDepth <= depth, $"{where}: {enemy.EnemyId} ещё закрыт.");
                    Assert.False(enemy.Role == EndlessEnemyRole.Elite && depth < spec.EliteFromDepth, $"{where}: элита раньше срока.");
                }

                int bosses = encounter.Groups.Where(g => byId[g.EnemyId].Role == EndlessEnemyRole.Boss).Sum(g => g.Count);
                Assert.Equal(bossRoom ? 1 : 0, bosses);
                if (bossRoom)
                    Assert.Equal(EndlessEnemyRole.Boss, byId[encounter.Groups[0].EnemyId].Role);

                // Обычным и элите достаётся бюджет, а в комнате босса — его остаток.
                int bossCost = CostOf(encounter, spec, e => e.Role == EndlessEnemyRole.Boss);
                int allowance = bossRoom ? Math.Max(0, rules.BudgetAt(depth) - bossCost) : rules.BudgetAt(depth);
                int others = CostOf(encounter, spec, e => e.Role != EndlessEnemyRole.Boss);
                Assert.True(others <= allowance, $"{where}: цена {others} больше бюджета {allowance}.");

                // Набор жадный: если потолок не достигнут, остатка не хватает ни на кого из открытых.
                if (count < spec.MaxEnemiesPerRoom)
                {
                    int cheapestOpen = spec.Enemies
                        .Where(e => e.MinDepth <= depth && e.Role != EndlessEnemyRole.Boss
                            && (e.Role == EndlessEnemyRole.Regular || depth >= spec.EliteFromDepth))
                        .Min(e => e.Cost);
                    Assert.True(allowance - others < cheapestOpen, $"{where}: остаток {allowance - others} не потрачен.");
                }
            }
        }

        // Встретился каждый враг набора: проверки выше не прошли впустую.
        Assert.True(seen.SetEquals(byId.Keys), string.Join(", ", seen));
    }

    [Fact]
    public void EncounterAt_SameSeed_SameEncounters()
    {
        EndlessRules rules = Rules(MixSpec());
        var a = new Random(77);
        var b = new Random(77);

        for (int depth = 1; depth <= 100; depth++)
            Assert.Equal(rules.EncounterAt(depth, a).Groups, rules.EncounterAt(depth, b).Groups);
    }

    [Fact]
    public void EncounterAt_FirstRoom_BudgetSpentFully()
    {
        // Бюджет 4, самый дешёвый стоит 1: жадный набор тратит всё.
        EndlessRulesSpec spec = MixSpec();
        for (int seed = 0; seed < 50; seed++)
            Assert.Equal(4, CostOf(Rules(spec).EncounterAt(1, new Random(seed)), spec, _ => true));
    }

    [Fact]
    public void EncounterAt_MaxEnemiesCapsCount()
    {
        EndlessRules rules = Rules(MixSpec(maxEnemiesPerRoom: 3));

        Assert.Equal(3, CountOf(rules.EncounterAt(51, new Random(1))));
        // Босс входит в потолок: на 50-й комнате босс и двое рядом.
        EncounterSpec boss = rules.EncounterAt(50, new Random(1));
        Assert.True(boss.IsBoss);
        Assert.Equal(3, CountOf(boss));
    }

    [Fact]
    public void EncounterAt_BossRoom_MaxOne_OnlyBoss()
    {
        EncounterSpec encounter = Rules(MixSpec(maxEnemiesPerRoom: 1)).EncounterAt(10, new Random(1));

        EncounterGroup group = Assert.Single(encounter.Groups);
        Assert.Equal((Boss.EnemyId, 1, 0f), (group.EnemyId, group.Count, group.StartDelay));
    }

    [Fact]
    public void EncounterAt_BossCostsMoreThanBudget_OnlyBoss()
    {
        // Бюджет на 10-й комнате 4 + 0 × 9 = 4, босс стоит 20: остаток 0, рядом никого.
        EndlessRules rules = Rules(Spec(budgetPerRoom: 0));

        EncounterGroup group = Assert.Single(rules.EncounterAt(10, new Random(1)).Groups);
        Assert.Equal(Boss.EnemyId, group.EnemyId);
    }

    [Fact]
    public void EncounterAt_BossRoom_OthersTakeRemainder()
    {
        // Бюджет на 10-й комнате 4 + 2 × 9 = 22, босс 20: обычным достаются ровно 2.
        EndlessRulesSpec spec = Spec();
        EndlessRules rules = Rules(spec);

        for (int seed = 0; seed < 30; seed++)
        {
            EncounterSpec encounter = rules.EncounterAt(10, new Random(seed));
            Assert.Equal(Boss.EnemyId, encounter.Groups[0].EnemyId);
            Assert.Equal(2, CostOf(encounter, spec, e => e.Role != EndlessEnemyRole.Boss));
        }
    }

    [Fact]
    public void EncounterAt_AffordableChosenEqually()
    {
        // Два обычных по цене 1, бюджет на одного: каждый выпадает примерно в половине комнат.
        var mouse = new EndlessEnemySpec("mouse", 1, 1, EndlessEnemyRole.Regular);
        EndlessRules rules = Rules(Spec(enemies: [Rat, mouse], firstRoomBudget: 1, budgetPerRoom: 0, bossPeriod: 0));
        var random = new Random(5);
        const int n = 4_000;

        int rats = Enumerable.Range(0, n).Count(_ => Assert.Single(rules.EncounterAt(1, random).Groups).EnemyId == Rat.EnemyId);

        Assert.InRange(rats / (double)n, 0.46, 0.54);
    }

    [Fact]
    public void EncounterAt_SeveralBosses_ChosenAmongOpen()
    {
        EndlessRules rules = Rules(MixSpec());
        var atTen = new HashSet<string>();
        var atTwenty = new HashSet<string>();

        for (int seed = 0; seed < 100; seed++)
        {
            atTen.Add(rules.EncounterAt(10, new Random(seed)).Groups[0].EnemyId);
            atTwenty.Add(rules.EncounterAt(20, new Random(seed)).Groups[0].EnemyId);
        }

        Assert.Equal([Boss.EnemyId], atTen);
        Assert.Equal(new HashSet<string> { Boss.EnemyId, BossTwo.EnemyId }, atTwenty);
    }
}
