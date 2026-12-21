using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class ItemSlotTests
{
    [Fact]
    public void IsArmor_HelmetChestBoots()
    {
        ItemSlot[] armor = Enum.GetValues<ItemSlot>().Where(s => s.IsArmor()).ToArray();

        Assert.Equal(new[] { ItemSlot.Helmet, ItemSlot.Chest, ItemSlot.Boots }, armor);
    }
}
