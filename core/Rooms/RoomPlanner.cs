namespace Game.Core.Rooms;

/// <summary>
/// Выбор комнат цепочки (PLAN.md, шаг 14, «Правила комнат»): первая комната, затем следующая через выбранный выход.
/// За каждым выходом заранее выбрана комната, вход следующей — напротив выхода. Число выходов от 1 до 3 по весам.
/// <para>
/// Комната выбирается по весу среди комнат нужного вида, открытых на этой глубине (<see cref="RoomSpec.MinDepth"/>).
/// Вида нет в наборе или ни одна его комната ещё не открыта — берётся <see cref="RoomKind.Combat"/>. Комната,
/// которая была прямо перед этой, не повторяется, если есть из чего выбрать.
/// </para>
/// <para>
/// Вся случайность — из переданного генератора: при одном зерне и одной последовательности вызовов цепочка та же.
/// </para>
/// </summary>
public sealed class RoomPlanner
{
    private readonly RoomSpec[] _pool;
    private readonly float[] _exitCountWeights;

    // Генератор захода: из него и только из него берётся вся случайность планировщика.
    private readonly Random _random;

    /// <param name="pool">Набор комнат. Копируется.</param>
    /// <param name="exitCountWeights">Веса числа выходов: элемент i — вес числа выходов i + 1. Ровно три. Копируется.</param>
    /// <param name="random">Генератор захода с зерном.</param>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// Данные неверны: текст — ошибки <see cref="Validate"/>. Сначала проверяется набор (<c>ParamName</c> — <c>pool</c>),
    /// затем веса (<c>exitCountWeights</c>): исключение называет первую группу с ошибками.
    /// </exception>
    public RoomPlanner(IReadOnlyList<RoomSpec> pool, IReadOnlyList<float> exitCountWeights, Random random)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(exitCountWeights);
        ArgumentNullException.ThrowIfNull(random);

        IReadOnlyList<string> poolErrors = ValidatePool(pool);
        if (poolErrors.Count > 0)
            throw new ArgumentException("Набор комнат неверен: " + string.Join(" ", poolErrors), nameof(pool));
        IReadOnlyList<string> weightErrors = ValidateExitCountWeights(exitCountWeights);
        if (weightErrors.Count > 0)
            throw new ArgumentException("Веса числа выходов неверны: " + string.Join(" ", weightErrors), nameof(exitCountWeights));

        // Свои копии: планировщик не меняется, даже если вызывающий потом поправит свои списки.
        _pool = pool.ToArray();
        _exitCountWeights = exitCountWeights.ToArray();
        _random = random;
    }

    /// <summary>
    /// Ошибки набора комнат и весов числа выходов текстом, по одной на строку списка; пустой список — данные верны.
    /// </summary>
    /// <exception cref="ArgumentNullException">Список равен <c>null</c>.</exception>
    public static IReadOnlyList<string> Validate(IReadOnlyList<RoomSpec> pool, IReadOnlyList<float> exitCountWeights)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(exitCountWeights);
        // Concat — склейка двух последовательностей, как два диапазона подряд в C++.
        return ValidatePool(pool).Concat(ValidateExitCountWeights(exitCountWeights)).ToList().AsReadOnly();
    }

    /// <summary>
    /// Ошибки весов числа выходов текстом; пустой список — веса верны. Весов ровно три (для 1, 2 и 3 выходов),
    /// каждый конечный и не меньше нуля, не все нулевые. Общее правило для <see cref="Validate"/> и для правил
    /// бесконечного режима (<c>Game.Core.Progression.EndlessRules.Validate</c>), где веса лежат в данных режима.
    /// </summary>
    /// <exception cref="ArgumentNullException">Список равен <c>null</c>.</exception>
    public static IReadOnlyList<string> ValidateExitCountWeights(IReadOnlyList<float> exitCountWeights)
    {
        ArgumentNullException.ThrowIfNull(exitCountWeights);

        var errors = new List<string>();
        if (exitCountWeights.Count != 3)
        {
            errors.Add($"Весов числа выходов {exitCountWeights.Count}, нужно ровно 3 (для 1, 2 и 3 выходов).");
            return errors.AsReadOnly();
        }

        bool allFinite = true;
        for (int i = 0; i < exitCountWeights.Count; i++)
        {
            float weight = exitCountWeights[i];
            if (!float.IsFinite(weight) || weight < 0f)
            {
                errors.Add($"Вес числа выходов {i + 1}: {weight}, должен быть конечным и не меньше нуля.");
                allFinite = false;
            }
        }

        if (allFinite && exitCountWeights.All(weight => weight == 0f))
            errors.Add("Все веса числа выходов нулевые.");

        return errors.AsReadOnly();
    }

    // Ошибки самого набора комнат, без весов.
    private static IReadOnlyList<string> ValidatePool(IReadOnlyList<RoomSpec> pool)
    {
        var errors = new List<string>();
        if (pool.Count == 0)
            errors.Add("Набор комнат пуст.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < pool.Count; i++)
        {
            RoomSpec? room = pool[i];
            if (room is null)
            {
                errors.Add($"Комната {i}: пустой элемент.");
                continue;
            }

            string where = $"Комната {i} («{room.Id}»)";
            if (string.IsNullOrWhiteSpace(room.Id))
                errors.Add($"Комната {i}: пустой Id.");
            else if (!ids.Add(room.Id))
                errors.Add($"{where}: Id повторяется.");
            if (!Enum.IsDefined(room.Kind))
                errors.Add($"{where}: неизвестный вид {(int)room.Kind}.");
            if (!float.IsFinite(room.Weight) || room.Weight <= 0f)
                errors.Add($"{where}: вес {room.Weight} должен быть конечным и больше нуля.");
            if (room.MinDepth < 1)
                errors.Add($"{where}: глубина появления {room.MinDepth} меньше 1.");
        }

        if (pool.Count > 0 && !pool.Any(room => room is { Kind: RoomKind.Combat, MinDepth: 1 }))
            errors.Add("В наборе нет боевой комнаты с глубины 1: первую комнату взять неоткуда.");

        return errors.AsReadOnly();
    }

    /// <summary>
    /// Первая комната захода: глубина 1, вид <see cref="RoomKind.Combat"/>, вход с юга, выходов от 1 до 3.
    /// </summary>
    /// <param name="nextKind">Вид комнат, которые заранее выбираются за её выходами (глубина 2).</param>
    public RoomPlan First(RoomKind nextKind = RoomKind.Combat)
    {
        RoomSpec room = Pick(RoomKind.Combat, 1, previousId: null);
        return new RoomPlan(room.Id, room.Kind, DoorSide.South, PlanExits(DoorSide.South, nextKind, 2, room.Id));
    }

    /// <summary>
    /// Следующая комната через выход <paramref name="exitSide"/> текущей. Вход следующей — напротив выхода.
    /// Комната — заранее выбранная за этим выходом, если она подходит: того же вида (после отката к
    /// <see cref="RoomKind.Combat"/>), открыта на этой глубине и не повторяет текущую, когда есть из чего выбрать.
    /// Иначе комната выбирается заново без повтора текущей.
    /// </summary>
    /// <param name="current">Текущая комната.</param>
    /// <param name="exitSide">Выход, через который ушёл герой; один из <c>current.Exits</c>.</param>
    /// <param name="depth">Глубина следующей комнаты, не меньше 2.</param>
    /// <param name="kind">
    /// Нужный вид следующей комнаты; такого вида нет в наборе или он ещё не открыт на этой глубине —
    /// <see cref="RoomKind.Combat"/>.
    /// </param>
    /// <param name="nextKind">Вид комнат за выходами новой (глубина <paramref name="depth"/> + 1).</param>
    /// <exception cref="ArgumentNullException">Текущая комната равна <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 2.</exception>
    /// <exception cref="ArgumentException">У текущей комнаты нет выхода на этой стороне.</exception>
    public RoomPlan Next(RoomPlan current, DoorSide exitSide, int depth, RoomKind kind, RoomKind nextKind = RoomKind.Combat)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 2);
        RoomExit exit = current.Exits.FirstOrDefault(e => e.Side == exitSide)
            ?? throw new ArgumentException($"У комнаты «{current.RoomId}» нет выхода на стороне {exitSide}.", nameof(exitSide));

        RoomKind wanted = ResolveKind(kind, depth);
        RoomSpec? planned = Array.Find(_pool, r => r.Id == exit.RoomId);
        bool plannedFits = planned is not null
            && planned.Kind == wanted
            && planned.MinDepth <= depth
            && (planned.Id != current.RoomId || Candidates(wanted, depth).Count == 1);
        RoomSpec room = plannedFits ? planned! : Pick(wanted, depth, current.RoomId);

        DoorSide entry = exitSide.Opposite();
        return new RoomPlan(room.Id, room.Kind, entry, PlanExits(entry, nextKind, depth + 1, room.Id));
    }

    // Выходы комнаты со входом entry: число по весам, обрезанное числом свободных сторон; стороны случайные
    // среди выходных сторон без входа; за каждым — комната глубины depth без повтора текущей (roomId).
    // Порядок выходов — порядок DoorSides.ExitSides (север, восток, запад), а не порядок тяги.
    private IReadOnlyList<RoomExit> PlanExits(DoorSide entry, RoomKind kind, int depth, string roomId)
    {
        List<DoorSide> free = DoorSides.ExitSides.Where(side => side != entry).ToList();
        int count = Math.Min(PickIndex(_exitCountWeights) + 1, free.Count);

        // Частичное перемешивание Фишера — Йетса: первые count элементов — случайная выборка без повторов.
        for (int i = 0; i < count; i++)
        {
            int j = _random.Next(i, free.Count);
            (free[i], free[j]) = (free[j], free[i]);
        }

        // Take — первые count элементов; OrderBy устойчив и упорядочивает по месту стороны в ExitSides.
        IEnumerable<DoorSide> sides = free.Take(count).OrderBy(side => IndexOfExitSide(side));
        var exits = new List<RoomExit>(count);
        foreach (DoorSide side in sides)
        {
            RoomSpec next = Pick(kind, depth, roomId);
            exits.Add(new RoomExit(side, next.Id, next.Kind));
        }

        return exits.AsReadOnly();
    }

    private static int IndexOfExitSide(DoorSide side)
    {
        IReadOnlyList<DoorSide> order = DoorSides.ExitSides;
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i] == side)
                return i;
        }

        return order.Count;
    }

    // Вид, который реально выбирается: нужный, если в наборе есть его комната, открытая на этой глубине,
    // иначе боевой. Боевая комната с глубины 1 есть всегда: это проверяет Validate.
    private RoomKind ResolveKind(RoomKind kind, int depth) =>
        _pool.Any(room => room.Kind == kind && room.MinDepth <= depth) ? kind : RoomKind.Combat;

    // Комнаты вида kind, открытые на глубине depth (вид уже после отката).
    private List<RoomSpec> Candidates(RoomKind kind, int depth) =>
        _pool.Where(room => room.Kind == kind && room.MinDepth <= depth).ToList();

    // Комната по весу среди открытых комнат нужного вида (после отката). Комната previousId исключается,
    // если кандидатов больше одного: двух одинаковых комнат подряд не бывает, пока есть из чего выбрать.
    private RoomSpec Pick(RoomKind kind, int depth, string? previousId)
    {
        List<RoomSpec> candidates = Candidates(ResolveKind(kind, depth), depth);
        if (candidates.Count > 1 && previousId is not null)
            candidates.RemoveAll(room => room.Id == previousId);

        float[] weights = candidates.Select(room => room.Weight).ToArray();
        return candidates[PickIndex(weights)];
    }

    // Индекс по весам: вероятность элемента пропорциональна его весу, нулевой вес не выпадает никогда.
    // Веса конечные, не меньше нуля, хотя бы один больше нуля: это проверяет Validate.
    private int PickIndex(IReadOnlyList<float> weights)
    {
        // Сумма в double: так у float-весов не теряются младшие разряды.
        double total = 0;
        foreach (float weight in weights)
            total += weight;

        double roll = _random.NextDouble() * total;
        int last = -1;
        for (int i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0f)
                continue;
            last = i;
            roll -= weights[i];
            if (roll < 0)
                return i;
        }

        // Сюда доходят только из-за округления на самом краю: тогда выпадает последний ненулевой.
        return last;
    }
}
