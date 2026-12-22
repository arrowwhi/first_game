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

    private static (Backpack Backpack, ItemInstance[] Items) Filled(int capacity, int count)
    {
        var backpack = new Backpack(capacity);
        ItemBaseSpec[] bases = [Sword, Helmet, Chest, Boots, Amulet];
        ItemInstance[] items = Enumerable.Range(0, count).Select(i => Make(bases[i % bases.Length])).ToArray();
        foreach (ItemInstance item in items)
            backpack.TryAdd(item);
        return (backpack, items);
    }

    [Fact]
    public void Swap_ExchangesTwoCells_OneChanged()
    {
        (Backpack backpack, ItemInstance[] x) = Filled(5, 4);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.True(backpack.Swap(0, 2));

        Assert.Equal(new[] { x[2], x[1], x[0], x[3] }, backpack.Items);
        Assert.Equal(1, events);
    }

    [Fact]
    public void Swap_WorksInFullBackpack()
    {
        (Backpack backpack, ItemInstance[] x) = Filled(3, 3);

        Assert.True(backpack.Swap(2, 0));

        Assert.Equal(new[] { x[2], x[1], x[0] }, backpack.Items);
    }

    [Fact]
    public void Swap_SameCell_ReturnsFalse_NoEvent()
    {
        (Backpack backpack, ItemInstance[] x) = Filled(5, 3);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.False(backpack.Swap(1, 1));

        Assert.Equal(x, backpack.Items);
        Assert.Equal(0, events);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 3)]
    [InlineData(3, 3)]
    public void Swap_BadIndex_Throws_NothingChanges(int a, int b)
    {
        (Backpack backpack, ItemInstance[] x) = Filled(5, 3);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.Throws<ArgumentOutOfRangeException>(() => backpack.Swap(a, b));

        Assert.Equal(x, backpack.Items);
        Assert.Equal(0, events);
    }

    [Fact]
    public void Move_Forward_ShiftsBetweenBack()
    {
        (Backpack backpack, ItemInstance[] x) = Filled(5, 4);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.True(backpack.Move(0, 2));

        Assert.Equal(new[] { x[1], x[2], x[0], x[3] }, backpack.Items);
        Assert.Equal(1, events);
    }

    [Fact]
    public void Move_Backward_ShiftsBetweenForward()
    {
        (Backpack backpack, ItemInstance[] x) = Filled(5, 4);

        Assert.True(backpack.Move(3, 1));

        Assert.Equal(new[] { x[0], x[3], x[1], x[2] }, backpack.Items);
    }

    [Fact]
    public void Move_ToLast_PutsItemAtEnd_InFullBackpack()
    {
        (Backpack backpack, ItemInstance[] x) = Filled(3, 3);

        Assert.True(backpack.Move(0, backpack.Count - 1));

        Assert.Equal(new[] { x[1], x[2], x[0] }, backpack.Items);
        Assert.Equal(3, backpack.Count);
    }

    [Fact]
    public void Move_SameCell_ReturnsFalse_NoEvent()
    {
        (Backpack backpack, ItemInstance[] x) = Filled(5, 3);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.False(backpack.Move(2, 2));

        Assert.Equal(x, backpack.Items);
        Assert.Equal(0, events);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    public void Move_BadIndex_Throws_NothingChanges(int from, int to)
    {
        (Backpack backpack, ItemInstance[] x) = Filled(5, 3);
        int events = 0;
        backpack.Changed += () => events++;

        Assert.Throws<ArgumentOutOfRangeException>(() => backpack.Move(from, to));

        Assert.Equal(x, backpack.Items);
        Assert.Equal(0, events);
    }
}
