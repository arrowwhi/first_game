using Game.Core.Items;
using Game.Core.Stats;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Items;

public class ItemComparisonTests
{
    private static AffixRoll Roll(string id, StatId stat, float value, ModifierKind kind = ModifierKind.Flat) =>
        new(id, stat, kind, value);

    private static ItemInstance Item(ItemBaseSpec itemBase, int level, params AffixRoll[] affixes) =>
        new(itemBase, level, Rarity.Rare, affixes);

    [Fact]
    public void Weapons_CompareDamageSpeedAndRange()
    {
        ItemInstance sword = Item(Sword, 3); // урон 10 × 1,2 = 12, 1,5 уд/с, 2 м
        ItemInstance bow = Item(Bow, 1);     // урон 8, 1 уд/с, 15 м

        ItemComparison result = ItemComparison.Compare(sword, bow);

        Assert.Equal([ItemProperty.Damage, ItemProperty.AttackSpeed, ItemProperty.Range], result.Properties.Select(p => p.Property));
        PropertyDelta damage = result.Properties[0];
        Assert.Equal(12f, damage.Candidate, 4);
        Assert.Equal(8f, damage.Equipped, 4);
        Assert.Equal(4f, damage.Delta, 4);
        Assert.Equal(0.5f, result.Properties[1].Delta, 4);
        Assert.Equal(-13f, result.Properties[2].Delta, 4);
        Assert.Same(sword, result.Candidate);
        Assert.Same(bow, result.Equipped);
    }

    [Fact]
    public void Armor_ComparesArmorOnly()
    {
        ItemComparison result = ItemComparison.Compare(Item(Helmet, 1), Item(Helmet, 11)); // 5 и 5 × 2 = 10

        PropertyDelta armor = Assert.Single(result.Properties);
        Assert.Equal(ItemProperty.Armor, armor.Property);
        Assert.Equal(-5f, armor.Delta, 4);
    }

    [Fact]
    public void Shield_ComparesDurabilityAndBlockAngle()
    {
        ItemComparison result = ItemComparison.Compare(Item(Shield, 2), Item(Shield, 1)); // 55 и 50, угол 120 и 120

        Assert.Equal([ItemProperty.ShieldDurability, ItemProperty.BlockAngle], result.Properties.Select(p => p.Property));
        Assert.Equal(5f, result.Properties[0].Delta, 4);
        Assert.Equal(0f, result.Properties[1].Delta);
    }

    [Fact]
    public void Amulet_HasNoMainProperties()
    {
        ItemComparison result = ItemComparison.Compare(Item(Amulet, 1), Item(Amulet, 5));

        Assert.Empty(result.Properties);
    }

    [Fact]
    public void NothingEquipped_EquippedSideIsZero()
    {
        ItemInstance helmet = Item(Helmet, 1, Roll("strength", StatId.Strength, 2f));

        ItemComparison result = ItemComparison.Compare(helmet, null);

        Assert.Null(result.Equipped);
        PropertyDelta armor = Assert.Single(result.Properties);
        Assert.Equal(5f, armor.Candidate);
        Assert.Equal(0f, armor.Equipped);
        Assert.Equal(5f, armor.Delta);
        StatDelta strength = Assert.Single(result.Stats);
        Assert.Equal(new StatDelta(StatId.Strength, ModifierKind.Flat, 2f, 0f), strength);
        Assert.Equal(2f, strength.Delta);
    }

    [Fact]
    public void Affixes_UnionOfBothItems_MissingIsZero()
    {
        ItemInstance candidate = Item(Boots, 1,
            Roll("agility", StatId.Agility, 3f),
            Roll("move_speed", StatId.MoveSpeed, 0.05f, ModifierKind.Percent));
        ItemInstance equipped = Item(Boots, 1,
            Roll("max_health", StatId.MaxHealth, 10f),
            Roll("agility", StatId.Agility, 1f));

        ItemComparison result = ItemComparison.Compare(candidate, equipped);

        // По возрастанию StatId: Agility (2), MaxHealth (10), MoveSpeed (15).
        Assert.Equal(
            [
                new StatDelta(StatId.Agility, ModifierKind.Flat, 3f, 1f),
                new StatDelta(StatId.MaxHealth, ModifierKind.Flat, 0f, 10f),
                new StatDelta(StatId.MoveSpeed, ModifierKind.Percent, 0.05f, 0f),
            ],
            result.Stats);
        Assert.Equal(2f, result.Stats[0].Delta);
        Assert.Equal(-10f, result.Stats[1].Delta);
        Assert.Equal(0.05f, result.Stats[2].Delta);
    }

    [Fact]
    public void Affixes_SameStatDifferentKind_AreSeparateRows()
    {
        ItemInstance candidate = Item(Amulet, 1, Roll("speed_flat", StatId.MoveSpeed, 0.5f));
        ItemInstance equipped = Item(Amulet, 1, Roll("speed_pct", StatId.MoveSpeed, 0.1f, ModifierKind.Percent));

        ItemComparison result = ItemComparison.Compare(candidate, equipped);

        Assert.Equal(
            [
                new StatDelta(StatId.MoveSpeed, ModifierKind.Flat, 0.5f, 0f),
                new StatDelta(StatId.MoveSpeed, ModifierKind.Percent, 0f, 0.1f),
            ],
            result.Stats);
    }

    [Fact]
    public void Affixes_SameStatOnOneItem_AreSummed()
    {
        // Именной предмет может нести два бонуса к одной характеристике под разными Id.
        ItemInstance candidate = Item(Amulet, 1,
            Roll("strength", StatId.Strength, 2f),
            Roll("named_might", StatId.Strength, 3f));

        ItemComparison result = ItemComparison.Compare(candidate, null);

        StatDelta strength = Assert.Single(result.Stats);
        Assert.Equal(5f, strength.Candidate);
    }

    [Fact]
    public void DifferentTypes_UnionOfMainProperties()
    {
        // Сравнение не проверяет тип: у шлема против щита свойства обоих, чужие равны нулю.
        ItemComparison result = ItemComparison.Compare(Item(Helmet, 1), Item(Shield, 1));

        Assert.Equal(
            [
                new PropertyDelta(ItemProperty.Armor, 5f, 0f),
                new PropertyDelta(ItemProperty.ShieldDurability, 0f, 50f),
                new PropertyDelta(ItemProperty.BlockAngle, 0f, 120f),
            ],
            result.Properties);
    }

    [Fact]
    public void ItemsWithoutAffixes_NoStatRows()
    {
        ItemComparison result = ItemComparison.Compare(Make(Chest), Make(Chest));

        Assert.Empty(result.Stats);
        Assert.Equal(0f, Assert.Single(result.Properties).Delta);
    }

    [Fact]
    public void NullCandidate_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ItemComparison.Compare(null!, Make(Sword)));
    }

    [Theory]
    [InlineData(ItemSlot.Weapon, new[] { ItemProperty.Damage, ItemProperty.AttackSpeed, ItemProperty.Range })]
    [InlineData(ItemSlot.Shield, new[] { ItemProperty.ShieldDurability, ItemProperty.BlockAngle })]
    [InlineData(ItemSlot.Helmet, new[] { ItemProperty.Armor })]
    [InlineData(ItemSlot.Chest, new[] { ItemProperty.Armor })]
    [InlineData(ItemSlot.Boots, new[] { ItemProperty.Armor })]
    [InlineData(ItemSlot.Amulet, new ItemProperty[0])]
    public void MainProperties_PerSlot(ItemSlot slot, ItemProperty[] expected)
    {
        Assert.Equal(expected, slot.MainProperties());
    }

    [Fact]
    public void MainProperties_UnknownSlot_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((ItemSlot)99).MainProperties());
    }

    [Fact]
    public void ValueOf_ReadsItemFields()
    {
        ItemInstance shield = Item(Shield, 3); // 50 × 1,2 = 60
        ItemInstance sword = Item(Sword, 1);

        Assert.Equal(60f, shield.ValueOf(ItemProperty.ShieldDurability), 4);
        Assert.Equal(120f, shield.ValueOf(ItemProperty.BlockAngle));
        Assert.Equal(0f, shield.ValueOf(ItemProperty.Damage));
        Assert.Equal(10f, sword.ValueOf(ItemProperty.Damage));
        Assert.Equal(1.5f, sword.ValueOf(ItemProperty.AttackSpeed));
        Assert.Equal(2f, sword.ValueOf(ItemProperty.Range));
        Assert.Throws<ArgumentOutOfRangeException>(() => sword.ValueOf((ItemProperty)99));
    }
}
