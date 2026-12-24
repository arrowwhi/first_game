using Game.Core.Rooms;

namespace Game.Core.Tests.Rooms;

public class RoomKindTests
{
    [Fact]
    public void Numbers_Fixed()
    {
        Assert.Equal(1, (int)RoomKind.Combat);
        Assert.Equal(2, (int)RoomKind.Boss);
        Assert.Equal(2, Enum.GetValues<RoomKind>().Length);
    }
}
