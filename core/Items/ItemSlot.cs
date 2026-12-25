namespace Game.Core.Items;

/// <summary>
/// Тип предмета: что это за вещь и куда её можно надеть (см. <see cref="EquipSlot"/>).
/// Числа явные: в .tres и сохранениях хранится число, поэтому значения не переставлять и не переиспользовать.
/// </summary>
public enum ItemSlot
{
    /// <summary>Оружие: надевается в любое из двух мест для оружия.</summary>
    Weapon = 1,

    Shield = 2,
    Helmet = 3,
    Chest = 4,
    Boots = 5,
    Amulet = 6,
}

/// <summary>Вопросы к <see cref="ItemSlot"/>.</summary>
public static class ItemSlotExtensions
{
    /// <summary>Шлем, нагрудник или сапоги: у этих баз главное свойство — броня.</summary>
    public static bool IsArmor(this ItemSlot slot) => slot is ItemSlot.Helmet or ItemSlot.Chest or ItemSlot.Boots;

    /// <summary>Оружие или щит: у этих баз есть класс героя (<see cref="ItemBaseSpec.HeroClass"/>, DESIGN.md, 6.6).</summary>
    public static bool HasHeroClass(this ItemSlot slot) => slot is ItemSlot.Weapon or ItemSlot.Shield;
}
