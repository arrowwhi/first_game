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
    public static readonly HeroClassSpec Warrior = new(ClassIds.Warrior, hasShieldSlot: true,
    [
        new StartingItem(EquipSlot.Weapon1, TestItems.Sword.Id, Rarity.Common, 1),
        new StartingItem(EquipSlot.Shield, TestItems.Shield.Id, Rarity.Common, 1),
    ]);

    public static readonly HeroClassSpec Archer = new(ClassIds.Archer, hasShieldSlot: false,
        [new StartingItem(EquipSlot.Weapon1, TestItems.Bow.Id, Rarity.Common, 1)]);

    public static readonly HeroClassSpec Mage = new(ClassIds.Mage, hasShieldSlot: false,
        [new StartingItem(EquipSlot.Weapon1, TestItems.Staff.Id, Rarity.Common, 1)]);

    public static readonly HeroClassSpec[] All = [Warrior, Archer, Mage];

    /// <summary>
    /// Те же три класса со своей стартовой базой, как в данных игры (шаг 13): 10 в главной характеристике класса —
    /// воин Сила, лучник Ловкость, маг Интеллект; остальные основные 0.
    /// </summary>
    public static readonly HeroClassSpec[] WithBases =
    [
        new(ClassIds.Warrior, true, Warrior.StartingItems, new Dictionary<StatId, float> { [StatId.Strength] = 10f }),
        new(ClassIds.Archer, false, Archer.StartingItems, new Dictionary<StatId, float> { [StatId.Agility] = 10f }),
        new(ClassIds.Mage, false, Mage.StartingItems, new Dictionary<StatId, float> { [StatId.Intelligence] = 10f }),
    ];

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
        new(stats, levels, difficulty, backpackCapacity, All, ClassIds.Warrior, OwnChance, shop, prices);

    /// <summary>Правила с тремя классами со своей стартовой базой (<see cref="WithBases"/>), воин по умолчанию.</summary>
    public static ProfileRules RulesWithBases(
        StatRules stats,
        LevelRules levels,
        DifficultyRules difficulty,
        int backpackCapacity,
        ShopRules? shop = null,
        PriceRules? prices = null) =>
        new(stats, levels, difficulty, backpackCapacity, WithBases, ClassIds.Warrior, OwnChance, shop, prices);
}
