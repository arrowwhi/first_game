using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class EquipSlotTests
{
    [Theory]
    [InlineData(EquipSlot.Weapon1, ItemSlot.Weapon)]
    [InlineData(EquipSlot.Weapon2, ItemSlot.Weapon)]
    [InlineData(EquipSlot.Shield, ItemSlot.Shield)]
    [InlineData(EquipSlot.Helmet, ItemSlot.Helmet)]
    [InlineData(EquipSlot.Chest, ItemSlot.Chest)]
    [InlineData(EquipSlot.Boots, ItemSlot.Boots)]
    [InlineData(EquipSlot.Amulet, ItemSlot.Amulet)]
    public void Accepts_OnlyMatchingType(EquipSlot slot, ItemSlot accepted)
    {
        foreach (ItemSlot type in Enum.GetValues<ItemSlot>())
            Assert.Equal(type == accepted, slot.Accepts(type));
    }

    [Fact]
    public void Accepts_UnknownNumbers_False()
    {
        Assert.False(((EquipSlot)99).Accepts(ItemSlot.Weapon));
        Assert.False(EquipSlot.Weapon1.Accepts((ItemSlot)99));
    }

    [Fact]
    public void IsWeapon_OnlyWeaponSlots()
    {
        EquipSlot[] weapons = Enum.GetValues<EquipSlot>().Where(s => s.IsWeapon()).ToArray();

        Assert.Equal(new[] { EquipSlot.Weapon1, EquipSlot.Weapon2 }, weapons);
    }
}
