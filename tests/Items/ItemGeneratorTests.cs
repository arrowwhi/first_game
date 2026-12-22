using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Tests.Items;

public class ItemGeneratorTests
{
    private const int Seed = 12345;

    private static readonly AffixSpec[] Pool =
    [
        new("strength", StatId.Strength, ModifierKind.Flat, 2f, 4f),
        new("agility", StatId.Agility, ModifierKind.Flat, 2f, 4f),
        new("max_health", StatId.MaxHealth, ModifierKind.Flat, 10f, 20f),
        new("crit_chance", StatId.CritChance, ModifierKind.Flat, 0.01f, 0.03f),
        new("move_speed", StatId.MoveSpeed, ModifierKind.Percent, 0.05f, 0.1f),
    ];

    [Theory]
    [InlineData(Rarity.Common, 0)]
    [InlineData(Rarity.Uncommon, 1)]
    [InlineData(Rarity.Rare, 2)]
    [InlineData(Rarity.Epic, 3)]
    public void Generate_AffixCountByRarity(Rarity rarity, int expected)
    {
        ItemInstance item = ItemGenerator.Generate(TestItems.Sword, 1, rarity, Pool, new Random(Seed));

        Assert.Equal(expected, item.Affixes.Count);
        Assert.Equal(rarity, item.Rarity);
        Assert.Equal(1, item.Level);
        Assert.Same(TestItems.Sword, item.Base);
    }

    [Fact]
    public void Generate_NoRepeats_AcrossManyRolls()
    {
        var rng = new Random(Seed);
        for (int i = 0; i < 500; i++)
        {
            ItemInstance item = ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Epic, Pool, rng);

            Assert.Equal(3, item.Affixes.Select(a => a.AffixId).Distinct().Count());
        }
    }

    [Fact]
    public void Generate_EveryAffixCanDrop()
    {
        var rng = new Random(Seed);
        var seen = new HashSet<string>();
        for (int i = 0; i < 200; i++)
        {
            foreach (AffixRoll roll in ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Uncommon, Pool, rng).Affixes)
                seen.Add(roll.AffixId);
        }

        Assert.Equal(Pool.Select(a => a.Id).Order(), seen.Order());
    }

    [Fact]
    public void Generate_PoolSmallerThanRarity_AllDrop()
    {
        AffixSpec[] small = [Pool[0], Pool[1]];

        ItemInstance item = ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Epic, small, new Random(Seed));

        Assert.Equal(new[] { "agility", "strength" }, item.Affixes.Select(a => a.AffixId).Order());
    }

    [Fact]
    public void Generate_EmptyPool_NoAffixes()
    {
        ItemInstance item = ItemGenerator.Generate(TestItems.Amulet, 1, Rarity.Epic, [], new Random(Seed));

        Assert.Empty(item.Affixes);
    }

    [Fact]
    public void Generate_AffixKeepsStatAndKind()
    {
        AffixSpec spec = Pool[4];

        AffixRoll roll = Assert.Single(
            ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Uncommon, [spec], new Random(Seed)).Affixes);

        Assert.Equal(spec.Id, roll.AffixId);
        Assert.Equal(spec.Stat, roll.Stat);
        Assert.Equal(spec.Kind, roll.Kind);
    }

    [Fact]
    public void Generate_ValuesInRange_ScaledByLevel()
    {
        // Рост базы 0,1, уровень 5 → множитель 1,4. Диапазон силы [2, 4] → [2,8; 5,6].
        const float factor = 1.4f;
        AffixSpec spec = Pool[0];
        var rng = new Random(Seed);
        var values = new List<float>();
        for (int i = 0; i < 500; i++)
        {
            ItemInstance item = ItemGenerator.Generate(TestItems.Sword, 5, Rarity.Uncommon, [spec], rng);
            values.Add(Assert.Single(item.Affixes).Value);
        }

        Assert.All(values, v => Assert.InRange(v, spec.Min * factor - 0.0001f, spec.Max * factor + 0.0001f));
        // Равномерно: значения есть и в нижней, и в верхней половине диапазона.
        float middle = (spec.Min + spec.Max) / 2f * factor;
        Assert.Contains(values, v => v < middle);
        Assert.Contains(values, v => v > middle);
    }

    [Fact]
    public void Generate_MinEqualsMax_ExactScaledValue()
    {
        var fixedSpec = new AffixSpec("armor", StatId.Armor, ModifierKind.Flat, 5f, 5f);

        ItemInstance item = ItemGenerator.Generate(TestItems.Sword, 3, Rarity.Uncommon, [fixedSpec], new Random(Seed));

        Assert.Equal(6f, Assert.Single(item.Affixes).Value, 0.0001f);
    }

    [Fact]
    public void Generate_SameSeed_SameItem()
    {
        ItemInstance a = ItemGenerator.Generate(TestItems.Chest, 4, Rarity.Epic, Pool, new Random(Seed));
        ItemInstance b = ItemGenerator.Generate(TestItems.Chest, 4, Rarity.Epic, Pool, new Random(Seed));

        // AffixRoll — record: Equal сравнивает списки поэлементно по значению полей.
        Assert.Equal(a.Affixes, b.Affixes);
        Assert.Equal(a.Armor, b.Armor);
        Assert.NotSame(a, b);
    }

    [Fact]
    public void Generate_DoesNotChangeCallerPool()
    {
        var pool = Pool.ToList();

        ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Epic, pool, new Random(Seed));

        Assert.Equal(Pool, pool);
    }

    [Fact]
    public void Generate_LevelBelowOne_Throws()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemGenerator.Generate(TestItems.Sword, 0, Rarity.Common, Pool, new Random(Seed)));
        Assert.Equal("level", ex.ParamName);
    }

    [Fact]
    public void Generate_DuplicateIdInPool_Throws()
    {
        var copy = new AffixSpec("strength", StatId.Strength, ModifierKind.Percent, 0.1f, 0.2f);

        var ex = Assert.Throws<ArgumentException>(() =>
            ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Common, [Pool[0], copy], new Random(Seed)));
        Assert.Equal("affixPool", ex.ParamName);
    }

    [Fact]
    public void Generate_OtherBadInput_Throws()
    {
        var rarity = Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemGenerator.Generate(TestItems.Sword, 1, (Rarity)99, Pool, new Random(Seed)));
        Assert.Equal("rarity", rarity.ParamName);

        var nullElement = Assert.Throws<ArgumentNullException>(() =>
            ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Rare, [Pool[0], null!], new Random(Seed)));
        Assert.Equal("affixPool", nullElement.ParamName);

        Assert.Throws<ArgumentNullException>(() => ItemGenerator.Generate(null!, 1, Rarity.Common, Pool, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Common, null!, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.Generate(TestItems.Sword, 1, Rarity.Common, Pool, null!));
    }

    [Fact]
    public void RollRarity_AllWeightOnOne_AlwaysThatOne()
    {
        var weights = new Dictionary<Rarity, float> { [Rarity.Common] = 0f, [Rarity.Rare] = 3f };
        var rng = new Random(Seed);

        for (int i = 0; i < 200; i++)
            Assert.Equal(Rarity.Rare, ItemGenerator.RollRarity(weights, rng));
    }

    [Fact]
    public void RollRarity_FrequenciesFollowWeights()
    {
        var weights = new Dictionary<Rarity, float>
        {
            [Rarity.Common] = 70f,
            [Rarity.Uncommon] = 20f,
            [Rarity.Rare] = 8f,
            [Rarity.Epic] = 2f,
        };
        const int rolls = 20000;
        var rng = new Random(Seed);
        var counts = new Dictionary<Rarity, int>();
        for (int i = 0; i < rolls; i++)
        {
            Rarity r = ItemGenerator.RollRarity(weights, rng);
            counts[r] = counts.GetValueOrDefault(r) + 1;
        }

        foreach ((Rarity rarity, float weight) in weights)
            Assert.InRange(counts.GetValueOrDefault(rarity) / (double)rolls, weight / 100.0 - 0.015, weight / 100.0 + 0.015);
    }

    [Fact]
    public void RollRarity_SameSeed_SameSequence()
    {
        var weights = new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Epic] = 1f };
        var a = new Random(Seed);
        var b = new Random(Seed);

        for (int i = 0; i < 50; i++)
            Assert.Equal(ItemGenerator.RollRarity(weights, a), ItemGenerator.RollRarity(weights, b));
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void RollRarity_BadWeight_Throws(float bad)
    {
        var weights = new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Rare] = bad };

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => ItemGenerator.RollRarity(weights, new Random(Seed)));
        Assert.Equal("weights", ex.ParamName);
    }

    [Fact]
    public void RollRarity_AllZeroOrEmpty_Throws()
    {
        var zero = new Dictionary<Rarity, float> { [Rarity.Common] = 0f, [Rarity.Epic] = 0f };

        Assert.Equal("weights", Assert.Throws<ArgumentException>(() =>
            ItemGenerator.RollRarity(zero, new Random(Seed))).ParamName);
        Assert.Equal("weights", Assert.Throws<ArgumentException>(() =>
            ItemGenerator.RollRarity(new Dictionary<Rarity, float>(), new Random(Seed))).ParamName);
    }

    [Fact]
    public void RollRarity_UnknownRarityOrNull_Throws()
    {
        var unknown = new Dictionary<Rarity, float> { [(Rarity)99] = 1f };

        Assert.Throws<ArgumentOutOfRangeException>(() => ItemGenerator.RollRarity(unknown, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.RollRarity(null!, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.RollRarity(unknown, null!));
    }

    // ---------- Пол редкости ступени: «лучшая из двух» ----------

    // Веса таблиц добычи и полов ступеней 1–5 — копия data/loot/*.tres и data/difficulty/difficulty_rules.tres
    // (шаг 11, черновик баланса). Тест проверяет правило, а не данные: при смене чисел в .tres его менять не обязательно.
    private static readonly Dictionary<Rarity, float> CommonTable = Weights(80f, 17f, 3f, 0f);
    private static readonly Dictionary<Rarity, float> EliteTable = Weights(30f, 45f, 20f, 5f);
    private static readonly Dictionary<Rarity, float> BossTable = Weights(0f, 30f, 50f, 20f);

    private static readonly Dictionary<Rarity, float>[] TierFloors =
    [
        Weights(100f, 0f, 0f, 0f),
        Weights(70f, 25f, 5f, 0f),
        Weights(45f, 38f, 15f, 2f),
        Weights(28f, 43f, 25f, 4f),
        Weights(15f, 43f, 36f, 6f),
    ];

    private static Dictionary<Rarity, float> Weights(float common, float uncommon, float rare, float epic) => new()
    {
        [Rarity.Common] = common,
        [Rarity.Uncommon] = uncommon,
        [Rarity.Rare] = rare,
        [Rarity.Epic] = epic,
    };

    // F(r): доля весов редкостей не выше r.
    private static double Cdf(IReadOnlyDictionary<Rarity, float> weights, Rarity r)
    {
        double total = weights.Values.Sum(w => (double)w);
        return weights.Where(p => p.Key <= r).Sum(p => (double)p.Value) / total;
    }

    // Точная доля каждой редкости у max двух независимых бросков: P(R ≤ r) = Fтаблицы(r) × Fпола(r),
    // P(R = r) = P(R ≤ r) − P(R ≤ r − 1).
    private static Dictionary<Rarity, double> ExactShares(IReadOnlyDictionary<Rarity, float> table, IReadOnlyDictionary<Rarity, float> floor)
    {
        var shares = new Dictionary<Rarity, double>();
        double below = 0.0;
        foreach (Rarity r in Enum.GetValues<Rarity>())
        {
            double atMost = Cdf(table, r) * Cdf(floor, r);
            shares[r] = atMost - below;
            below = atMost;
        }

        return shares;
    }

    private static Dictionary<Rarity, double> RolledShares(IReadOnlyDictionary<Rarity, float> table, IReadOnlyDictionary<Rarity, float> floor, int rolls)
    {
        var rng = new Random(Seed);
        var counts = new Dictionary<Rarity, int>();
        for (int i = 0; i < rolls; i++)
        {
            Rarity r = ItemGenerator.RollRarityWithFloor(table, floor, rng);
            counts[r] = counts.GetValueOrDefault(r) + 1;
        }

        return Enum.GetValues<Rarity>().ToDictionary(r => r, r => counts.GetValueOrDefault(r) / (double)rolls);
    }

    [Fact]
    public void RollRarityWithFloor_CommonOnlyFloor_SameAsRollRarity_SameRngUse()
    {
        // Пол ступени 1 ничего не меняет: та же последовательность и тот же расход генератора, что без пола.
        var a = new Random(Seed);
        var b = new Random(Seed);
        for (int i = 0; i < 2000; i++)
            Assert.Equal(ItemGenerator.RollRarity(EliteTable, a), ItemGenerator.RollRarityWithFloor(EliteTable, TierFloors[0], b));

        Assert.Equal(a.Next(), b.Next());
    }

    [Fact]
    public void RollRarityWithFloor_NeverBelowTableRoll()
    {
        // Бросок таблицы идёт первым: с одним зерном итог не ниже того, что дала бы одна таблица.
        for (int seed = 0; seed < 2000; seed++)
        {
            Rarity table = ItemGenerator.RollRarity(CommonTable, new Random(seed));
            Rarity raised = ItemGenerator.RollRarityWithFloor(CommonTable, TierFloors[4], new Random(seed));
            Assert.True(raised >= table, $"зерно {seed}: {raised} ниже {table}");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void RollRarityWithFloor_FrequenciesMatchProductOfCdfs(int tier)
    {
        const int rolls = 20000;
        foreach (Dictionary<Rarity, float> table in new[] { CommonTable, EliteTable, BossTable })
        {
            Dictionary<Rarity, double> exact = ExactShares(table, TierFloors[tier - 1]);
            Dictionary<Rarity, double> rolled = RolledShares(table, TierFloors[tier - 1], rolls);
            foreach (Rarity r in Enum.GetValues<Rarity>())
                Assert.InRange(rolled[r], exact[r] - 0.015, exact[r] + 0.015);
        }
    }

    [Fact]
    public void RollRarityWithFloor_ExactShares_KnownValues()
    {
        // Ступень 1: доли таблицы как есть (80/17/3/0 у обычного). Ступень 5, обычный враг:
        // F = 0,80 × 0,15 = 0,12; 0,97 × 0,58 = 0,5626; 1 × 0,94 = 0,94; 1 → 12 / 44,26 / 37,74 / 6 %.
        Dictionary<Rarity, double> t1 = ExactShares(CommonTable, TierFloors[0]);
        Assert.Equal(0.80, t1[Rarity.Common], 6);
        Assert.Equal(0.17, t1[Rarity.Uncommon], 6);
        Assert.Equal(0.03, t1[Rarity.Rare], 6);
        Assert.Equal(0.00, t1[Rarity.Epic], 6);

        Dictionary<Rarity, double> t5 = ExactShares(CommonTable, TierFloors[4]);
        Assert.Equal(0.12, t5[Rarity.Common], 6);
        Assert.Equal(0.4426, t5[Rarity.Uncommon], 6);
        Assert.Equal(0.3774, t5[Rarity.Rare], 6);
        Assert.Equal(0.06, t5[Rarity.Epic], 6);
    }

    [Fact]
    public void RollRarityWithFloor_EliteAndBossNotWorseThanCommon_OnEveryTier()
    {
        // Стохастическое доминирование: на каждой ступени P(итог ≤ r) у элиты и босса не больше, чем у обычного,
        // и точно (по формуле), и по броскам (с допуском на случайность).
        const int rolls = 20000;
        foreach (Dictionary<Rarity, float> floor in TierFloors)
        {
            Dictionary<Rarity, double> common = RolledShares(CommonTable, floor, rolls);
            foreach (Dictionary<Rarity, float> better in new[] { EliteTable, BossTable })
            {
                Dictionary<Rarity, double> rolled = RolledShares(better, floor, rolls);
                double commonAtMost = 0.0;
                double betterAtMost = 0.0;
                foreach (Rarity r in Enum.GetValues<Rarity>())
                {
                    Assert.True(Cdf(better, r) * Cdf(floor, r) <= Cdf(CommonTable, r) * Cdf(floor, r) + 1e-12);
                    commonAtMost += common[r];
                    betterAtMost += rolled[r];
                    Assert.True(betterAtMost <= commonAtMost + 0.01, $"{r}: {betterAtMost} > {commonAtMost}");
                }
            }
        }
    }

    [Fact]
    public void RollRarityWithFloor_HigherTier_NotWorse()
    {
        // Полы ступеней растут: у каждой следующей P(пол ≤ r) не больше, чем у предыдущей.
        for (int tier = 1; tier < TierFloors.Length; tier++)
        {
            foreach (Rarity r in Enum.GetValues<Rarity>())
                Assert.True(Cdf(TierFloors[tier], r) <= Cdf(TierFloors[tier - 1], r), $"ступень {tier + 1}, {r}");
        }
    }

    [Fact]
    public void RaiseToFloor_FloorCannotRaise_NoRngUsed()
    {
        // Выпал эпический: пол выше подняться не может, генератор не тратится.
        var a = new Random(Seed);
        var b = new Random(Seed);

        Assert.Equal(Rarity.Epic, ItemGenerator.RaiseToFloor(Rarity.Epic, TierFloors[4], a));
        Assert.Equal(Rarity.Rare, ItemGenerator.RaiseToFloor(Rarity.Rare, TierFloors[1], a));
        Assert.Equal(b.Next(), a.Next());
    }

    [Fact]
    public void RaiseToFloor_FloorOnlyEpic_AlwaysEpic()
    {
        var rng = new Random(Seed);
        var epic = new Dictionary<Rarity, float> { [Rarity.Epic] = 1f };

        foreach (Rarity r in Enum.GetValues<Rarity>())
            Assert.Equal(Rarity.Epic, ItemGenerator.RaiseToFloor(r, epic, rng));
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void RollRarityWithFloor_BadFloorWeight_Throws(float bad)
    {
        var floor = new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Rare] = bad };

        Assert.Equal("floorWeights", Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemGenerator.RollRarityWithFloor(CommonTable, floor, new Random(Seed))).ParamName);
        // Проверка и без броска пола: выпавшая редкость уже эпическая.
        Assert.Equal("floorWeights", Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemGenerator.RaiseToFloor(Rarity.Epic, floor, new Random(Seed))).ParamName);
    }

    [Fact]
    public void RollRarityWithFloor_ZeroEmptyUnknownOrNull_Throws()
    {
        var zero = new Dictionary<Rarity, float> { [Rarity.Common] = 0f };
        var unknown = new Dictionary<Rarity, float> { [(Rarity)99] = 1f };

        Assert.Equal("floorWeights", Assert.Throws<ArgumentException>(() =>
            ItemGenerator.RollRarityWithFloor(CommonTable, zero, new Random(Seed))).ParamName);
        Assert.Equal("floorWeights", Assert.Throws<ArgumentException>(() =>
            ItemGenerator.RollRarityWithFloor(CommonTable, new Dictionary<Rarity, float>(), new Random(Seed))).ParamName);
        Assert.Equal("tableWeights", Assert.Throws<ArgumentException>(() =>
            ItemGenerator.RollRarityWithFloor(zero, CommonTable, new Random(Seed))).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => ItemGenerator.RollRarityWithFloor(CommonTable, unknown, new Random(Seed)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ItemGenerator.RaiseToFloor((Rarity)99, CommonTable, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.RollRarityWithFloor(null!, CommonTable, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.RollRarityWithFloor(CommonTable, null!, new Random(Seed)));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.RollRarityWithFloor(CommonTable, CommonTable, null!));
        Assert.Throws<ArgumentNullException>(() => ItemGenerator.RaiseToFloor(Rarity.Common, null!, new Random(Seed)));
    }
}
