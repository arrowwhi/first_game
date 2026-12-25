using Game.Core.Rooms;

namespace Game.Core.Tests.Rooms;

public class RoomPlannerTests
{
    private static readonly float[] Weights = [1f, 1f, 1f];

    private static readonly RoomSpec Crypt = new("crypt_hall", RoomKind.Combat, 1f, 1);
    private static readonly RoomSpec Deep = new("deep_hall", RoomKind.Combat, 1f, 3);

    private static RoomPlanner Planner(params RoomSpec[] pool) => new(pool, Weights, new Random(1));

    private static RoomPlanner Planner(float[] exitWeights, int seed, params RoomSpec[] pool) =>
        new(pool, exitWeights, new Random(seed));

    // Комната «вручную»: нужна, чтобы задать выходы, а не тянуть их случайно.
    private static RoomPlan Manual(string roomId, DoorSide entry, params RoomExit[] exits) =>
        new(roomId, RoomKind.Combat, entry, exits);

    private static int ExitOrder(DoorSide side) => DoorSides.ExitSides.ToList().IndexOf(side);

    // Общие правила выходов любой комнаты: 1–3, не юг, не вход, без повторов, по порядку север, восток, запад.
    private static void AssertExitRules(RoomPlan plan)
    {
        int free = DoorSides.ExitSides.Count(side => side != plan.Entry);
        Assert.InRange(plan.Exits.Count, 1, Math.Min(3, free));
        Assert.DoesNotContain(plan.Exits, e => e.Side == DoorSide.South);
        Assert.DoesNotContain(plan.Exits, e => e.Side == plan.Entry);
        int[] order = plan.Exits.Select(e => ExitOrder(e.Side)).ToArray();
        Assert.Equal(order.OrderBy(i => i).Distinct(), order);
    }

    // ---------- Validate ----------

    [Fact]
    public void Validate_GoodData_NoErrors()
    {
        Assert.Empty(RoomPlanner.Validate([Crypt, Deep], Weights));
        Assert.Empty(RoomPlanner.Validate([Crypt], [0f, 0f, 2f]));
    }

    [Fact]
    public void Validate_EmptyPool()
    {
        string error = Assert.Single(RoomPlanner.Validate([], Weights));
        Assert.Contains("пуст", error);
    }

    [Fact]
    public void Validate_EmptyId()
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt, Crypt with { Id = " " }], Weights));
        Assert.Contains("пустой Id", error);
    }

    [Fact]
    public void Validate_RepeatedId()
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt, Deep with { Id = Crypt.Id }], Weights));
        Assert.Contains("повторяется", error);
    }

    [Fact]
    public void Validate_KindOutsideEnum()
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt, Deep with { Kind = (RoomKind)7 }], Weights));
        Assert.Contains("неизвестный вид 7", error);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validate_BadRoomWeight(float weight)
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt, Deep with { Weight = weight }], Weights));
        Assert.Contains("вес", error);
    }

    [Fact]
    public void Validate_MinDepthBelowOne()
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt, Deep with { MinDepth = 0 }], Weights));
        Assert.Contains("меньше 1", error);
    }

    [Fact]
    public void Validate_NoCombatRoomFromDepthOne()
    {
        // Боевая только с глубины 3 и босс с глубины 1: первую комнату взять неоткуда.
        string error = Assert.Single(RoomPlanner.Validate([Deep, new RoomSpec("boss_hall", RoomKind.Boss, 1f, 1)], Weights));
        Assert.Contains("боевой комнаты с глубины 1", error);
    }

    [Theory]
    [InlineData(new float[0])]
    [InlineData(new[] { 1f, 1f })]
    [InlineData(new[] { 1f, 1f, 1f, 1f })]
    public void Validate_ExitWeightsNotThree(float[] weights)
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt], weights));
        Assert.Contains("ровно 3", error);
    }

    [Theory]
    [InlineData(-0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validate_BadExitWeight(float weight)
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt], [1f, weight, 1f]));
        Assert.Contains("Вес числа выходов 2", error);
    }

    [Fact]
    public void Validate_AllExitWeightsZero()
    {
        string error = Assert.Single(RoomPlanner.Validate([Crypt], [0f, 0f, 0f]));
        Assert.Contains("нулевые", error);
    }

    [Fact]
    public void Validate_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => RoomPlanner.Validate(null!, Weights));
        Assert.Throws<ArgumentNullException>(() => RoomPlanner.Validate([Crypt], null!));
    }

    [Fact]
    public void Validate_WeightErrors_SameAsSharedCheck()
    {
        float[] bad = [1f, float.NaN, -1f];

        Assert.Equal(RoomPlanner.ValidateExitCountWeights(bad), RoomPlanner.Validate([Crypt], bad));
        Assert.Equal(2, RoomPlanner.ValidateExitCountWeights(bad).Count);
    }

    [Fact]
    public void ValidateExitCountWeights_Rules()
    {
        Assert.Empty(RoomPlanner.ValidateExitCountWeights([1f, 0f, 0f]));
        Assert.Contains("ровно 3", Assert.Single(RoomPlanner.ValidateExitCountWeights([1f, 1f])));
        Assert.Contains("Вес числа выходов 3", Assert.Single(RoomPlanner.ValidateExitCountWeights([1f, 1f, float.NegativeInfinity])));
        Assert.Contains("нулевые", Assert.Single(RoomPlanner.ValidateExitCountWeights([0f, 0f, 0f])));
        Assert.Throws<ArgumentNullException>(() => RoomPlanner.ValidateExitCountWeights(null!));
    }

    [Fact]
    public void Constructor_BadPool_ThrowsWithPoolParam()
    {
        var e = Assert.Throws<ArgumentException>(() => new RoomPlanner([Deep], Weights, new Random(1)));
        Assert.Equal("pool", e.ParamName);
        Assert.Contains("боевой комнаты с глубины 1", e.Message);
    }

    [Fact]
    public void Constructor_BadWeightsOnly_ThrowsWithWeightsParam()
    {
        var e = Assert.Throws<ArgumentException>(() => new RoomPlanner([Crypt], [0f, 0f, 0f], new Random(1)));
        Assert.Equal("exitCountWeights", e.ParamName);
        Assert.Contains("нулевые", e.Message);
    }

    [Fact]
    public void Constructor_BadPoolAndWeights_FirstGroupPool()
    {
        var e = Assert.Throws<ArgumentException>(() => new RoomPlanner([Deep], [0f, 0f, 0f], new Random(1)));
        Assert.Equal("pool", e.ParamName);
        Assert.Contains("боевой комнаты с глубины 1", e.Message);
        Assert.DoesNotContain("нулевые", e.Message);
    }

    [Fact]
    public void Constructor_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new RoomPlanner(null!, Weights, new Random(1)));
        Assert.Throws<ArgumentNullException>(() => new RoomPlanner([Crypt], null!, new Random(1)));
        Assert.Throws<ArgumentNullException>(() => new RoomPlanner([Crypt], Weights, null!));
    }

    [Fact]
    public void Constructor_CopiesPool()
    {
        var pool = new List<RoomSpec> { Crypt };
        RoomPlanner planner = new(pool, Weights, new Random(1));

        pool[0] = Deep;

        Assert.Equal(Crypt.Id, planner.First().RoomId);
    }

    // ---------- First ----------

    [Fact]
    public void First_SouthEntry_CombatFromDepthOne()
    {
        RoomPlan first = Planner(Deep, Crypt).First();

        Assert.Equal(Crypt.Id, first.RoomId);
        Assert.Equal(RoomKind.Combat, first.Kind);
        Assert.Equal(DoorSide.South, first.Entry);
        AssertExitRules(first);
        // За выходами глубина 2: Deep с глубины 3 ещё закрыт, остаётся Crypt — повтор разрешён, другой нет.
        Assert.All(first.Exits, e => Assert.Equal(Crypt.Id, e.RoomId));
        Assert.All(first.Exits, e => Assert.Equal(RoomKind.Combat, e.Kind));
    }

    [Fact]
    public void First_ThreeExits_OrderNorthEastWest()
    {
        RoomPlan first = Planner([0f, 0f, 1f], 5, Crypt).First();

        Assert.Equal([DoorSide.North, DoorSide.East, DoorSide.West], first.Exits.Select(e => e.Side));
    }

    [Fact]
    public void First_NextKindMissing_ExitRoomCombat()
    {
        RoomPlan first = Planner(Crypt).First(RoomKind.Boss);

        Assert.All(first.Exits, e => Assert.Equal(RoomKind.Combat, e.Kind));
        Assert.All(first.Exits, e => Assert.Equal(Crypt.Id, e.RoomId));
    }

    [Fact]
    public void First_NextKindInPool_ExitRoomOfThatKind()
    {
        var boss = new RoomSpec("boss_hall", RoomKind.Boss, 1f, 2);

        RoomPlan first = Planner(Crypt, boss).First(RoomKind.Boss);

        Assert.All(first.Exits, e => Assert.Equal((boss.Id, RoomKind.Boss), (e.RoomId, e.Kind)));
    }

    // ---------- Next ----------

    [Theory]
    [InlineData(DoorSide.North, DoorSide.South)]
    [InlineData(DoorSide.East, DoorSide.West)]
    [InlineData(DoorSide.West, DoorSide.East)]
    public void Next_EntryOppositeExit(DoorSide exitSide, DoorSide entry)
    {
        RoomPlanner planner = Planner(Weights, 3, Crypt);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South,
            new RoomExit(DoorSide.North, Crypt.Id, RoomKind.Combat),
            new RoomExit(DoorSide.East, Crypt.Id, RoomKind.Combat),
            new RoomExit(DoorSide.West, Crypt.Id, RoomKind.Combat));

        RoomPlan next = planner.Next(current, exitSide, 2, RoomKind.Combat);

        Assert.Equal(entry, next.Entry);
        AssertExitRules(next);
    }

    [Fact]
    public void Next_SideEntry_ExitCountCutToTwo()
    {
        // Всегда 3 выхода по весам, но при входе с запада свободны только север и восток.
        RoomPlanner planner = Planner([0f, 0f, 1f], 3, Crypt);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.East, Crypt.Id, RoomKind.Combat));

        RoomPlan next = planner.Next(current, DoorSide.East, 2, RoomKind.Combat);

        Assert.Equal(DoorSide.West, next.Entry);
        Assert.Equal([DoorSide.North, DoorSide.East], next.Exits.Select(e => e.Side));
    }

    [Fact]
    public void Next_TakesPlannedRoomBehindExit()
    {
        RoomPlanner planner = Planner(Crypt, Deep);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.West, Deep.Id, RoomKind.Combat));

        RoomPlan next = planner.Next(current, DoorSide.West, 3, RoomKind.Combat);

        Assert.Equal(Deep.Id, next.RoomId);
        Assert.Equal(DoorSide.East, next.Entry);
    }

    [Fact]
    public void Next_PlannedRoomFromFirst_Used()
    {
        // Три равные комнаты: за каждым выходом первой комнаты своя заранее выбранная, и Next берёт именно её.
        var hall = new RoomSpec("hall", RoomKind.Combat, 1f, 1);
        var vault = new RoomSpec("vault", RoomKind.Combat, 1f, 1);
        for (int seed = 0; seed < 50; seed++)
        {
            RoomPlanner planner = Planner([0f, 0f, 1f], seed, Crypt, hall, vault);
            RoomPlan first = planner.First();
            foreach (RoomExit exit in first.Exits)
                Assert.Equal(exit.RoomId, planner.Next(first, exit.Side, 2, RoomKind.Combat).RoomId);
        }
    }

    [Fact]
    public void Next_PlannedRoomTooDeep_ChosenAgain()
    {
        RoomPlanner planner = Planner(Crypt, Deep);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.North, Deep.Id, RoomKind.Combat));

        RoomPlan next = planner.Next(current, DoorSide.North, 2, RoomKind.Combat);

        Assert.Equal(Crypt.Id, next.RoomId);
    }

    [Fact]
    public void Next_PlannedRoomRepeatsCurrent_ChosenAgain()
    {
        var hall = new RoomSpec("hall", RoomKind.Combat, 1f, 1);
        RoomPlanner planner = Planner(Crypt, hall);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.North, Crypt.Id, RoomKind.Combat));

        RoomPlan next = planner.Next(current, DoorSide.North, 2, RoomKind.Combat);

        Assert.Equal(hall.Id, next.RoomId);
    }

    [Fact]
    public void Next_PlannedRoomOtherKind_ChosenAgain()
    {
        var boss = new RoomSpec("boss_hall", RoomKind.Boss, 1f, 1);
        RoomPlanner planner = Planner(Crypt, boss);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.North, Crypt.Id, RoomKind.Combat));

        RoomPlan next = planner.Next(current, DoorSide.North, 2, RoomKind.Boss);

        Assert.Equal(boss.Id, next.RoomId);
        Assert.Equal(RoomKind.Boss, next.Kind);
    }

    [Fact]
    public void Next_KindMissingInPool_Combat()
    {
        RoomPlanner planner = Planner(Crypt);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.North, Crypt.Id, RoomKind.Combat));

        RoomPlan next = planner.Next(current, DoorSide.North, 2, RoomKind.Boss, RoomKind.Boss);

        Assert.Equal(RoomKind.Combat, next.Kind);
        Assert.Equal(Crypt.Id, next.RoomId);
        Assert.All(next.Exits, e => Assert.Equal((Crypt.Id, RoomKind.Combat), (e.RoomId, e.Kind)));
    }

    [Fact]
    public void Next_KindNotOpenYet_Combat()
    {
        // Комната босса есть, но открывается с глубины 5: до неё вид откатывается к боевому.
        var boss = new RoomSpec("boss_hall", RoomKind.Boss, 1f, 5);
        RoomPlanner planner = Planner(Crypt, boss);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.North, boss.Id, RoomKind.Boss));

        RoomPlan early = planner.Next(current, DoorSide.North, 4, RoomKind.Boss, RoomKind.Boss);
        RoomPlan open = planner.Next(current, DoorSide.North, 5, RoomKind.Boss);

        Assert.Equal((Crypt.Id, RoomKind.Combat), (early.RoomId, early.Kind));
        // За выходами глубина 5: там комната босса уже открыта.
        Assert.All(early.Exits, e => Assert.Equal((boss.Id, RoomKind.Boss), (e.RoomId, e.Kind)));
        Assert.Equal((boss.Id, RoomKind.Boss), (open.RoomId, open.Kind));
    }

    [Fact]
    public void Next_SideNotAmongExits_Throws()
    {
        RoomPlanner planner = Planner(Crypt);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.North, Crypt.Id, RoomKind.Combat));

        Assert.Throws<ArgumentException>(() => planner.Next(current, DoorSide.East, 2, RoomKind.Combat));
        Assert.Throws<ArgumentException>(() => planner.Next(current, DoorSide.South, 2, RoomKind.Combat));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-5)]
    public void Next_DepthBelowTwo_Throws(int depth)
    {
        RoomPlanner planner = Planner(Crypt);
        RoomPlan current = Manual(Crypt.Id, DoorSide.South, new RoomExit(DoorSide.North, Crypt.Id, RoomKind.Combat));

        Assert.Throws<ArgumentOutOfRangeException>(() => planner.Next(current, DoorSide.North, depth, RoomKind.Combat));
    }

    [Fact]
    public void Next_NullCurrent_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Planner(Crypt).Next(null!, DoorSide.North, 2, RoomKind.Combat));
    }

    // ---------- Цепочки ----------

    private static readonly RoomSpec WalkA = new("walk_a", RoomKind.Combat, 1f, 1);
    private static readonly RoomSpec WalkB = new("walk_b", RoomKind.Combat, 3f, 3);
    private static readonly RoomSpec WalkC = new("walk_c", RoomKind.Combat, 0.5f, 6);

    // Проход цепочки: сторону выхода выбирает отдельный генератор «игрока».
    private static List<RoomPlan> Walk(RoomPlanner planner, int steps, int walkerSeed)
    {
        var walker = new Random(walkerSeed);
        var chain = new List<RoomPlan> { planner.First() };
        for (int depth = 2; chain.Count < steps; depth++)
        {
            RoomPlan current = chain[^1];
            RoomExit exit = current.Exits[walker.Next(current.Exits.Count)];
            chain.Add(planner.Next(current, exit.Side, depth, RoomKind.Combat));
        }

        return chain;
    }

    [Fact]
    public void Chain_SameSeed_SameChain()
    {
        List<RoomPlan> a = Walk(Planner([1f, 2f, 1f], 42, WalkA, WalkB, WalkC), 200, 7);
        List<RoomPlan> b = Walk(Planner([1f, 2f, 1f], 42, WalkA, WalkB, WalkC), 200, 7);

        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal((a[i].RoomId, a[i].Kind, a[i].Entry), (b[i].RoomId, b[i].Kind, b[i].Entry));
            Assert.Equal(a[i].Exits, b[i].Exits);
        }
    }

    [Fact]
    public void Chain_OtherSeed_OtherChain()
    {
        List<RoomPlan> a = Walk(Planner([1f, 2f, 1f], 42, WalkA, WalkB, WalkC), 200, 7);
        List<RoomPlan> b = Walk(Planner([1f, 2f, 1f], 43, WalkA, WalkB, WalkC), 200, 7);

        Assert.NotEqual(a.Select(p => p.RoomId), b.Select(p => p.RoomId));
    }

    [Fact]
    public void Chain_10000Steps_RulesHold()
    {
        RoomSpec[] pool = [WalkA, WalkB, WalkC];
        Dictionary<string, RoomSpec> byId = pool.ToDictionary(r => r.Id);
        List<RoomPlan> chain = Walk(Planner([1f, 1f, 1f], 2024, pool), 10_000, 99);
        var exitCounts = new HashSet<int>();

        for (int i = 0; i < chain.Count; i++)
        {
            int depth = i + 1;
            RoomPlan plan = chain[i];
            AssertExitRules(plan);
            exitCounts.Add(plan.Exits.Count);

            Assert.True(byId[plan.RoomId].MinDepth <= depth, $"Глубина {depth}: комната {plan.RoomId} ещё закрыта.");
            Assert.All(plan.Exits, e => Assert.True(byId[e.RoomId].MinDepth <= depth + 1));
            // С глубины 3 открыты хотя бы две комнаты: ни подряд, ни за выходом повтора нет.
            if (depth >= 3)
                Assert.NotEqual(chain[i - 1].RoomId, plan.RoomId);
            if (depth + 1 >= 3)
                Assert.All(plan.Exits, e => Assert.NotEqual(plan.RoomId, e.RoomId));
            if (i > 0)
                Assert.Contains(chain[i - 1].Exits, e => e.RoomId == plan.RoomId && e.Side.Opposite() == plan.Entry);
        }

        Assert.Equal([1, 2, 3], exitCounts.Order());
        Assert.Contains(chain, p => p.Entry == DoorSide.East);
        Assert.Contains(chain, p => p.Entry == DoorSide.West);
    }

    [Fact]
    public void Chain_SingleRoomPool_RepeatAllowed()
    {
        List<RoomPlan> chain = Walk(Planner(Weights, 3, Crypt), 30, 1);

        Assert.All(chain, p => Assert.Equal(Crypt.Id, p.RoomId));
        Assert.All(chain, AssertExitRules);
    }

    // ---------- Доли по весам ----------

    [Fact]
    public void RoomWeights_SharesProportional()
    {
        var light = new RoomSpec("light", RoomKind.Combat, 1f, 1);
        var heavy = new RoomSpec("heavy", RoomKind.Combat, 3f, 1);
        RoomPlanner planner = Planner(Weights, 11, light, heavy);
        const int n = 20_000;

        int heavyCount = Enumerable.Range(0, n).Count(_ => planner.First().RoomId == heavy.Id);

        Assert.InRange(heavyCount / (double)n, 0.73, 0.77);
    }

    [Fact]
    public void ExitCountWeights_SharesProportional()
    {
        RoomPlanner planner = Planner([1f, 2f, 1f], 12, Crypt);
        const int n = 20_000;
        var counts = new int[4];

        for (int i = 0; i < n; i++)
            counts[planner.First().Exits.Count]++;

        Assert.InRange(counts[1] / (double)n, 0.23, 0.27);
        Assert.InRange(counts[2] / (double)n, 0.48, 0.52);
        Assert.InRange(counts[3] / (double)n, 0.23, 0.27);
    }

    [Fact]
    public void ExitCountWeightZero_NeverDrawn()
    {
        RoomPlanner noTwo = Planner([1f, 0f, 1f], 13, Crypt);
        RoomPlanner onlyTwo = Planner([0f, 1f, 0f], 13, Crypt);

        for (int i = 0; i < 5_000; i++)
        {
            Assert.NotEqual(2, noTwo.First().Exits.Count);
            Assert.Equal(2, onlyTwo.First().Exits.Count);
        }
    }

    [Fact]
    public void ExitSides_SingleExit_AllSidesAboutEqual()
    {
        RoomPlanner planner = Planner([1f, 0f, 0f], 14, Crypt);
        const int n = 15_000;

        var sides = new Dictionary<DoorSide, int>();
        for (int i = 0; i < n; i++)
        {
            DoorSide side = Assert.Single(planner.First().Exits).Side;
            sides[side] = sides.GetValueOrDefault(side) + 1;
        }

        Assert.Equal(3, sides.Count);
        Assert.All(sides.Values, c => Assert.InRange(c / (double)n, 0.31, 0.36));
    }
}
