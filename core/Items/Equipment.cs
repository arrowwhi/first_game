using Game.Core.Combat;
using Game.Core.Stats;

namespace Game.Core.Items;

/// <summary>
/// Надетые предметы героя и их влияние на характеристики (DESIGN.md, 6.3).
/// Надетый предмет вешает свои модификаторы (<see cref="ItemInstance.Modifiers"/>) на <see cref="StatBlock"/>,
/// снятый убирает их через <see cref="StatBlock.RemoveBySource"/>.
/// <para>
/// Правило щита: модификаторы щита действуют, только если в активном месте для оружия лежит оружие
/// ближнего боя. Без оружия, с луком или посохом в руках щит выключен. Бонусы обоих оружий действуют всегда,
/// независимо от того, какое активно.
/// </para>
/// Отказ (неподходящее место, предмет уже надет) возвращается как <c>false</c> и ничего не меняет.
/// Исключения — только на ошибки вызова: <c>null</c>, число вне перечисления.
/// События рассылаются после того, как операция применена целиком, включая характеристики.
/// </summary>
public sealed class Equipment
{
    private readonly StatBlock _stats;

    // Индекс = (int)EquipSlot - 1.
    private readonly ItemInstance?[] _items = new ItemInstance?[Enum.GetValues<EquipSlot>().Length];

    // Предметы, чьи модификаторы сейчас висят на _stats. Сравнение по ссылке, как у указателей в std::set<T*>.
    private readonly HashSet<ItemInstance> _applied = new(ReferenceEqualityComparer.Instance);

    public Equipment(StatBlock stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        _stats = stats;
    }

    /// <summary>Содержимое места изменилось; аргументы — место и что в нём теперь (<c>null</c> — пусто).</summary>
    // event — список подписчиков, примерно std::vector<std::function<void(EquipSlot, ItemInstance*)>>.
    public event Action<EquipSlot, ItemInstance?>? SlotChanged;

    /// <summary>Активным стало другое место для оружия.</summary>
    public event Action<EquipSlot>? ActiveWeaponChanged;

    /// <summary>Модификаторы щита включились (<c>true</c>) или выключились (<c>false</c>).</summary>
    public event Action<bool>? ShieldActiveChanged;

    /// <summary>Какое из двух мест для оружия сейчас в руках. Вначале <see cref="EquipSlot.Weapon1"/>.</summary>
    public EquipSlot ActiveWeapon { get; private set; } = EquipSlot.Weapon1;

    /// <summary>Предмет в активном месте для оружия; <c>null</c> — руки пусты.</summary>
    public ItemInstance? ActiveWeaponItem => Get(ActiveWeapon);

    /// <summary>Щит надет и его модификаторы сейчас действуют.</summary>
    public bool IsShieldActive => _items[Index(EquipSlot.Shield)] is { } shield && _applied.Contains(shield);

    /// <summary>Что лежит в месте; <c>null</c> — пусто.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="EquipSlot"/>.</exception>
    public ItemInstance? Get(EquipSlot slot) => _items[Index(slot)];

    /// <summary>В каком месте надет этот экземпляр (по ссылке); <c>null</c> — не надет.</summary>
    public EquipSlot? SlotOf(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
        {
            if (ReferenceEquals(_items[Index(slot)], item))
                return slot;
        }

        return null;
    }

    /// <summary>
    /// Можно ли надеть предмет в место: тип предмета подходит к месту (<see cref="EquipSlotExtensions.Accepts"/>)
    /// и этот экземпляр ещё нигде не надет, в том числе в этом же месте.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="EquipSlot"/>.</exception>
    public bool CanEquip(ItemInstance item, EquipSlot slot)
    {
        ArgumentNullException.ThrowIfNull(item);
        Index(slot); // только проверка: бросит на число вне перечисления
        return slot.Accepts(item.Slot) && SlotOf(item) is null;
    }

    /// <summary>
    /// Надевает предмет. Прежний предмет из этого места снимается вместе с модификаторами и отдаётся
    /// через <paramref name="previous"/>. При отказе (<see cref="CanEquip"/> вернул false) ничего не меняется.
    /// </summary>
    /// <param name="previous">Снятый предмет; <c>null</c>, если место было пустым или был отказ.</param>
    /// <returns><c>true</c> — надет, <c>false</c> — отказ.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="EquipSlot"/>.</exception>
    // out-параметр — второй результат метода, как ссылка T*& в C++, которую функция обязана заполнить.
    // Пара «bool Try...(..., out x)» — обычный приём .NET для операций, которые могут не получиться.
    public bool TryEquip(ItemInstance item, EquipSlot slot, out ItemInstance? previous)
    {
        previous = null;
        if (!CanEquip(item, slot))
            return false;

        bool shieldWasActive = IsShieldActive;
        previous = _items[Index(slot)];
        _items[Index(slot)] = item;
        SyncModifiers();

        SlotChanged?.Invoke(slot, item);
        RaiseShieldIfChanged(shieldWasActive);
        return true;
    }

    /// <summary>Снимает предмет из места вместе с его модификаторами.</summary>
    /// <returns>Снятый предмет; <c>null</c>, если место было пустым (тогда ничего не меняется).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="EquipSlot"/>.</exception>
    public ItemInstance? Unequip(EquipSlot slot)
    {
        ItemInstance? item = _items[Index(slot)];
        if (item is null)
            return null;

        bool shieldWasActive = IsShieldActive;
        _items[Index(slot)] = null;
        SyncModifiers();

        SlotChanged?.Invoke(slot, null);
        RaiseShieldIfChanged(shieldWasActive);
        return item;
    }

    /// <summary>
    /// Делает активным одно из мест для оружия, даже пустое (тогда руки пусты и щит выключен).
    /// Если место уже активно, ничего не происходит.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Место не для оружия.</exception>
    public void SetActiveWeapon(EquipSlot slot)
    {
        if (!slot.IsWeapon())
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Активным может быть только место для оружия.");
        if (slot == ActiveWeapon)
            return;

        bool shieldWasActive = IsShieldActive;
        ActiveWeapon = slot;
        SyncModifiers();

        ActiveWeaponChanged?.Invoke(slot);
        RaiseShieldIfChanged(shieldWasActive);
    }

    // Приводит модификаторы на _stats к состоянию мест: висят модификаторы всех надетых предметов,
    // кроме щита, когда в руках не оружие ближнего боя. Снимаются те, что не должны висеть, затем
    // вешаются недостающие. Так одно место описывает правило для всех переходов.
    // Всё идёт одной пакетной правкой StatBlock: подписчики видят только итог до и после,
    // без промежуточных значений между снятием старых модификаторов и навешиванием новых.
    private void SyncModifiers() => _stats.Batch(() =>
    {
        var wanted = new HashSet<ItemInstance>(ReferenceEqualityComparer.Instance);
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
        {
            if (_items[Index(slot)] is { } item && (slot != EquipSlot.Shield || ShieldAllowed()))
                wanted.Add(item);
        }

        // ToArray — снимок: менять множество, пока по нему идёт foreach, нельзя (как инвалидация итераторов).
        foreach (ItemInstance item in _applied.ToArray())
        {
            if (wanted.Contains(item))
                continue;
            _stats.RemoveBySource(item);
            _applied.Remove(item);
        }

        foreach (ItemInstance item in wanted)
        {
            if (!_applied.Add(item))
                continue;
            foreach (Modifier modifier in item.Modifiers())
                _stats.AddModifier(modifier);
        }
    });

    private bool ShieldAllowed() => ActiveWeaponItem?.WeaponType == WeaponType.Melee;

    private void RaiseShieldIfChanged(bool wasActive)
    {
        bool isActive = IsShieldActive;
        if (isActive != wasActive)
            ShieldActiveChanged?.Invoke(isActive);
    }

    private static int Index(EquipSlot slot) =>
        Enum.IsDefined(slot)
            ? (int)slot - 1
            : throw new ArgumentOutOfRangeException(nameof(slot), slot, "Неизвестное место.");
}
