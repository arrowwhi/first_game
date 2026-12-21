using Game.Core.Items;
using Game.Core.Stats;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Items;

public class ItemTransferTests
{
    private readonly StatBlock _stats = new(Rules);
    private readonly Equipment _equipment;

    public ItemTransferTests() => _equipment = new Equipment(_stats);

    private (Dictionary<StatId, float> Stats, ItemInstance?[] Slots, ItemInstance[] Backpack) State(Backpack backpack) =>
        (Snapshot(_stats),
         Enum.GetValues<EquipSlot>().Select(_equipment.Get).ToArray(),
         backpack.Items.ToArray());

    private static void AssertSameState(
        (Dictionary<StatId, float> Stats, ItemInstance?[] Slots, ItemInstance[] Backpack) expected,
        (Dictionary<StatId, float> Stats, ItemInstance?[] Slots, ItemInstance[] Backpack) actual)
    {
        Assert.Equal(expected.Stats, actual.Stats);
        Assert.Equal(expected.Slots, actual.Slots);
        Assert.Equal(expected.Backpack, actual.Backpack);
    }

    [Fact]
    public void EquipFromBackpack_EmptySlot_ItemLeavesBackpack()
    {
        var backpack = new Backpack();
        ItemInstance first = Make(Sword);
        ItemInstance helmet = Make(Helmet, strength: 2f);
        ItemInstance last = Make(Bow);
        backpack.TryAdd(first);
        backpack.TryAdd(helmet);
        backpack.TryAdd(last);

        Assert.True(ItemTransfer.EquipFromBackpack(_equipment, backpack, 1, EquipSlot.Helmet));

        Assert.Same(helmet, _equipment.Get(EquipSlot.Helmet));
        Assert.Equal(new[] { first, last }, backpack.Items);
        Assert.Equal(2f, _stats.Get(StatId.Strength));
    }

    [Fact]
    public void EquipFromBackpack_Replace_OldTakesSameCell()
    {
        var backpack = new Backpack();
        ItemInstance oldChest = Make(Chest, strength: 1f);
        ItemInstance newChest = Make(Chest, strength: 4f);
        ItemInstance other = Make(Bow);
        _equipment.TryEquip(oldChest, EquipSlot.Chest, out _);
        backpack.TryAdd(other);
        backpack.TryAdd(newChest);

        Assert.True(ItemTransfer.EquipFromBackpack(_equipment, backpack, 1, EquipSlot.Chest));

        Assert.Same(newChest, _equipment.Get(EquipSlot.Chest));
        Assert.Equal(new[] { other, oldChest }, backpack.Items);
        Assert.Equal(4f, _stats.Get(StatId.Strength));
    }

    [Fact]
    public void EquipFromBackpack_Replace_WorksInFullBackpack()
    {
        var backpack = new Backpack(1);
        ItemInstance oldSword = Make(Sword);
        ItemInstance newSword = Make(Sword);
        _equipment.TryEquip(oldSword, EquipSlot.Weapon1, out _);
        backpack.TryAdd(newSword);

        Assert.True(ItemTransfer.EquipFromBackpack(_equipment, backpack, 0, EquipSlot.Weapon1));

        Assert.Same(newSword, _equipment.Get(EquipSlot.Weapon1));
        Assert.Equal(new[] { oldSword }, backpack.Items);
    }

    [Fact]
    public void EquipFromBackpack_WrongSlot_Refused_NothingChanges()
    {
        var backpack = new Backpack();
        backpack.TryAdd(Make(Sword, strength: 3f));
        _equipment.TryEquip(Make(Helmet, strength: 1f), EquipSlot.Helmet, out _);
        var before = State(backpack);

        Assert.False(ItemTransfer.EquipFromBackpack(_equipment, backpack, 0, EquipSlot.Helmet));

        AssertSameState(before, State(backpack));
    }

    [Fact]
    public void EquipFromBackpack_ItemAlreadyEquipped_Refused()
    {
        // Сборщик сам положил надетый предмет ещё и в рюкзак: второй раз он не надевается.
        var backpack = new Backpack();
        ItemInstance sword = Make(Sword);
        _equipment.TryEquip(sword, EquipSlot.Weapon1, out _);
        backpack.TryAdd(sword);
        var before = State(backpack);

        Assert.False(ItemTransfer.EquipFromBackpack(_equipment, backpack, 0, EquipSlot.Weapon2));

        AssertSameState(before, State(backpack));
    }

    [Fact]
    public void EquipFromBackpack_BadIndex_Throws()
    {
        var backpack = new Backpack();
        backpack.TryAdd(Make(Sword));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemTransfer.EquipFromBackpack(_equipment, backpack, 1, EquipSlot.Weapon1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ItemTransfer.EquipFromBackpack(_equipment, backpack, -1, EquipSlot.Weapon1));
    }

    [Fact]
    public void UnequipToBackpack_MovesItem_AndRemovesModifiers()
    {
        var backpack = new Backpack();
        Dictionary<StatId, float> clean = Snapshot(_stats);
        ItemInstance boots = Make(Boots, strength: 2f);
        _equipment.TryEquip(boots, EquipSlot.Boots, out _);

        Assert.True(ItemTransfer.UnequipToBackpack(_equipment, backpack, EquipSlot.Boots));

        Assert.Null(_equipment.Get(EquipSlot.Boots));
        Assert.Equal(new[] { boots }, backpack.Items);
        Assert.Equal(clean, Snapshot(_stats));
    }

    [Fact]
    public void UnequipToBackpack_FullBackpack_Refused_AllThreeUnchanged()
    {
        var backpack = new Backpack(1);
        backpack.TryAdd(Make(Bow));
        _equipment.TryEquip(Make(Sword, strength: 2f), EquipSlot.Weapon1, out _);
        _equipment.TryEquip(Make(Shield, strength: 1f), EquipSlot.Shield, out _);
        var before = State(backpack);
        int events = 0;
        backpack.Changed += () => events++;
        _equipment.SlotChanged += (_, _) => events++;
        _stats.Changed += _ => events++;

        Assert.False(ItemTransfer.UnequipToBackpack(_equipment, backpack, EquipSlot.Weapon1));

        AssertSameState(before, State(backpack));
        Assert.True(_equipment.IsShieldActive);
        Assert.Equal(0, events);
    }

    [Fact]
    public void UnequipToBackpack_EmptySlot_Refused()
    {
        var backpack = new Backpack();

        Assert.False(ItemTransfer.UnequipToBackpack(_equipment, backpack, EquipSlot.Amulet));
        Assert.Empty(backpack.Items);
    }

    [Fact]
    public void UnequipToBackpack_ItemAlreadyInBackpack_Refused()
    {
        var backpack = new Backpack();
        ItemInstance amulet = Make(Amulet, strength: 1f);
        _equipment.TryEquip(amulet, EquipSlot.Amulet, out _);
        backpack.TryAdd(amulet);
        var before = State(backpack);

        Assert.False(ItemTransfer.UnequipToBackpack(_equipment, backpack, EquipSlot.Amulet));

        AssertSameState(before, State(backpack));
    }

    [Fact]
    public void EquipFromBackpack_PreviousAlreadyInBackpack_Refused()
    {
        var backpack = new Backpack();
        ItemInstance oldHelmet = Make(Helmet);
        ItemInstance newHelmet = Make(Helmet, strength: 5f);
        _equipment.TryEquip(oldHelmet, EquipSlot.Helmet, out _);
        backpack.TryAdd(oldHelmet);
        backpack.TryAdd(newHelmet);
        var before = State(backpack);

        Assert.False(ItemTransfer.EquipFromBackpack(_equipment, backpack, 1, EquipSlot.Helmet));

        AssertSameState(before, State(backpack));
    }

    [Fact]
    public void UnequipToBackpack_SubscriberFillsBackpack_Throws()
    {
        // Обработчик снятия занимает последнюю ячейку: второй шаг невозможен, это нарушение инварианта.
        var backpack = new Backpack(1);
        _equipment.TryEquip(Make(Amulet), EquipSlot.Amulet, out _);
        _equipment.SlotChanged += (_, _) => backpack.TryAdd(Make(Bow));

        Assert.Throws<InvalidOperationException>(() =>
            ItemTransfer.UnequipToBackpack(_equipment, backpack, EquipSlot.Amulet));
    }

    [Fact]
    public void EquipFromBackpack_SubscriberShiftsBackpack_Throws()
    {
        var backpack = new Backpack();
        ItemInstance first = Make(Bow);
        backpack.TryAdd(first);
        backpack.TryAdd(Make(Helmet));
        _equipment.SlotChanged += (_, _) => backpack.Remove(first);

        Assert.Throws<InvalidOperationException>(() =>
            ItemTransfer.EquipFromBackpack(_equipment, backpack, 1, EquipSlot.Helmet));
    }

    [Fact]
    public void EquipFromBackpack_SubscriberPutsPreviousIntoBackpack_Throws()
    {
        var backpack = new Backpack();
        ItemInstance oldHelmet = Make(Helmet);
        ItemInstance newHelmet = Make(Helmet);
        _equipment.TryEquip(oldHelmet, EquipSlot.Helmet, out _);
        backpack.TryAdd(newHelmet);
        _equipment.SlotChanged += (_, _) => backpack.TryAdd(oldHelmet);

        Assert.Throws<InvalidOperationException>(() =>
            ItemTransfer.EquipFromBackpack(_equipment, backpack, 0, EquipSlot.Helmet));

        // Два одинаковых экземпляра в рюкзаке не появились.
        Assert.Equal(1, backpack.Items.Count(i => ReferenceEquals(i, oldHelmet)));
    }
}
