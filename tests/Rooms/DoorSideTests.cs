using Game.Core.Rooms;

namespace Game.Core.Tests.Rooms;

public class DoorSideTests
{
    [Fact]
    public void Numbers_Fixed()
    {
        // Числа хранятся в данных и передаются сценариям: менять их нельзя.
        Assert.Equal(1, (int)DoorSide.North);
        Assert.Equal(2, (int)DoorSide.East);
        Assert.Equal(3, (int)DoorSide.South);
        Assert.Equal(4, (int)DoorSide.West);
        Assert.Equal(4, Enum.GetValues<DoorSide>().Length);
    }

    [Theory]
    [InlineData(DoorSide.North, DoorSide.South)]
    [InlineData(DoorSide.South, DoorSide.North)]
    [InlineData(DoorSide.East, DoorSide.West)]
    [InlineData(DoorSide.West, DoorSide.East)]
    public void Opposite_AllSides(DoorSide side, DoorSide expected)
    {
        Assert.Equal(expected, side.Opposite());
        Assert.Equal(side, side.Opposite().Opposite());
    }

    [Fact]
    public void Opposite_OutsideEnum_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((DoorSide)0).Opposite());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((DoorSide)5).Opposite());
    }

    [Fact]
    public void ExitSides_NorthEastWest_NoSouth()
    {
        Assert.Equal([DoorSide.North, DoorSide.East, DoorSide.West], DoorSides.ExitSides);
        Assert.DoesNotContain(DoorSide.South, DoorSides.ExitSides);
    }
}
