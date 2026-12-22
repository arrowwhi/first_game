using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Предмет, с которым начинает новый герой: место, Id базы, редкость и уровень (DESIGN.md, 6.3).
/// Бонусов у стартового предмета нет. Предмет из записи собирает <see cref="HeroProfile.CreateNew"/>,
/// базу он берёт из справочника по <see cref="BaseId"/>: подходит ли база к месту, проверяется там.
/// </summary>
// record с явным конструктором и свойствами только для чтения, как ItemBaseSpec: в C++ это класс
// с проверкой в конструкторе и одними const-геттерами.
public sealed record StartingItem
{
    /// <param name="slot">Место на герое.</param>
    /// <param name="baseId">Id базы предмета (имя файла <c>.tres</c> базы). Не пустой.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="level">Уровень предмета, не меньше 1.</param>
    /// <exception cref="ArgumentException">Пустой Id базы.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Место или редкость вне перечисления, уровень меньше 1.</exception>
    public StartingItem(EquipSlot slot, string baseId, Rarity rarity, int level)
    {
        if (!Enum.IsDefined(slot))
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Неизвестное место.");
        ArgumentException.ThrowIfNullOrWhiteSpace(baseId);
        if (!Enum.IsDefined(rarity))
            throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость.");
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);

        Slot = slot;
        BaseId = baseId;
        Rarity = rarity;
        Level = level;
    }

    public EquipSlot Slot { get; }

    public string BaseId { get; }

    public Rarity Rarity { get; }

    public int Level { get; }
}
