namespace Game.Core.Items;

/// <summary>
/// Переносы между рюкзаком и экипировкой. Каждая операция атомарна: сначала проверяется всё,
/// и при отказе не меняются ни экипировка, ни рюкзак, ни характеристики.
/// При успехе сначала меняется экипировка (и рассылает свои события), затем рюкзак.
/// <para>
/// Ограничение: атомарность держится, только пока подписчики событий экипировки, рюкзака и
/// <c>StatBlock</c> не меняют рюкзак и экипировку во время переноса. Проверки делаются до первого изменения,
/// и обработчик, который между двумя шагами переноса что-то надел, снял или положил, может сделать
/// второй шаг невозможным. Тогда метод бросает <see cref="InvalidOperationException"/>, а первый шаг остаётся сделанным.
/// </para>
/// </summary>
public static class ItemTransfer
{
    /// <summary>
    /// Надевает предмет из ячейки рюкзака. Предмет уходит из рюкзака; если место было занято,
    /// прежний предмет встаёт в ту же ячейку, иначе следующие ячейки сдвигаются.
    /// Отказ, если <see cref="Equipment.CheckEquip"/> нашёл причину (место, класс, слот щита) или прежний предмет
    /// уже лежит в рюкзаке. Рюкзак может быть переполнен (<see cref="Backpack.Count"/> больше вместимости после
    /// загрузки старого сохранения): число предметов при надевании не растёт, поэтому это не мешает.
    /// </summary>
    /// <returns><c>true</c> — надет, <c>false</c> — отказ без изменений.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Номер ячейки вне [0, Count) или место вне перечисления.</exception>
    /// <exception cref="InvalidOperationException">Подписчик изменил состояние во время переноса (см. описание класса).</exception>
    public static bool EquipFromBackpack(Equipment equipment, Backpack backpack, int index, EquipSlot slot) =>
        EquipFromBackpack(equipment, backpack, index, slot, out _);

    /// <summary>
    /// То же, что <see cref="EquipFromBackpack(Equipment, Backpack, int, EquipSlot)"/>, и причина отказа для интерфейса:
    /// <see cref="Equipment.CheckEquip"/>. Если отказ из-за того, что прежний предмет места уже лежит в рюкзаке
    /// (испорченное состояние), причина — <see cref="EquipRefusal.AlreadyEquipped"/>.
    /// </summary>
    /// <param name="reason"><see cref="EquipRefusal.None"/> при успехе, иначе причина отказа.</param>
    /// <returns><c>true</c> — надет, <c>false</c> — отказ без изменений.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Номер ячейки вне [0, Count) или место вне перечисления.</exception>
    /// <exception cref="InvalidOperationException">Подписчик изменил состояние во время переноса (см. описание класса).</exception>
    public static bool EquipFromBackpack(Equipment equipment, Backpack backpack, int index, EquipSlot slot, out EquipRefusal reason)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(backpack);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, backpack.Count);

        ItemInstance item = backpack.Items[index];
        reason = equipment.CheckEquip(item, slot);
        if (reason != EquipRefusal.None)
            return false;
        // Иначе в рюкзаке оказались бы два одинаковых экземпляра.
        if (equipment.Get(slot) is { } current && backpack.Contains(current))
        {
            reason = EquipRefusal.AlreadyEquipped;
            return false;
        }

        // Все проверки пройдены: дальше обе операции успешны, если подписчики не вмешались (см. описание класса).
        if (!equipment.TryEquip(item, slot, out ItemInstance? previous))
            throw new InvalidOperationException("Предмет не наделся после успешной проверки: состояние изменили во время переноса.");
        // Подписчик события экипировки мог сдвинуть рюкзак: тогда в ячейке index уже другой предмет.
        if (index >= backpack.Count || !ReferenceEquals(backpack.Items[index], item))
            throw new InvalidOperationException("Рюкзак изменили во время переноса: ячейка с надетым предметом сдвинулась.");
        // Подписчик мог положить снятый предмет в рюкзак: тогда ReplaceAt дал бы два одинаковых экземпляра.
        if (previous is not null && backpack.Contains(previous))
            throw new InvalidOperationException("Рюкзак изменили во время переноса: снятый предмет уже лежит в рюкзаке.");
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
    /// <exception cref="InvalidOperationException">Подписчик изменил рюкзак во время переноса (см. описание класса).</exception>
    public static bool UnequipToBackpack(Equipment equipment, Backpack backpack, EquipSlot slot)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(backpack);

        if (equipment.Get(slot) is not { } item)
            return false;
        if (backpack.IsFull || backpack.Contains(item))
            return false;

        equipment.Unequip(slot);
        // Проверка выше гарантирует место в рюкзаке; false значит, что подписчик события снятия изменил рюкзак.
        if (!backpack.TryAdd(item))
            throw new InvalidOperationException("Предмет не лёг в рюкзак после успешной проверки: состояние изменили во время переноса.");
        return true;
    }
}
