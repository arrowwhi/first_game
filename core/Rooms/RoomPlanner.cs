namespace Game.Core.Rooms;

/// <summary>
/// Выбор комнат цепочки (PLAN.md, шаг 14, «Правила комнат»): первая комната, затем следующая через выбранный выход.
/// За каждым выходом заранее выбрана комната, вход следующей — напротив выхода. Число выходов от 1 до 3 по весам.
/// <para>
/// ЗАГЛУШКА до 14.A2: у каждой комнаты ровно один выход на север, комната — первая подходящая из набора
/// по виду и глубине (иначе первая боевая). Случайность пока не используется, но генератор хранится.
/// </para>
/// </summary>
public sealed class RoomPlanner
{
    private readonly RoomSpec[] _pool;
    private readonly float[] _exitCountWeights;

    // Генератор захода; заглушка его ещё не читает, настоящий выбор (14.A2) — через него.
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
    /// Первая комната захода: глубина 1, вид <see cref="RoomKind.Combat"/>, вход с юга.
    /// </summary>
    /// <param name="nextKind">Вид комнат, которые заранее выбираются за её выходами (глубина 2).</param>
    public RoomPlan First(RoomKind nextKind = RoomKind.Combat)
    {
        RoomSpec room = Pick(RoomKind.Combat, 1);
        return new RoomPlan(room.Id, room.Kind, DoorSide.South, PlanExits(nextKind, 2));
    }

    /// <summary>
    /// Следующая комната через выход <paramref name="exitSide"/> текущей. Вход следующей — напротив выхода.
    /// Комната — заранее выбранная за этим выходом, если она подходит (вид и глубина появления), иначе выбирается заново.
    /// </summary>
    /// <param name="current">Текущая комната.</param>
    /// <param name="exitSide">Выход, через который ушёл герой; один из <c>current.Exits</c>.</param>
    /// <param name="depth">Глубина следующей комнаты, не меньше 2.</param>
    /// <param name="kind">Нужный вид следующей комнаты; такого вида нет в наборе — <see cref="RoomKind.Combat"/>.</param>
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

        RoomKind wanted = HasKind(kind) ? kind : RoomKind.Combat;
        RoomSpec? planned = _pool.FirstOrDefault(r => r.Id == exit.RoomId);
        RoomSpec room = planned is not null && planned.Kind == wanted && planned.MinDepth <= depth
            ? planned
            : Pick(wanted, depth);

        DoorSide entry = exitSide.Opposite();
        return new RoomPlan(room.Id, room.Kind, entry, PlanExits(nextKind, depth + 1));
    }

    // Заглушка: один выход на север, поэтому вход в цепочке пока всегда с юга.
    private IReadOnlyList<RoomExit> PlanExits(RoomKind kind, int depth)
    {
        RoomSpec room = Pick(kind, depth);
        return Array.AsReadOnly([new RoomExit(DoorSide.North, room.Id, room.Kind)]);
    }

    private bool HasKind(RoomKind kind) => _pool.Any(room => room.Kind == kind);

    // Первая комната нужного вида, открытая на этой глубине, иначе первая боевая. Боевая с глубины 1 есть всегда:
    // это проверяет Validate.
    private RoomSpec Pick(RoomKind kind, int depth) =>
        _pool.FirstOrDefault(room => room.Kind == kind && room.MinDepth <= depth)
        ?? _pool.First(room => room.Kind == RoomKind.Combat && room.MinDepth <= depth);
}
