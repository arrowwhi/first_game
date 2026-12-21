namespace Game.Core.Abilities;

/// <summary>
/// Способности одного захода: сколько раз взята каждая и что стоит в слотах Q и E.
/// Живёт только внутри захода, между заходами не сохраняется.
/// <para>
/// Принятое решение: применяемая способность, вытесненная из слота, остаётся «взятой» —
/// её счётчик не уменьшается, поэтому до конца захода она больше не предлагается.
/// </para>
/// События рассылаются после того, как взятие применено целиком: сначала <see cref="Taken"/>,
/// затем, если менялся слот, <see cref="SlotChanged"/>.
/// </summary>
public sealed class RunAbilities
{
    private readonly Dictionary<string, int> _taken = new();

    // Индекс = (int)ActiveSlot - 1: [0] — Q, [1] — E.
    private readonly AbilitySpec?[] _slots = new AbilitySpec?[2];

    /// <summary>Способность взята; аргументы — она сама и сколько раз она теперь взята.</summary>
    // event — список обработчиков (как std::vector<std::function<...>>), вызвать который может только этот класс.
    public event Action<AbilitySpec, int>? Taken;

    /// <summary>Содержимое слота изменилось; аргументы — слот и что в нём теперь.</summary>
    public event Action<ActiveSlot, AbilitySpec?>? SlotChanged;

    /// <summary>Сколько раз способность с этим Id взята в этом заходе; не взятая — 0.</summary>
    public int TimesTaken(string id) => _taken.GetValueOrDefault(id);

    /// <summary>Можно ли взять ещё раз: взятий меньше предела.</summary>
    public bool CanTake(AbilitySpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return TimesTaken(spec.Id) < spec.MaxTakes;
    }

    /// <summary>Что стоит в слоте; <c>null</c> — слот пуст.</summary>
    public AbilitySpec? GetSlot(ActiveSlot slot) => _slots[Index(slot)];

    /// <summary>
    /// Нужно ли спросить игрока, какой слот заменить: способность применяемая и оба слота заняты.
    /// Тогда в <see cref="Take"/> обязателен аргумент <c>replace</c>.
    /// </summary>
    public bool NeedsSlotChoice(AbilitySpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return spec.Kind == AbilityKind.Active && FreeSlot() is null;
    }

    /// <summary>
    /// Берёт способность. Пассивная только увеличивает счётчик. Применяемая встаёт в первый свободный слот
    /// (Q, затем E); если оба заняты, встаёт в слот <paramref name="replace"/>, а прежняя уходит из слота,
    /// оставаясь взятой.
    /// </summary>
    /// <param name="replace">Какой слот заменить. Задаётся, только когда <see cref="NeedsSlotChoice"/> вернул true.</param>
    /// <exception cref="InvalidOperationException">Предел взятий исчерпан (<see cref="CanTake"/> вернул false).</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="replace"/> задан, когда выбирать нечего, или не задан, когда оба слота заняты.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="replace"/> — число вне <see cref="ActiveSlot"/>.</exception>
    public void Take(AbilitySpec spec, ActiveSlot? replace = null)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (replace is { } requested && !Enum.IsDefined(requested))
            throw new ArgumentOutOfRangeException(nameof(replace), replace, "Неизвестный слот.");
        if (!CanTake(spec))
            throw new InvalidOperationException($"Способность {spec.Id} уже взята {spec.MaxTakes} раз, это предел.");

        ActiveSlot? changedSlot = null;
        if (spec.Kind == AbilityKind.Active)
        {
            changedSlot = ChooseSlot(replace);
        }
        else if (replace is not null)
        {
            throw new ArgumentException("Пассивная способность слот не занимает.", nameof(replace));
        }

        // Все проверки пройдены, дальше только изменение состояния.
        int times = TimesTaken(spec.Id) + 1;
        _taken[spec.Id] = times;
        if (changedSlot is { } slot)
            _slots[Index(slot)] = spec;

        Taken?.Invoke(spec, times);
        if (changedSlot is { } changed)
            SlotChanged?.Invoke(changed, spec);
    }

    // Куда встанет применяемая: в первый свободный слот или в заданный, если свободных нет.
    private ActiveSlot ChooseSlot(ActiveSlot? replace)
    {
        if (FreeSlot() is { } free)
        {
            if (replace is not null)
                throw new ArgumentException("Есть свободный слот, заменять нечего.", nameof(replace));
            return free;
        }

        // Что такой слот существует, Take уже проверил.
        return replace ?? throw new ArgumentException("Оба слота заняты: укажите, какой заменить.", nameof(replace));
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
