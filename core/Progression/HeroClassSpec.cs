using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Класс героя как данные (DESIGN.md, 6.6): есть ли слот щита и с каким оружием класс начинает. Список классов лежит
/// в правилах профиля (<see cref="ProfileRules.Classes"/>). Ресурс <c>HeroClassDef</c> в слое Godot отдаёт эту запись
/// через <c>ToSpec()</c>; имя класса для интерфейса живёт там же, в <c>DisplayName</c>.
/// <para>
/// Стартовый набор выдаётся один раз на класс: новой игре и первой смене на этот класс
/// (<see cref="HeroProfile.CreateNew"/>, <see cref="HeroProfile.TryChangeClass"/>).
/// Предметы набора встают только в места для оружия и в место щита: смена класса освобождает именно их.
/// Совпадает ли класс базы с классом, проверяется при выдаче, где есть справочник баз.
/// </para>
/// </summary>
// Класс, а не record: внутри массив, и сравнение record по значению сравнило бы его по ссылке.
public sealed class HeroClassSpec
{
    private readonly StartingItem[] _startingItems;

    /// <param name="heroClass">Класс. Не <see cref="HeroClass.None"/>.</param>
    /// <param name="hasShieldSlot">Есть ли у класса слот щита (у воина есть).</param>
    /// <param name="startingItems">Стартовый набор; места не повторяются. Может быть пустым.</param>
    /// <exception cref="ArgumentOutOfRangeException">Класс вне перечисления или <see cref="HeroClass.None"/>.</exception>
    /// <exception cref="ArgumentNullException">Список или его элемент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// Два предмета в одном месте, предмет не в месте для оружия и не в месте щита, или щит у класса без слота щита.
    /// </exception>
    public HeroClassSpec(HeroClass heroClass, bool hasShieldSlot, IEnumerable<StartingItem> startingItems)
    {
        if (!Enum.IsDefined(heroClass) || heroClass == HeroClass.None)
            throw new ArgumentOutOfRangeException(nameof(heroClass), heroClass, "Класс героя должен быть одним из классов, не None.");
        ArgumentNullException.ThrowIfNull(startingItems);

        // Своя копия: запись не меняется, даже если вызывающий потом поправит свой список.
        _startingItems = startingItems.ToArray();
        var slots = new HashSet<EquipSlot>();
        foreach (StartingItem item in _startingItems)
        {
            if (item is null)
                throw new ArgumentNullException(nameof(startingItems), "В стартовом наборе есть пустой элемент.");
            if (!item.Slot.IsWeapon() && item.Slot != EquipSlot.Shield)
                throw new ArgumentException(
                    $"Стартовый предмет класса {heroClass} в месте {item.Slot}: набор класса бывает только в местах оружия и щита.",
                    nameof(startingItems));
            if (item.Slot == EquipSlot.Shield && !hasShieldSlot)
                throw new ArgumentException($"У класса {heroClass} нет слота щита, а в стартовом наборе щит.", nameof(startingItems));
            if (!slots.Add(item.Slot))
                throw new ArgumentException($"Два стартовых предмета класса {heroClass} в месте {item.Slot}.", nameof(startingItems));
        }

        Class = heroClass;
        HasShieldSlot = hasShieldSlot;
    }

    public HeroClass Class { get; }

    /// <summary>Есть ли слот щита. Без него щит не надеть (<see cref="EquipRefusal.NoShieldSlot"/>).</summary>
    public bool HasShieldSlot { get; }

    /// <summary>Стартовый набор в порядке данных. Только для чтения.</summary>
    public IReadOnlyList<StartingItem> StartingItems => _startingItems;
}
