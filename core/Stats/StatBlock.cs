namespace Game.Core.Stats;

/// <summary>
/// Все характеристики одного существа. Основные начинаются с 0, база производных берётся из <see cref="StatRules"/>.
/// Изменение основной (базы или модификаторов на ней) сразу пересчитывает базу зависящих производных;
/// модификаторы, повешенные прямо на производную, сохраняются и применяются поверх.
/// </summary>
public sealed class StatBlock
{
    private readonly StatRules _rules;
    private readonly Dictionary<StatId, Stat> _stats = new();

    public StatBlock(StatRules rules)
    {
        _rules = rules;

        // GetValues идёт по возрастанию чисел: основные (1–4) создаются раньше производных,
        // поэтому DerivedBase уже может их прочитать.
        foreach (StatId id in Enum.GetValues<StatId>())
        {
            var stat = new Stat(id.IsPrimary() ? 0f : DerivedBase(id));
            // Лямбда захватывает свою копию id на каждом проходе цикла, как [id] в C++.
            stat.Changed += _ => OnStatChanged(id);
            _stats[id] = stat;
        }
    }

    /// <summary>Срабатывает, когда изменился итог характеристики; аргумент — какой.</summary>
    public event Action<StatId>? Changed;

    /// <summary>Итоговое значение с учётом модификаторов.</summary>
    public float Get(StatId id) => _stats[id].Value;

    /// <summary>Задаёт базовое значение основной характеристики (очки игрока).</summary>
    /// <exception cref="ArgumentException">Характеристика производная: её база считается из основных.</exception>
    public void SetBase(StatId primary, float value)
    {
        if (!primary.IsPrimary())
            throw new ArgumentException($"{primary} производная, её база считается из основных.", nameof(primary));

        _stats[primary].Base = value;
    }

    public void AddModifier(Modifier modifier) => _stats[modifier.Stat].AddModifier(modifier);

    /// <summary>Снимает именно этот экземпляр (сравнение по ссылке). Возвращает false, если его не было.</summary>
    public bool RemoveModifier(Modifier modifier) => _stats[modifier.Stat].RemoveModifier(modifier);

    /// <summary>Снимает все модификаторы источника со всех характеристик. Возвращает, сколько снято.</summary>
    public int RemoveBySource(object source)
    {
        int removed = 0;
        foreach (Stat stat in _stats.Values)
            removed += stat.RemoveBySource(source);
        return removed;
    }

    private float DerivedBase(StatId derived)
    {
        DerivedStatRule rule = _rules.For(derived);
        return rule.Primary is { } primary
            ? rule.Base + rule.PerPoint * _stats[primary].Value
            : rule.Base;
    }

    private void OnStatChanged(StatId id)
    {
        // Сначала подтягиваем зависящие производные, потом сообщаем об основной:
        // к любому событию блок уже целиком в согласованном состоянии.
        if (id.IsPrimary())
        {
            foreach ((StatId derivedId, Stat derived) in _stats)
            {
                if (_rules.For(derivedId).Primary == id)
                    derived.Base = DerivedBase(derivedId);
            }
        }

        Changed?.Invoke(id);
    }
}
