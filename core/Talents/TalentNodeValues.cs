namespace Game.Core.Talents;

/// <summary>Как узел меняет число другого узла. Числа явные: в .tres хранится число.</summary>
public enum TalentValueChange
{
    /// <summary>Прибавка доли: 0,2 — на 20 % больше («Длинная рука»). Доли разных узлов складываются.</summary>
    Scale = 1,

    /// <summary>Прибавка числа: +1 отскок.</summary>
    Add = 2,

    /// <summary>Замена: каждый второй взмах вместо каждого третьего («Ураган»).</summary>
    Replace = 3,
}

/// <summary>
/// Числа узла в одном заходе: из данных узла по рангу плюс то, что поменяли другие взятые узлы ветки. Порядок —
/// замена, прибавки, доли: (база или замена + сумма прибавок) × (1 + сумма долей).
/// </summary>
public sealed class TalentNodeValues
{
    private readonly record struct Change(object Source, string Name, TalentValueChange Kind, float Value);

    private readonly List<Change> _changes = [];

    /// <exception cref="ArgumentNullException">Узел равен <c>null</c>.</exception>
    public TalentNodeValues(TalentNodeSpec node)
    {
        ArgumentNullException.ThrowIfNull(node);
        Node = node;
    }

    public TalentNodeSpec Node { get; }

    /// <summary>
    /// Поменять число от имени <paramref name="source"/>. Прежняя перемена того же источника и числа заменяется.
    /// </summary>
    /// <exception cref="ArgumentException">Такого числа у узла нет.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Неизвестный вид перемены или значение не конечное.</exception>
    public void Set(object source, string name, TalentValueChange kind, float value)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!Node.HasValue(name))
            throw new ArgumentException($"У узла {Node.Id} нет числа «{name}».", nameof(name));
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид перемены числа.");
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "Значение должно быть конечным.");
        _changes.RemoveAll(change => ReferenceEquals(change.Source, source) && change.Name == name);
        _changes.Add(new Change(source, name, kind, value));
    }

    /// <summary>Снять всё, что поменял источник.</summary>
    public void Remove(object source) => _changes.RemoveAll(change => ReferenceEquals(change.Source, source));

    /// <summary>Число на ранге с учётом перемен.</summary>
    /// <exception cref="ArgumentException">Такого числа у узла нет.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ранг вне допустимого.</exception>
    public float Get(string name, int rank)
    {
        float value = Node.ValueAt(name, rank);
        float added = 0f;
        float scale = 1f;
        foreach (Change change in _changes)
        {
            if (change.Name != name)
                continue;
            switch (change.Kind)
            {
                case TalentValueChange.Replace:
                    value = change.Value;
                    break;
                case TalentValueChange.Add:
                    added += change.Value;
                    break;
                default:
                    scale += change.Value;
                    break;
            }
        }

        return (value + added) * scale;
    }
}
