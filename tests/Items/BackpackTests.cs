using Game.Core.Items;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Items;

public class BackpackTests
{
    [Fact]
    public void Default_Capacity20_Empty()
    {
        var backpack = new Backpack();

        Assert.Equal(20, backpack.Capacity);
        Assert.Equal(0, backpack.Count);
        Assert.False(backpack.IsFull);
        Assert.Empty(backpack.Items);
    }

    [Fact]
    public void TryAdd_AppendsInOrder_AndRaisesChanged()
    {
        var backpack = new Backpack(3);
        int events = 0;
        backpack.Changed += () => events++;
        ItemInstance a = Make(Sword);
        ItemInstance b = Make(Helmet);

        Assert.True(backpack.TryAdd(a));
        Assert.True(backpack.TryAdd(b));

        Assert.Equal(new[] { a, b }, backpack.Items);
        Assert.Equal(2, events);
    }

    [Fact]
    public void TryAdd_WhenFull_Refused_NothingChanges()
    {
        var backpack = new Backpack(2);
        ItemInstance a = Make(Sword);
        ItemInstance b = Make(Bow);
        backpack.TryAdd(a);
        backpack.TryAdd(b);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.True(backpack.IsFull);
        Assert.False(backpack.TryAdd(Make(Helmet)));

        Assert.Equal(new[] { a, b }, backpack.Items);
        Assert.Equal(0, events);
    }

    [Fact]
    public void TryAdd_SameInstanceTwice_Refused()
    {
        var backpack = new Backpack();
        ItemInstance item = Make(Sword);
        backpack.TryAdd(item);

        Assert.False(backpack.TryAdd(item));
        Assert.Equal(1, backpack.Count);
    }

    [Fact]
    public void TryAdd_EqualButDifferentInstances_BothFit()
    {
        var backpack = new Backpack();

        Assert.True(backpack.TryAdd(Make(Sword)));
        Assert.True(backpack.TryAdd(Make(Sword)));
        Assert.Equal(2, backpack.Count);
    }

    [Fact]
    public void Remove_ShiftsFollowing_AndRaisesChanged()
    {
        var backpack = new Backpack();
        ItemInstance a = Make(Sword);
        ItemInstance b = Make(Bow);
        ItemInstance c = Make(Staff);
        backpack.TryAdd(a);
        backpack.TryAdd(b);
        backpack.TryAdd(c);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.True(backpack.Remove(b));
        Assert.Equal(new[] { a, c }, backpack.Items);

        Assert.Same(a, backpack.RemoveAt(0));
        Assert.Equal(new[] { c }, backpack.Items);
        Assert.Equal(2, events);
    }

    [Fact]
    public void Remove_Missing_ReturnsFalse_NoEvent()
    {
        var backpack = new Backpack();
        backpack.TryAdd(Make(Sword));
        int events = 0;
        backpack.Changed += () => events++;

        Assert.False(backpack.Remove(Make(Sword)));
        Assert.Equal(1, backpack.Count);
        Assert.Equal(0, events);
    }

    [Fact]
    public void RemoveAt_BadIndex_Throws()
    {
        var backpack = new Backpack();
        backpack.TryAdd(Make(Sword));

        Assert.Throws<ArgumentOutOfRangeException>(() => backpack.RemoveAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => backpack.RemoveAt(1));
        Assert.Equal(1, backpack.Count);
    }

    [Fact]
    public void Removing_FreesSpaceInFullBackpack()
    {
        var backpack = new Backpack(1);
        ItemInstance a = Make(Sword);
        backpack.TryAdd(a);

        backpack.Remove(a);

        Assert.True(backpack.TryAdd(Make(Bow)));
    }

    [Fact]
    public void NullItem_Throws_EvenWhenFull()
    {
        var backpack = new Backpack(1);
        backpack.TryAdd(Make(Sword));

        Assert.Throws<ArgumentNullException>(() => backpack.TryAdd(null!));
        Assert.Throws<ArgumentNullException>(() => backpack.Remove(null!));
        Assert.Throws<ArgumentNullException>(() => backpack.Contains(null!));
        Assert.Throws<ArgumentNullException>(() => new Backpack().TryAdd(null!));
    }

    [Fact]
    public void Capacity_BelowOne_Throws()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new Backpack(0));
        Assert.Equal("capacity", ex.ParamName);
    }

    [Fact]
    public void Items_IsReadOnlyView()
    {
        var backpack = new Backpack();

        Assert.False(backpack.Items is List<ItemInstance>);
    }
}
