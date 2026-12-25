using Game.Core.Combat;
using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class ItemBaseSpecTests
{
    [Fact]
    public void Weapon_KeepsMainProperties()
    {
        ItemBaseSpec sword = TestItems.Sword;

        Assert.Equal(ItemSlot.Weapon, sword.Slot);
        Assert.Equal(WeaponType.Melee, sword.WeaponType);
        Assert.Equal(10f, sword.Damage);
        Assert.Equal(1.5f, sword.AttackSpeed);
        Assert.Equal(2f, sword.Range);
        Assert.Equal(0f, sword.Armor);
        Assert.Equal(0f, sword.ShieldDurability);
    }

    [Theory]
    [InlineData(1, 10f)]
    [InlineData(2, 11f)]
    [InlineData(11, 20f)]
    public void AtLevel_GrowsLinearly(int level, float expected)
    {
        Assert.Equal(expected, TestItems.Sword.AtLevel(10f, level), 0.0001f);
    }

    [Fact]
    public void AtLevel_ZeroGrowth_DoesNotChange()
    {
        var flat = new ItemBaseSpec("flat", ItemSlot.Amulet, levelGrowth: 0f);

        Assert.Equal(7f, flat.AtLevel(7f, 50));
    }

    [Fact]
    public void AtLevel_LevelBelowOne_Throws()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => TestItems.Sword.AtLevel(10f, 0));
        Assert.Equal("level", ex.ParamName);
    }

    [Fact]
    public void Armor_ZeroArmorAllowed()
    {
        var boots = new ItemBaseSpec("light_boots", ItemSlot.Boots, levelGrowth: 0f, armor: 0f);

        Assert.Equal(0f, boots.Armor);
    }

    [Fact]
    public void Weapon_WithoutWeaponType_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, damage: 1f, attackSpeed: 1f, range: 1f));
        Assert.Equal("weaponType", ex.ParamName);
    }

    [Theory]
    [InlineData(ItemSlot.Shield)]
    [InlineData(ItemSlot.Helmet)]
    [InlineData(ItemSlot.Amulet)]
    public void NonWeapon_WithWeaponType_Throws(ItemSlot slot)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", slot, 0f, weaponType: WeaponType.Melee,
                shieldDurability: slot == ItemSlot.Shield ? 1f : 0f,
                blockAngle: slot == ItemSlot.Shield ? 90f : 0f));
        Assert.Equal("weaponType", ex.ParamName);
    }

    [Theory]
    [InlineData(0f, 1f, 1f, "damage")]
    [InlineData(1f, 0f, 1f, "attackSpeed")]
    [InlineData(1f, 1f, -1f, "range")]
    [InlineData(float.NaN, 1f, 1f, "damage")]
    [InlineData(float.PositiveInfinity, 1f, 1f, "damage")]
    public void Weapon_NonPositiveMainProperty_Throws(float damage, float attackSpeed, float range, string param)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, WeaponType.Melee, damage, attackSpeed, range));
        Assert.Equal(param, ex.ParamName);
    }

    [Fact]
    public void Weapon_WithArmor_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, WeaponType.Melee, 1f, 1f, 1f, armor: 5f));
        Assert.Equal("armor", ex.ParamName);
    }

    [Fact]
    public void Armor_WithDamage_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Chest, 0f, damage: 5f, armor: 5f));
        Assert.Equal("damage", ex.ParamName);
    }

    [Fact]
    public void Armor_Negative_Throws()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ItemBaseSpec("x", ItemSlot.Helmet, 0f, armor: -1f));
        Assert.Equal("armor", ex.ParamName);
    }

    [Fact]
    public void Amulet_WithArmor_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Amulet, 0f, armor: 1f));
        Assert.Equal("armor", ex.ParamName);
    }

    [Theory]
    [InlineData(0f, 90f, "shieldDurability")]
    [InlineData(10f, 0f, "blockAngle")]
    [InlineData(10f, 361f, "blockAngle")]
    public void Shield_BadMainProperty_Throws(float durability, float angle, string param)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ItemBaseSpec("x", ItemSlot.Shield, 0f, shieldDurability: durability, blockAngle: angle));
        Assert.Equal(param, ex.ParamName);
    }

    [Fact]
    public void NonShield_WithBlockAngle_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Boots, 0f, blockAngle: 90f));
        Assert.Equal("blockAngle", ex.ParamName);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void BadLevelGrowth_Throws(float growth)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new ItemBaseSpec("x", ItemSlot.Amulet, growth));
        Assert.Equal("levelGrowth", ex.ParamName);
    }

    [Fact]
    public void EmptyId_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => new ItemBaseSpec(" ", ItemSlot.Amulet, 0f));
        Assert.Equal("id", ex.ParamName);
    }

    [Fact]
    public void UnknownSlotOrWeaponType_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemBaseSpec("x", (ItemSlot)99, 0f));
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, (WeaponType)99, 1f, 1f, 1f));
        Assert.Equal("weaponType", ex.ParamName);
    }

    [Fact]
    public void HeroClass_RequiredForWeaponAndShield_ForbiddenForOthers()
    {
        Assert.Equal(ClassIds.Warrior, TestItems.Sword.HeroClass);
        Assert.Equal(HeroClassId.None, TestItems.Helmet.HeroClass);
        Assert.Equal(ClassIds.Archer, TestItems.Make(TestItems.Bow).HeroClass);

        var ex = Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, WeaponType.Melee, 1f, 1f, 1f));
        Assert.Equal("heroClass", ex.ParamName);
        Assert.Equal("heroClass", Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Shield, 0f, shieldDurability: 1f, blockAngle: 90f)).ParamName);
        Assert.Equal("heroClass", Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Chest, 0f, armor: 1f, heroClass: ClassIds.Mage)).ParamName);
        Assert.Throws<ArgumentNullException>(() =>
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, WeaponType.Melee, 1f, 1f, 1f, heroClass: null!));
        Assert.Throws<ArgumentException>(() =>
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, WeaponType.Melee, 1f, 1f, 1f, heroClass: " "));
        // Списка классов запись не знает: незнакомый Id принимает, его ловят проверки данных.
        Assert.Equal("no_such_class",
            new ItemBaseSpec("x", ItemSlot.Weapon, 0f, WeaponType.Melee, 1f, 1f, 1f, heroClass: "no_such_class").HeroClass);
    }
}
