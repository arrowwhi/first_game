using Game.Core.Items;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Items;

public class RunLootTests
{
    [Fact]
    public void New_Empty()
    {
        var loot = new RunLoot(3);

        Assert.Equal(0, loot.Gold);
        Assert.Empty(loot.Items);
        Assert.Equal(3, loot.ItemCapacity);
        Assert.Equal(3, loot.FreeSlots);
        Assert.False(loot.IsFull);
        Assert.True(loot.IsEmpty);
    }

    [Fact]
    public void ZeroCapacity_Allowed_RefusesItems_TakesGold()
    {
        var loot = new RunLoot(0);
        loot.AddGold(5);

        Assert.True(loot.IsFull);
        Assert.False(loot.TryAddItem(Make(Sword)));
        Assert.Empty(loot.Items);
        Assert.Equal(5, loot.Gold);
    }

    [Fact]
    public void NegativeCapacity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunLoot(-1));
    }

    [Fact]
    public void AddGold_Accumulates_NegativeThrows()
    {
        var loot = new RunLoot(1);
        loot.AddGold(2);
        loot.AddGold(3);
        loot.AddGold(0);

        Assert.Equal(5, loot.Gold);
        Assert.Throws<ArgumentOutOfRangeException>(() => loot.AddGold(-1));
        Assert.Equal(5, loot.Gold);
    }

    [Fact]
    public void AddGold_Overflow_Throws_GoldUnchanged()
    {
        var loot = new RunLoot(1);
        loot.AddGold(int.MaxValue);

        Assert.Throws<OverflowException>(() => loot.AddGold(1));
        Assert.Equal(int.MaxValue, loot.Gold);
    }

    [Fact]
    public void TryAddItem_UntilFull_ThenRefused()
    {
        var loot = new RunLoot(2);
        ItemInstance a = Make(Sword);
        ItemInstance b = Make(Helmet);

        Assert.True(loot.TryAddItem(a));
        Assert.True(loot.TryAddItem(b));
        Assert.True(loot.IsFull);
        Assert.False(loot.TryAddItem(Make(Bow)));

        Assert.Equal(new[] { a, b }, loot.Items);
    }

    [Fact]
    public void TryAddItem_SameInstanceTwice_Refused()
    {
        var loot = new RunLoot(3);
        ItemInstance a = Make(Sword);

        Assert.True(loot.TryAddItem(a));
        Assert.False(loot.TryAddItem(a));
        Assert.Single(loot.Items);
    }

    [Fact]
    public void Take_ReturnsAll_ResetsLoot_ReducesCapacity()
    {
        var loot = new RunLoot(3);
        ItemInstance a = Make(Sword);
        ItemInstance b = Make(Helmet);
        loot.AddGold(7);
        loot.TryAddItem(a);
        loot.TryAddItem(b);

        RunLootTaken taken = loot.Take();

        Assert.Equal(7, taken.Gold);
        Assert.Equal(new[] { a, b }, taken.Items);
        Assert.False(taken.IsEmpty);
        Assert.True(loot.IsEmpty);
        Assert.Equal(1, loot.ItemCapacity);
        Assert.Equal(1, loot.FreeSlots);
    }

    [Fact]
    public void Take_Twice_SecondIsEmpty()
    {
        var loot = new RunLoot(3);
        loot.AddGold(4);
        loot.TryAddItem(Make(Sword));
        loot.Take();

        RunLootTaken again = loot.Take();

        Assert.True(again.IsEmpty);
        Assert.Equal(0, again.Gold);
        Assert.Empty(again.Items);
    }

    [Fact]
    public void Take_ResultIsCopy_NotChangedByLaterPickups()
    {
        var loot = new RunLoot(3);
        loot.TryAddItem(Make(Sword));
        RunLootTaken taken = loot.Take();

        loot.TryAddItem(Make(Helmet));

        Assert.Single(taken.Items);
        Assert.Single(loot.Items);
    }
}
