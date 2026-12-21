namespace Game.Core.Items;

/// <summary>
/// Место на герое, куда надевается предмет (DESIGN.md, 6.3). Отличается от <see cref="ItemSlot"/>:
/// мест для оружия два, а тип предмета «оружие» один.
/// Числа явные: в сохранениях хранится число, поэтому значения не переставлять и не переиспользовать.
/// </summary>
public enum EquipSlot
{
    Weapon1 = 1,
    Weapon2 = 2,
    Shield = 3,
    Helmet = 4,
    Chest = 5,
    Boots = 6,
    Amulet = 7,
}

/// <summary>Правило соответствия места и типа предмета.</summary>
public static class EquipSlotExtensions
{
    /// <summary>Одно из двух мест для оружия.</summary>
    public static bool IsWeapon(this EquipSlot slot) => slot is EquipSlot.Weapon1 or EquipSlot.Weapon2;

    /// <summary>
    /// Можно ли положить в это место предмет такого типа. Оружие подходит к обоим местам для оружия,
    /// остальные типы — только к своему месту. Числа вне перечислений ни к чему не подходят.
    /// </summary>
    // switch-выражение с шаблонами: каждая ветка — условие => значение, первая подошедшая побеждает.
    // В C++ ближе всего цепочка тернарных операторов, только компилятор ещё и проверяет полноту.
    public static bool Accepts(this EquipSlot slot, ItemSlot type) => slot switch
    {
        EquipSlot.Weapon1 or EquipSlot.Weapon2 => type == ItemSlot.Weapon,
        EquipSlot.Shield => type == ItemSlot.Shield,
        EquipSlot.Helmet => type == ItemSlot.Helmet,
        EquipSlot.Chest => type == ItemSlot.Chest,
        EquipSlot.Boots => type == ItemSlot.Boots,
        EquipSlot.Amulet => type == ItemSlot.Amulet,
        _ => false,
    };
}
