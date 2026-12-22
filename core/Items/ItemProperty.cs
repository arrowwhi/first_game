namespace Game.Core.Items;

/// <summary>
/// Главное свойство предмета — число, которое задаёт база (DESIGN.md, 6.3, «Генерация предметов»):
/// у оружия урон, скорость атаки и дальность; у шлема, нагрудника и сапог броня; у щита прочность и угол блока;
/// у амулета главного свойства нет. Нужно подсказке и сравнению предметов, чтобы обходить свойства списком.
/// Числа явные, как у остальных перечислений Core: не переставлять и не переиспользовать.
/// </summary>
public enum ItemProperty
{
    /// <summary>Урон оружия с учётом уровня (<see cref="ItemInstance.Damage"/>).</summary>
    Damage = 1,

    /// <summary>Ударов в секунду (<see cref="ItemInstance.AttackSpeed"/>).</summary>
    AttackSpeed = 2,

    /// <summary>Дальность атаки в метрах (<see cref="ItemInstance.Range"/>).</summary>
    Range = 3,

    /// <summary>Броня с учётом уровня (<see cref="ItemInstance.Armor"/>).</summary>
    Armor = 4,

    /// <summary>Прочность щита с учётом уровня (<see cref="ItemInstance.ShieldDurability"/>).</summary>
    ShieldDurability = 5,

    /// <summary>Угол сектора блока в градусах (<see cref="ItemInstance.BlockAngle"/>).</summary>
    BlockAngle = 6,
}

/// <summary>Какие главные свойства есть у типа предмета и как прочитать их у предмета.</summary>
public static class ItemPropertyExtensions
{
    private static readonly ItemProperty[] WeaponProperties = [ItemProperty.Damage, ItemProperty.AttackSpeed, ItemProperty.Range];
    private static readonly ItemProperty[] ArmorProperties = [ItemProperty.Armor];
    private static readonly ItemProperty[] ShieldProperties = [ItemProperty.ShieldDurability, ItemProperty.BlockAngle];
    private static readonly ItemProperty[] NoProperties = [];

    /// <summary>
    /// Главные свойства типа предмета по возрастанию числа <see cref="ItemProperty"/>. У амулета список пуст.
    /// Возвращается один и тот же список при каждом вызове.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="ItemSlot"/>.</exception>
    public static IReadOnlyList<ItemProperty> MainProperties(this ItemSlot slot) => slot switch
    {
        ItemSlot.Weapon => WeaponProperties,
        ItemSlot.Shield => ShieldProperties,
        ItemSlot.Helmet or ItemSlot.Chest or ItemSlot.Boots => ArmorProperties,
        ItemSlot.Amulet => NoProperties,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "Неизвестный тип предмета."),
    };

    /// <summary>Значение свойства у предмета. Свойство чужого типа равно нулю, как поле базы.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="ItemProperty"/>.</exception>
    public static float ValueOf(this ItemInstance item, ItemProperty property)
    {
        ArgumentNullException.ThrowIfNull(item);
        return property switch
        {
            ItemProperty.Damage => item.Damage,
            ItemProperty.AttackSpeed => item.AttackSpeed,
            ItemProperty.Range => item.Range,
            ItemProperty.Armor => item.Armor,
            ItemProperty.ShieldDurability => item.ShieldDurability,
            ItemProperty.BlockAngle => item.BlockAngle,
            _ => throw new ArgumentOutOfRangeException(nameof(property), property, "Неизвестное свойство."),
        };
    }
}
