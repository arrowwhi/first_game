namespace Game.Core.Stats;

/// <summary>
/// Одна характеристика: базовое значение и список модификаторов.
/// Итог: <c>(Base + сумма Flat) × (1 + сумма Percent)</c>. Проценты складываются, а не перемножаются.
/// Поле <see cref="Modifier.Stat"/> здесь не проверяется: по характеристикам модификаторы раскладывает <see cref="StatBlock"/>.
/// </summary>
public sealed class Stat
{
    private readonly List<Modifier> _modifiers = new();
    private float _base;

    public Stat(float baseValue = 0f)
    {
        _base = baseValue;
        Value = Compute();
    }

    /// <summary>
    /// Срабатывает, когда изменился итог; аргумент — новый итог.
    /// Если правка не сдвинула итог (модификатор +0), события нет.
    /// </summary>
    // event — список подписчиков, примерно std::vector<std::function<void(float)>>.
    // Снаружи класса его можно только дополнять (+=) и сокращать (-=), вызвать может только владелец.
    public event Action<float>? Changed;

    public float Base
    {
        get => _base;
        set
        {
            _base = value;
            Recalculate();
        }
    }

    /// <summary>Итог с учётом модификаторов. Хранится готовым, пересчитывается при каждой правке.</summary>
    public float Value { get; private set; }

    // IReadOnlyList — вид «только чтение» на список, как const std::vector&.
    public IReadOnlyList<Modifier> Modifiers => _modifiers;

    public void AddModifier(Modifier modifier)
    {
        _modifiers.Add(modifier);
        Recalculate();
    }

    /// <summary>Снимает именно этот экземпляр (сравнение по ссылке). Возвращает false, если его не было.</summary>
    public bool RemoveModifier(Modifier modifier)
    {
        // List.Remove сравнил бы записи по значению и мог снять чужой модификатор с теми же полями.
        int index = _modifiers.FindIndex(m => ReferenceEquals(m, modifier));
        if (index < 0)
            return false;

        _modifiers.RemoveAt(index);
        Recalculate();
        return true;
    }

    /// <summary>Снимает все модификаторы источника. Возвращает, сколько снято.</summary>
    public int RemoveBySource(object source)
    {
        // ReferenceEquals сравнивает адреса, как два указателя в C++. Equals у record сравнил бы поля.
        int removed = _modifiers.RemoveAll(m => ReferenceEquals(m.Source, source));
        if (removed > 0)
            Recalculate();
        return removed;
    }

    private void Recalculate()
    {
        float value = Compute();
        if (value == Value)
            return;

        Value = value;
        // ?. — вызвать, только если подписчики есть (event без подписчиков равен null).
        Changed?.Invoke(value);
    }

    private float Compute()
    {
        float flat = 0f;
        float percent = 0f;
        foreach (Modifier modifier in _modifiers)
        {
            if (modifier.Kind == ModifierKind.Flat)
                flat += modifier.Value;
            else if (modifier.Kind == ModifierKind.Percent)
                percent += modifier.Value;
        }

        return (_base + flat) * (1f + percent);
    }
}
