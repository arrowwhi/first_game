using Game.Core.Rooms;

namespace Game.Core.Tests.Rooms;

public class RoomPlannerTests
{
    private static readonly float[] Weights = [1f, 1f, 1f];

    private static readonly RoomSpec Crypt = new("crypt_hall", RoomKind.Combat, 1f, 1);
    private static readonly RoomSpec Deep = new("deep_hall", RoomKind.Combat, 1f, 3);

    private static RoomPlanner Planner(params RoomSpec[] pool) => new(pool, Weights, new Random(1));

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

    // ---------- First и Next ----------

    [Fact]
    public void First_SouthEntry_OneNorthExit_Combat()
    {
        RoomPlan first = Planner(Deep, Crypt).First();

        Assert.Equal(Crypt.Id, first.RoomId);
        Assert.Equal(RoomKind.Combat, first.Kind);
        Assert.Equal(DoorSide.South, first.Entry);
        RoomExit exit = Assert.Single(first.Exits);
        Assert.Equal(DoorSide.North, exit.Side);
        Assert.Equal(Crypt.Id, exit.RoomId);
        Assert.Equal(RoomKind.Combat, exit.Kind);
    }

    [Fact]
    public void First_NextKindMissing_ExitRoomCombat()
    {
        RoomExit exit = Assert.Single(Planner(Crypt).First(RoomKind.Boss).Exits);

        Assert.Equal(RoomKind.Combat, exit.Kind);
        Assert.Equal(Crypt.Id, exit.RoomId);
    }

    [Fact]
    public void Next_EntryOppositeNorth_IsSouth()
    {
        RoomPlanner planner = Planner(Crypt, Deep);
        RoomPlan first = planner.First();

        RoomPlan second = planner.Next(first, DoorSide.North, 2, RoomKind.Combat);

        Assert.Equal(DoorSide.South, second.Entry);
        Assert.Equal(Crypt.Id, second.RoomId);
        Assert.Equal(DoorSide.North, Assert.Single(second.Exits).Side);
    }

    [Fact]
    public void Next_TakesPlannedRoomBehindExit()
    {
        RoomPlanner planner = Planner(Crypt, Deep);
        var current = new RoomPlan(Crypt.Id, RoomKind.Combat, DoorSide.South,
            [new RoomExit(DoorSide.West, Deep.Id, RoomKind.Combat)]);

        RoomPlan next = planner.Next(current, DoorSide.West, 3, RoomKind.Combat);

        Assert.Equal(Deep.Id, next.RoomId);
        Assert.Equal(DoorSide.East, next.Entry);
    }

    [Fact]
    public void Next_PlannedRoomTooDeep_ChosenAgain()
    {
        RoomPlanner planner = Planner(Crypt, Deep);
        var current = new RoomPlan(Crypt.Id, RoomKind.Combat, DoorSide.South,
            [new RoomExit(DoorSide.North, Deep.Id, RoomKind.Combat)]);

        RoomPlan next = planner.Next(current, DoorSide.North, 2, RoomKind.Combat);

        Assert.Equal(Crypt.Id, next.RoomId);
    }

    [Fact]
    public void Next_KindMissingInPool_Combat()
    {
        RoomPlanner planner = Planner(Crypt);

        RoomPlan next = planner.Next(planner.First(), DoorSide.North, 2, RoomKind.Boss, RoomKind.Boss);

        Assert.Equal(RoomKind.Combat, next.Kind);
        Assert.Equal(Crypt.Id, next.RoomId);
        Assert.Equal(RoomKind.Combat, Assert.Single(next.Exits).Kind);
    }

    [Fact]
    public void Next_KindInPool_Taken()
    {
        var boss = new RoomSpec("boss_hall", RoomKind.Boss, 1f, 1);
        RoomPlanner planner = Planner(Crypt, boss);

        RoomPlan next = planner.Next(planner.First(), DoorSide.North, 2, RoomKind.Boss);

        Assert.Equal(boss.Id, next.RoomId);
        Assert.Equal(RoomKind.Boss, next.Kind);
    }

    [Fact]
    public void Next_SideNotAmongExits_Throws()
    {
        RoomPlanner planner = Planner(Crypt);
        RoomPlan first = planner.First();

        Assert.Throws<ArgumentException>(() => planner.Next(first, DoorSide.East, 2, RoomKind.Combat));
        Assert.Throws<ArgumentException>(() => planner.Next(first, DoorSide.South, 2, RoomKind.Combat));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-5)]
    public void Next_DepthBelowTwo_Throws(int depth)
    {
        RoomPlanner planner = Planner(Crypt);

        Assert.Throws<ArgumentOutOfRangeException>(() => planner.Next(planner.First(), DoorSide.North, depth, RoomKind.Combat));
    }

    [Fact]
    public void Next_NullCurrent_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Planner(Crypt).Next(null!, DoorSide.North, 2, RoomKind.Combat));
    }
}
