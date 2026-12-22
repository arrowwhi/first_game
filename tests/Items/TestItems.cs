using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Tests.Items;

/// <summary>Общие базы и бонусы для тестов предметов. Числа свои и простые, баланс тут ни при чём.</summary>
internal static class TestItems
{
    public static readonly ItemBaseSpec Sword = new(
        "sword", ItemSlot.Weapon, levelGrowth: 0.1f,
        weaponType: WeaponType.Melee, damage: 10f, attackSpeed: 1.5f, range: 2f, heroClass: HeroClass.Warrior);

    public static readonly ItemBaseSpec Bow = new(
        "bow", ItemSlot.Weapon, levelGrowth: 0.1f,
        weaponType: WeaponType.Ranged, damage: 8f, attackSpeed: 1f, range: 15f, heroClass: HeroClass.Archer);

    public static readonly ItemBaseSpec Staff = new(
        "staff", ItemSlot.Weapon, levelGrowth: 0.1f,
        weaponType: WeaponType.Magic, damage: 12f, attackSpeed: 0.8f, range: 12f, heroClass: HeroClass.Mage);

    public static readonly ItemBaseSpec Shield = new(
        "shield", ItemSlot.Shield, levelGrowth: 0.1f, shieldDurability: 50f, blockAngle: 120f,
        heroClass: HeroClass.Warrior);

    public static readonly ItemBaseSpec Helmet = new("helmet", ItemSlot.Helmet, levelGrowth: 0.1f, armor: 5f);

    public static readonly ItemBaseSpec Chest = new("chest", ItemSlot.Chest, levelGrowth: 0.1f, armor: 10f);

    public static readonly ItemBaseSpec Boots = new("boots", ItemSlot.Boots, levelGrowth: 0.1f, armor: 3f);

    public static readonly ItemBaseSpec Amulet = new("amulet", ItemSlot.Amulet, levelGrowth: 0.1f);

    public static readonly StatRules Rules = new(new Dictionary<StatId, DerivedStatRule>());

    /// <summary>Предмет уровня 1 без бонусов либо с одним бонусом к Силе.</summary>
    public static ItemInstance Make(ItemBaseSpec itemBase, float strength = 0f) =>
        new(itemBase, 1, Rarity.Common,
            strength == 0f ? [] : [new AffixRoll("strength", StatId.Strength, ModifierKind.Flat, strength)]);

    /// <summary>Итоги всех характеристик: по ним проверяем, что блок не изменился.</summary>
    public static Dictionary<StatId, float> Snapshot(StatBlock stats) =>
        Enum.GetValues<StatId>().ToDictionary(id => id, stats.Get);
}
