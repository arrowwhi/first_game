using Game.Core.Items;
using Game.Core.Stats;
using Game.Core.Talents;

namespace Game.Core.Progression;

/// <summary>
/// Класс героя как данные (DESIGN.md, 6.6): есть ли слот щита, с каким оружием класс начинает, какая у него стартовая
/// база основных характеристик (<see cref="BasePrimaries"/>) и какие производные читает его приём на ПКМ
/// (<see cref="MoveStats"/>). Список классов лежит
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

    // null — своей базы у класса нет, профиль берёт её из LevelRules.
    private readonly Dictionary<StatId, float>? _basePrimaries;

    private readonly StatId[] _moveStats;

    /// <param name="heroClass">Id класса, у ресурса равен имени файла. Не пустой (<see cref="HeroClassId.None"/> — не класс).</param>
    /// <param name="hasShieldSlot">Есть ли у класса слот щита (у воина есть).</param>
    /// <param name="startingItems">Стартовый набор; места не повторяются. Может быть пустым.</param>
    /// <param name="basePrimaries">
    /// Стартовая база основных характеристик класса до раскладки очков (у воина Сила 10). Не указанная основная — 0.
    /// <c>null</c> — своей базы нет, профиль берёт общую из <see cref="LevelRules.StartingPrimary"/>.
    /// </param>
    /// <param name="moveStats">
    /// Производные, которые читает приём класса на ПКМ (у барьера — <see cref="StatId.BarrierCapacity"/>). Повторы
    /// убираются. <c>null</c> — приём своих характеристик не читает.
    /// </param>
    /// <param name="talents">Дерево талантов класса (DESIGN.md, 6.7); <c>null</c> — дерева нет.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Значение базы отрицательное или не конечное;
    /// характеристика приёма вне перечисления или основная.
    /// </exception>
    /// <exception cref="ArgumentNullException">Id класса, список или его элемент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// Пустой Id класса, два предмета в одном месте, предмет не в месте для оружия и не в месте щита, щит у класса без слота щита,
    /// ключ базы не основная характеристика или дерево талантов другого класса.
    /// </exception>
    // База и характеристики приёма — необязательные параметры в конце: прежние вызовы (класс, щит, набор)
    // компилируются как были.
    public HeroClassSpec(
        string heroClass,
        bool hasShieldSlot,
        IEnumerable<StartingItem> startingItems,
        IReadOnlyDictionary<StatId, float>? basePrimaries = null,
        IEnumerable<StatId>? moveStats = null,
        TalentTreeSpec? talents = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(heroClass);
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

        if (basePrimaries is not null)
        {
            // Своя копия, как у набора: запись не меняется, даже если вызывающий потом поправит свой словарь.
            _basePrimaries = new Dictionary<StatId, float>();
            foreach ((StatId id, float value) in basePrimaries)
            {
                if (!id.IsPrimary())
                    throw new ArgumentException($"База класса {heroClass}: {id} не основная характеристика.", nameof(basePrimaries));
                if (!float.IsFinite(value) || value < 0f)
                    throw new ArgumentOutOfRangeException(nameof(basePrimaries), value,
                        $"База {id} класса {heroClass} должна быть конечной и не меньше нуля.");
                _basePrimaries[id] = value;
            }
        }

        // Своя копия без повторов, как у набора.
        _moveStats = (moveStats ?? []).Distinct().ToArray();
        foreach (StatId id in _moveStats)
        {
            if (!id.IsDerived())
                throw new ArgumentOutOfRangeException(nameof(moveStats), id,
                    $"Характеристика приёма класса {heroClass} должна быть производной.");
        }

        if (talents is not null && talents.HeroClass != heroClass)
            throw new ArgumentException($"Классу {heroClass} дано дерево талантов класса {talents.HeroClass}.", nameof(talents));

        Class = heroClass;
        HasShieldSlot = hasShieldSlot;
        Talents = talents;
    }

    /// <summary>Id класса (<c>HeroClassDef.Id</c>).</summary>
    public string Class { get; }

    /// <summary>Есть ли слот щита. Без него щит не надеть (<see cref="EquipRefusal.NoShieldSlot"/>).</summary>
    public bool HasShieldSlot { get; }

    /// <summary>
    /// Производные, которые читает приём класса на ПКМ, в порядке данных: у барьера мага —
    /// <see cref="StatId.BarrierCapacity"/>, у переката и блока щитом — ничего (прочность щита идёт от слота щита).
    /// По ним и по <see cref="HasShieldSlot"/> интерфейс решает, какие производные показывать
    /// (<see cref="ClassStatRelevance"/>). Только для чтения.
    /// </summary>
    public IReadOnlyList<StatId> MoveStats => _moveStats;

    /// <summary>Дерево талантов класса; <c>null</c> — дерева нет. Раскладка очков — <see cref="HeroProfile.TalentsOf"/>.</summary>
    public TalentTreeSpec? Talents { get; }

    /// <summary>Стартовый набор в порядке данных. Только для чтения.</summary>
    public IReadOnlyList<StartingItem> StartingItems => _startingItems;

    /// <summary>
    /// Стартовая база основных характеристик класса; <c>null</c> — своей базы нет (база из <see cref="LevelRules"/>).
    /// Не указанная основная — 0. Только для чтения. Какая база у профиля сейчас — <see cref="HeroProfile.StartingPrimary"/>.
    /// </summary>
    public IReadOnlyDictionary<StatId, float>? BasePrimaries => _basePrimaries;

    /// <summary>
    /// Стартовая база основной характеристики по правилам этого класса: своя база, а без неё —
    /// <paramref name="levels"/> (<see cref="LevelRules.StartingPrimary"/>).
    /// </summary>
    /// <exception cref="ArgumentNullException">Правила уровней равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public float StartingPrimary(StatId primary, LevelRules levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        if (_basePrimaries is null)
            return levels.StartingPrimary(primary);
        if (!primary.IsPrimary())
            throw new ArgumentException($"{primary} не основная характеристика.", nameof(primary));
        return _basePrimaries.GetValueOrDefault(primary);
    }
}
