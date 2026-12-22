using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Tests.Items;

public class ItemInstanceTests
{
    private static readonly AffixRoll Strength = new("strength", StatId.Strength, ModifierKind.Flat, 3f);
    private static readonly AffixRoll Speed = new("move_speed", StatId.MoveSpeed, ModifierKind.Percent, 0.1f);

    [Fact]
    public void Weapon_MainNumbersScaleWithLevel_SpeedAndRangeDoNot()
    {
        // Рост 0,1: уровень 3 → ×1,2.
        var sword = new ItemInstance(TestItems.Sword, 3, Rarity.Common, []);

        Assert.Equal(12f, sword.Damage, 0.0001f);
        Assert.Equal(1.5f, sword.AttackSpeed);
        Assert.Equal(2f, sword.Range);
        Assert.Equal(WeaponType.Melee, sword.WeaponType);
        Assert.Equal(ItemSlot.Weapon, sword.Slot);
    }

    [Fact]
    public void Weapon_Modifiers_OnlyAffixes()
    {
        var sword = new ItemInstance(TestItems.Sword, 1, Rarity.Rare, [Strength, Speed]);

        IReadOnlyList<Modifier> modifiers = sword.Modifiers();

        Assert.Equal(2, modifiers.Count);
        Assert.Equal(new Modifier(StatId.Strength, ModifierKind.Flat, 3f, sword), modifiers[0]);
        Assert.Equal(new Modifier(StatId.MoveSpeed, ModifierKind.Percent, 0.1f, sword), modifiers[1]);
    }

    [Fact]
    public void Armor_ModifiersStartWithArmorFlat_ScaledByLevel()
    {
        // Броня 10, рост 0,1, уровень 6 → 15.
        var chest = new ItemInstance(TestItems.Chest, 6, Rarity.Uncommon, [Strength]);

        IReadOnlyList<Modifier> modifiers = chest.Modifiers();

        Assert.Equal(15f, chest.Armor, 0.0001f);
        Assert.Equal(2, modifiers.Count);
        Assert.Equal(StatId.Armor, modifiers[0].Stat);
        Assert.Equal(ModifierKind.Flat, modifiers[0].Kind);
        Assert.Equal(15f, modifiers[0].Value, 0.0001f);
        Assert.Equal(StatId.Strength, modifiers[1].Stat);
    }

    [Fact]
    public void Shield_ModifiersStartWithDurabilityFlat()
    {
        var shield = new ItemInstance(TestItems.Shield, 1, Rarity.Common, []);

        Modifier modifier = Assert.Single(shield.Modifiers());

        Assert.Equal(new Modifier(StatId.ShieldDurability, ModifierKind.Flat, 50f, shield), modifier);
        Assert.Equal(120f, shield.BlockAngle);
    }

    [Fact]
    public void Amulet_WithoutAffixes_HasNoModifiers()
    {
        Assert.Empty(new ItemInstance(TestItems.Amulet, 1, Rarity.Common, []).Modifiers());
    }

    [Fact]
    public void Modifiers_SourceIsThisInstance()
    {
        var item = new ItemInstance(TestItems.Helmet, 1, Rarity.Uncommon, [Strength]);

        Assert.All(item.Modifiers(), m => Assert.Same(item, m.Source));
    }

    [Fact]
    public void TwoEqualInstances_AreDifferent()
    {
        var a = new ItemInstance(TestItems.Helmet, 1, Rarity.Common, []);
        var b = new ItemInstance(TestItems.Helmet, 1, Rarity.Common, []);

        Assert.NotEqual(a, b);
        // Модификаторы с одинаковыми полями тоже разные: источник у каждого свой.
        Assert.Single(a.Modifiers());
        Assert.NotEqual(a.Modifiers(), b.Modifiers());
    }

    [Fact]
    public void AffixCount_NotTiedToRarity_ForNamedItems()
    {
        // Именной предмет: бонусы заданы вручную, редкость «обычный».
        var named = new ItemInstance(TestItems.Amulet, 1, Rarity.Common, [Strength, Speed]);

        Assert.Equal(2, named.Affixes.Count);
    }

    [Fact]
    public void Affixes_CopiedFromCallerList()
    {
        var list = new List<AffixRoll> { Strength };
        var item = new ItemInstance(TestItems.Amulet, 1, Rarity.Uncommon, list);

        list.Add(Speed);

        Assert.Single(item.Affixes);
    }

    [Fact]
    public void DuplicateAffixId_Throws()
    {
        var copy = new AffixRoll("strength", StatId.Strength, ModifierKind.Flat, 5f);

        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemInstance(TestItems.Amulet, 1, Rarity.Rare, [Strength, copy]));
        Assert.Equal("affixes", ex.ParamName);
    }

    [Fact]
    public void BadInput_Throws()
    {
        var level = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ItemInstance(TestItems.Amulet, 0, Rarity.Common, []));
        Assert.Equal("level", level.ParamName);

        var rarity = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ItemInstance(TestItems.Amulet, 1, (Rarity)99, []));
        Assert.Equal("rarity", rarity.ParamName);

        Assert.Throws<ArgumentNullException>(() => new ItemInstance(null!, 1, Rarity.Common, []));
        Assert.Throws<ArgumentNullException>(() => new ItemInstance(TestItems.Amulet, 1, Rarity.Common, [null!]));
    }

    [Fact]
    public void NamedId_NullByDefault_SetByOverload()
    {
        var plain = new ItemInstance(TestItems.Sword, 1, Rarity.Rare, []);
        var named = new ItemInstance(TestItems.Sword, 1, Rarity.Rare, [], "dawn_blade");
        var explicitNull = new ItemInstance(TestItems.Sword, 1, Rarity.Rare, [], null);

        Assert.Null(plain.NamedId);
        Assert.False(plain.IsNamed);
        Assert.Equal("dawn_blade", named.NamedId);
        Assert.True(named.IsNamed);
        Assert.Null(explicitNull.NamedId);
    }

    [Fact]
    public void NamedId_Empty_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ItemInstance(TestItems.Sword, 1, Rarity.Rare, [], ""));
        Assert.Throws<ArgumentException>(() => new ItemInstance(TestItems.Sword, 1, Rarity.Rare, [], " "));
    }
}
