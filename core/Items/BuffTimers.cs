namespace Game.Core.Items;

/// <summary>
/// Таймеры временных усилений (DESIGN.md, 8: усиление на 10 секунд). На каждый вид <see cref="BuffKind"/> — один
/// таймер: повторный подбор того же вида не заводит второй, а продлевает первый. Само усиление (модификаторы
/// характеристик) вешает и снимает вызывающий: этот класс только считает время и говорит, что началось и что кончилось.
/// </summary>
public sealed class BuffTimers
{
    // Оставшееся время по виду. Нет ключа — усиление не действует.
    private readonly Dictionary<BuffKind, float> _remaining = new();

    /// <summary>Действует ли хоть одно усиление.</summary>
    public bool Any => _remaining.Count > 0;

    /// <summary>Действующие виды по возрастанию числа перечисления.</summary>
    public IReadOnlyList<BuffKind> Active => _remaining.Keys.Order().ToArray();

    /// <summary>
    /// Запускает усиление на <paramref name="duration"/> секунд. Если вид уже действует, таймер продлевается:
    /// остаётся большее из оставшегося и <paramref name="duration"/> (ЧЕРНОВИК: подбор «освежает» таймер, а не
    /// складывает время).
    /// </summary>
    /// <returns><c>true</c> — вид начал действовать сейчас (модификаторы вешать), <c>false</c> — уже действовал (только продлён).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Вид вне перечисления или длительность не положительная и не конечная.</exception>
    public bool Start(BuffKind kind, float duration)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестное усиление.");
        // NaN не проходит ни одно сравнение, поэтому условие записано через отрицание «больше нуля».
        if (!(duration > 0f) || !float.IsFinite(duration))
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Длительность должна быть больше нуля и конечной.");

        if (_remaining.TryGetValue(kind, out float left))
        {
            _remaining[kind] = MathF.Max(left, duration);
            return false;
        }

        _remaining[kind] = duration;
        return true;
    }

    /// <summary>Сколько секунд осталось; 0 — вид не действует.</summary>
    public float Remaining(BuffKind kind) => _remaining.GetValueOrDefault(kind);

    public bool IsActive(BuffKind kind) => _remaining.ContainsKey(kind);

    /// <summary>
    /// Отсчитывает <paramref name="delta"/> секунд. Возвращает виды, у которых время кончилось (они больше не действуют),
    /// по возрастанию числа перечисления; пусто — никто не кончился.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Шаг отрицательный или не конечный.</exception>
    public IReadOnlyList<BuffKind> Tick(float delta)
    {
        if (!(delta >= 0f) || !float.IsFinite(delta))
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Шаг времени должен быть конечным и не меньше нуля.");
        if (_remaining.Count == 0)
            return Array.Empty<BuffKind>();

        var expired = new List<BuffKind>();
        // Ключи копируются в массив: менять словарь во время обхода нельзя (как инвалидация итераторов в C++).
        foreach (BuffKind kind in _remaining.Keys.Order().ToArray())
        {
            float left = _remaining[kind] - delta;
            if (left <= 0f)
            {
                _remaining.Remove(kind);
                expired.Add(kind);
            }
            else
            {
                _remaining[kind] = left;
            }
        }

        return expired;
    }

    /// <summary>Снимает все усиления (смерть героя, новый заход). Возвращает те, что действовали, по возрастанию числа.</summary>
    public IReadOnlyList<BuffKind> Clear()
    {
        BuffKind[] active = _remaining.Keys.Order().ToArray();
        _remaining.Clear();
        return active;
    }
}
