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
}
