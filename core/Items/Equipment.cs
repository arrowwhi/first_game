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
/// <para>
/// Правило класса (DESIGN.md, 6.6): в места для оружия встаёт только оружие класса героя (<see cref="Class"/>),
/// в место щита — только щит этого класса и только у класса со слотом щита (<see cref="HasShieldSlot"/>).
/// Броня и амулет без класса, их надевает любой. Класс задаёт профиль героя (<c>HeroProfile</c>); экипировка,
/// созданная отдельно, без класса (<see cref="HeroClass.None"/>): тогда проверки класса нет и слот щита есть.
/// </para>
/// Отказ (неподходящее место, предмет уже надет, чужой класс) возвращается как <c>false</c> и ничего не меняет;
/// причину отдаёт <see cref="CheckEquip"/>. Исключения — только на ошибки вызова: <c>null</c>, число вне перечисления.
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

    /// <summary>
    /// Класс героя: чьё оружие и щит принимают места. <see cref="HeroClass.None"/> — класс не задан, проверки класса нет.
    /// Меняет только профиль героя через <see cref="SetClass"/>.
    /// </summary>
    public HeroClass Class { get; private set; } = HeroClass.None;

    /// <summary>Есть ли у класса героя слот щита. Без класса — есть.</summary>
    public bool HasShieldSlot { get; private set; } = true;

    /// <summary>Какое из двух мест для оружия сейчас в руках. Вначале <see cref="EquipSlot.Weapon1"/>.</summary>
    public EquipSlot ActiveWeapon { get; private set; } = EquipSlot.Weapon1;

    /// <summary>Предмет в активном месте для оружия; <c>null</c> — руки пусты.</summary>
    public ItemInstance? ActiveWeaponItem => Get(ActiveWeapon);

    /// <summary>Щит надет и его модификаторы сейчас действуют.</summary>
    public bool IsShieldActive => _items[Index(EquipSlot.Shield)] is { } shield && _applied.Contains(shield);

    /// <summary>
    /// Предметы, чьи модификаторы сейчас висят на характеристиках, в порядке мест: все надетые, кроме щита,
    /// когда в руках не оружие ближнего боя. Новый массив при каждом вызове. По нему герой в заходе
    /// повторяет модификаторы профиля на своём блоке (<c>HeroStatsMirror</c>).
    /// </summary>
    public IReadOnlyList<ItemInstance> ActiveItems()
    {
        var items = new List<ItemInstance>();
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
        {
            if (_items[Index(slot)] is { } item && _applied.Contains(item))
                items.Add(item);
        }

        return items.ToArray();
    }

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
    /// Можно ли надеть предмет в место. Порядок проверок и причины отказа — <see cref="EquipRefusal"/>:
    /// тип подходит к месту (<see cref="EquipSlotExtensions.Accepts"/>), этот экземпляр ещё нигде не надет,
    /// у класса есть слот щита (если это щит), класс предмета равен классу героя (если у предмета есть класс,
    /// а у экипировки задан класс). Только отвечает, ничего не меняет.
    /// </summary>
    /// <returns><see cref="EquipRefusal.None"/> — можно надеть, иначе первая не прошедшая проверка.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="EquipSlot"/>.</exception>
    public EquipRefusal CheckEquip(ItemInstance item, EquipSlot slot)
    {
        ArgumentNullException.ThrowIfNull(item);
        Index(slot); // только проверка: бросит на число вне перечисления
        if (!slot.Accepts(item.Slot))
            return EquipRefusal.WrongSlot;
        if (SlotOf(item) is not null)
            return EquipRefusal.AlreadyEquipped;
        return ClassRefusal(item, Class, HasShieldSlot);
    }

    /// <summary>Можно ли надеть предмет в место: <see cref="CheckEquip"/> без отказа.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="EquipSlot"/>.</exception>
    public bool CanEquip(ItemInstance item, EquipSlot slot) => CheckEquip(item, slot) == EquipRefusal.None;

    /// <summary>
    /// Подходит ли предмет классу: <see cref="EquipRefusal.NoShieldSlot"/>, <see cref="EquipRefusal.WrongClass"/>
    /// или <see cref="EquipRefusal.None"/>. Место и «уже надет» не проверяются. Класс <see cref="HeroClass.None"/>
    /// принимает всё; предмет без класса (броня, амулет) подходит любому классу.
    /// </summary>
    public static EquipRefusal ClassRefusal(ItemInstance item, HeroClass heroClass, bool hasShieldSlot)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Slot == ItemSlot.Shield && !hasShieldSlot)
            return EquipRefusal.NoShieldSlot;
        if (heroClass != HeroClass.None && item.HeroClass != HeroClass.None && item.HeroClass != heroClass)
            return EquipRefusal.WrongClass;
        return EquipRefusal.None;
    }

    /// <summary>
    /// Меняет класс экипировки. Содержимое мест не трогает: вызывающий (<c>HeroProfile</c>) заранее снимает всё,
    /// что новому классу не подходит. Модификаторы не меняются: предметы те же.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Класс вне перечисления.</exception>
    /// <exception cref="InvalidOperationException">В местах лежит то, что новый класс не принимает: ничего не изменилось.</exception>
    // internal — только для профиля героя: снаружи сборки класс экипировки не меняют (как friend в C++).
    internal void SetClass(HeroClass heroClass, bool hasShieldSlot)
    {
        if (!Enum.IsDefined(heroClass))
            throw new ArgumentOutOfRangeException(nameof(heroClass), heroClass, "Неизвестный класс героя.");
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
        {
            if (_items[Index(slot)] is { } item && ClassRefusal(item, heroClass, hasShieldSlot) != EquipRefusal.None)
                throw new InvalidOperationException(
                    $"Предмет {item.Base.Id} в месте {slot} не подходит классу {heroClass}: сначала его нужно снять.");
        }

        Class = heroClass;
        HasShieldSlot = hasShieldSlot;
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
    /// Меняет местами содержимое двух мест, например оружие между <see cref="EquipSlot.Weapon1"/> и
    /// <see cref="EquipSlot.Weapon2"/>. Одно из мест может быть пустым: тогда предмет просто переходит в другое.
    /// Модификаторы предметов остаются на герое (оба предмета надеты и до, и после), но может включиться
    /// или выключиться щит: активное место остаётся тем же, а оружие в нём сменилось.
    /// <para>
    /// Отказ (ничего не меняется, событий нет): одно и то же место, оба места пусты, предмет не подходит
    /// к месту, куда переходит (<see cref="EquipSlotExtensions.Accepts"/>), или классу (<see cref="ClassRefusal"/>).
    /// Поэтому меняться могут только два места для оружия: у остальных типов место одно.
    /// </para>
    /// События: <see cref="SlotChanged"/> для <paramref name="a"/>, затем для <paramref name="b"/>,
    /// затем, если щит переключился, <see cref="ShieldActiveChanged"/>.
    /// </summary>
    /// <returns><c>true</c> — поменялись, <c>false</c> — отказ.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Число вне <see cref="EquipSlot"/>.</exception>
    public bool TrySwap(EquipSlot a, EquipSlot b)
    {
        ItemInstance? itemA = _items[Index(a)];
        ItemInstance? itemB = _items[Index(b)];
        if (a == b || (itemA is null && itemB is null))
            return false;
        if (itemA is not null && (!b.Accepts(itemA.Slot) || ClassRefusal(itemA, Class, HasShieldSlot) != EquipRefusal.None))
            return false;
        if (itemB is not null && (!a.Accepts(itemB.Slot) || ClassRefusal(itemB, Class, HasShieldSlot) != EquipRefusal.None))
            return false;

        bool shieldWasActive = IsShieldActive;
        _items[Index(a)] = itemB;
        _items[Index(b)] = itemA;
        SyncModifiers();

        SlotChanged?.Invoke(a, itemB);
        SlotChanged?.Invoke(b, itemA);
        RaiseShieldIfChanged(shieldWasActive);
        return true;
    }

    /// <summary>
    /// Куда надеть предмет одним действием (двойной щелчок в лагере). Не оружие — в единственное место своего типа,
    /// занято оно или нет. Оружие — в активное место, если оно пусто; иначе во второе место для оружия, если пусто
    /// оно; если заняты оба — в активное (прежнее оружие снимется). Только отвечает, ничего не меняет.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Тип предмета вне <see cref="ItemSlot"/>.</exception>
    public EquipSlot PreferredSlot(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Slot != ItemSlot.Weapon)
        {
            foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
            {
                if (slot.Accepts(item.Slot))
                    return slot;
            }

            throw new ArgumentOutOfRangeException(nameof(item), item.Slot, "Неизвестный тип предмета.");
        }

        EquipSlot other = ActiveWeapon == EquipSlot.Weapon1 ? EquipSlot.Weapon2 : EquipSlot.Weapon1;
        if (Get(ActiveWeapon) is null)
            return ActiveWeapon;
        return Get(other) is null ? other : ActiveWeapon;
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
