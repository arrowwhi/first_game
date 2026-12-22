using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Core.Tests.Items;

namespace Game.Core.Tests.Progression;

/// <summary>
/// Три класса героя для тестов, как в данных игры: воин (меч и щит), лучник (лук), маг (посох).
/// Базы — из <see cref="TestItems"/>, их Id совпадают с Id в справочниках тестов.
/// </summary>
internal static class TestClasses
{
    public static readonly HeroClassSpec Warrior = new(HeroClass.Warrior, hasShieldSlot: true,
    [
        new StartingItem(EquipSlot.Weapon1, TestItems.Sword.Id, Rarity.Common, 1),
        new StartingItem(EquipSlot.Shield, TestItems.Shield.Id, Rarity.Common, 1),
    ]);

    public static readonly HeroClassSpec Archer = new(HeroClass.Archer, hasShieldSlot: false,
        [new StartingItem(EquipSlot.Weapon1, TestItems.Bow.Id, Rarity.Common, 1)]);

    public static readonly HeroClassSpec Mage = new(HeroClass.Mage, hasShieldSlot: false,
        [new StartingItem(EquipSlot.Weapon1, TestItems.Staff.Id, Rarity.Common, 1)]);

    public static readonly HeroClassSpec[] All = [Warrior, Archer, Mage];

    /// <summary>Доля своего класса, как в данных игры.</summary>
    public const float OwnChance = 0.7f;

    /// <summary>Правила с тремя классами, воин по умолчанию.</summary>
    public static ProfileRules Rules(
        StatRules stats,
        LevelRules levels,
        DifficultyRules difficulty,
        int backpackCapacity,
        ShopRules? shop = null,
        PriceRules? prices = null) =>
        new(stats, levels, difficulty, backpackCapacity, All, HeroClass.Warrior, OwnChance, shop, prices);
}
