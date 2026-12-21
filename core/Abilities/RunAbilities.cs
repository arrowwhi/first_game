namespace Game.Core.Abilities;

/// <summary>
/// Способности одного захода: сколько раз взята каждая и что стоит в слотах Q и E.
/// Живёт только внутри захода, между заходами не сохраняется.
/// <para>
/// Применяемых за заход ровно две, по одной на слот. Слот только заполняется: заменить взятую
/// применяемую или взять третью нельзя. Усиление берётся, только когда его применяемая уже взята.
/// </para>
/// События рассылаются после того, как взятие применено целиком: сначала <see cref="Taken"/>,
/// затем, если заполнился слот, <see cref="SlotFilled"/>.
/// </summary>
public sealed class RunAbilities
{
    private readonly Dictionary<string, int> _taken = new();

    // Индекс = (int)ActiveSlot - 1: [0] — Q, [1] — E.
    private readonly AbilitySpec?[] _slots = new AbilitySpec?[2];

    /// <summary>Способность взята; аргументы — она сама и сколько раз она теперь взята.</summary>
    // event — список обработчиков (как std::vector<std::function<...>>), вызвать который может только этот класс.
    public event Action<AbilitySpec, int>? Taken;

    /// <summary>Применяемая встала в свободный слот; аргументы — слот и способность в нём.</summary>
    public event Action<ActiveSlot, AbilitySpec>? SlotFilled;

    /// <summary>Есть ли свободный слот, то есть можно ли ещё взять применяемую.</summary>
    public bool HasFreeSlot => FreeSlot() is not null;

    /// <summary>Сколько раз способность с этим Id взята в этом заходе; не взятая — 0.</summary>
    public int TimesTaken(string id) => _taken.GetValueOrDefault(id);

    /// <summary>
    /// Можно ли взять способность сейчас: взятий меньше предела; у применяемой — есть свободный слот;
    /// у усиления — его применяемая уже взята. Этим же правилом пользуется <see cref="AbilityOffer"/>.
    /// </summary>
    public bool CanTake(AbilitySpec spec) => RefusalReason(spec) is null;

    /// <summary>Что стоит в слоте; <c>null</c> — слот пуст.</summary>
    public AbilitySpec? GetSlot(ActiveSlot slot) => _slots[Index(slot)];

    /// <summary>В каком слоте стоит применяемая с этим Id; <c>null</c> — её нет ни в одном.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> равен <c>null</c>.</exception>
    public ActiveSlot? SlotOf(string id)
    {
        // Без проверки null совпал бы с пустым слотом: `?.` у пустого слота тоже даёт null.
        ArgumentNullException.ThrowIfNull(id);

        foreach (ActiveSlot slot in Enum.GetValues<ActiveSlot>())
        {
            if (_slots[Index(slot)]?.Id == id)
                return slot;
        }

        return null;
    }

    /// <summary>
    /// Берёт способность. Пассивная и усиление только увеличивают счётчик.
    /// Применяемая встаёт в первый свободный слот: сначала Q, потом E.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Взять нельзя (<see cref="CanTake"/> вернул false): предел исчерпан, нет свободного слота
    /// или применяемая для усиления не взята. Состояние при этом не меняется, событий нет.
    /// </exception>
    public void Take(AbilitySpec spec)
    {
        if (RefusalReason(spec) is { } reason)
            throw new InvalidOperationException(reason);

        // Все проверки пройдены, дальше только изменение состояния.
        int times = TimesTaken(spec.Id) + 1;
        _taken[spec.Id] = times;
        ActiveSlot? filled = null;
        if (spec.Kind == AbilityKind.Active)
        {
            // Что свободный слот есть, проверил RefusalReason.
            ActiveSlot slot = FreeSlot()!.Value;
            _slots[Index(slot)] = spec;
            filled = slot;
        }

        Taken?.Invoke(spec, times);
        if (filled is { } filledSlot)
            SlotFilled?.Invoke(filledSlot, spec);
    }

    // Почему способность взять нельзя; null — можно. Одно правило и для CanTake, и для текста исключения в Take.
    private string? RefusalReason(AbilitySpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        if (TimesTaken(spec.Id) >= spec.MaxTakes)
            return $"Способность {spec.Id} уже взята {spec.MaxTakes} раз, это предел.";
        if (spec.Kind == AbilityKind.Active && FreeSlot() is null)
            return $"Применяемую {spec.Id} взять нельзя: обе применяемые на этот заход уже выбраны, заменить их нельзя.";
        // Upgrades у усиления не null: это проверил конструктор AbilitySpec; ! снимает предупреждение компилятора.
        if (spec.Kind == AbilityKind.Upgrade && TimesTaken(spec.Upgrades!) == 0)
            return $"Усиление {spec.Id} взять нельзя: применяемая {spec.Upgrades} ещё не взята.";
        return null;
    }

    private ActiveSlot? FreeSlot()
    {
        foreach (ActiveSlot slot in Enum.GetValues<ActiveSlot>())
        {
            if (_slots[Index(slot)] is null)
                return slot;
        }

        return null;
    }

    private static int Index(ActiveSlot slot) =>
        Enum.IsDefined(slot)
            ? (int)slot - 1
            : throw new ArgumentOutOfRangeException(nameof(slot), slot, "Неизвестный слот.");
}
