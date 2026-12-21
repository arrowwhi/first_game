namespace Game.Core.Items;

/// <summary>
/// Переносы между рюкзаком и экипировкой. Каждая операция атомарна: сначала проверяется всё,
/// и при отказе не меняются ни экипировка, ни рюкзак, ни характеристики.
/// При успехе сначала меняется экипировка (и рассылает свои события), затем рюкзак.
/// </summary>
public static class ItemTransfer
{
    /// <summary>
    /// Надевает предмет из ячейки рюкзака. Предмет уходит из рюкзака; если место было занято,
    /// прежний предмет встаёт в ту же ячейку, иначе следующие ячейки сдвигаются.
    /// Отказ, если <see cref="Equipment.CanEquip"/> вернул false или прежний предмет уже лежит в рюкзаке.
    /// </summary>
    /// <returns><c>true</c> — надет, <c>false</c> — отказ без изменений.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Номер ячейки вне [0, Count) или место вне перечисления.</exception>
    public static bool EquipFromBackpack(Equipment equipment, Backpack backpack, int index, EquipSlot slot)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(backpack);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, backpack.Count);

        ItemInstance item = backpack.Items[index];
        if (!equipment.CanEquip(item, slot))
            return false;
        // Иначе в рюкзаке оказались бы два одинаковых экземпляра.
        if (equipment.Get(slot) is { } current && backpack.Contains(current))
            return false;

        // Все проверки пройдены: дальше обе операции гарантированно успешны.
        equipment.TryEquip(item, slot, out ItemInstance? previous);
        if (previous is not null)
            backpack.ReplaceAt(index, previous);
        else
            backpack.RemoveAt(index);
        return true;
    }

    /// <summary>
    /// Снимает предмет из места в конец рюкзака. Отказ, если место пусто, рюкзак полон
    /// или этот экземпляр уже лежит в рюкзаке.
    /// </summary>
    /// <returns><c>true</c> — снят, <c>false</c> — отказ без изменений.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Место вне перечисления.</exception>
    public static bool UnequipToBackpack(Equipment equipment, Backpack backpack, EquipSlot slot)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(backpack);

        if (equipment.Get(slot) is not { } item)
            return false;
        if (backpack.IsFull || backpack.Contains(item))
            return false;

        equipment.Unequip(slot);
        backpack.TryAdd(item);
        return true;
    }
}
