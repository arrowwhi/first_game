namespace Game.Core.Stats;

/// <summary>
/// Все характеристики одного существа. Основные начинаются с 0, база производных берётся из <see cref="StatRules"/>.
/// Изменение основной (базы или модификаторов на ней) сразу пересчитывает базу зависящих производных;
/// модификаторы, повешенные прямо на производную, сохраняются и применяются поверх.
/// События <see cref="Changed"/> рассылаются после того, как правка применена целиком.
/// </summary>
public sealed class StatBlock
{
    private readonly StatRules _rules;
    private readonly Dictionary<StatId, Stat> _stats = new();

    // Итоги всех характеристик на начало текущей правки. По ним после правки видно, что изменилось.
    private readonly Dictionary<StatId, float> _before = new();
    private int _editDepth;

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

    /// <summary>
    /// Срабатывает, когда изменился итог характеристики; аргумент — какой.
    /// Приходит после того, как вся правка применена: в обработчике все характеристики уже новые.
    /// Порядок: сперва производные, потом основные, внутри — по возрастанию <see cref="StatId"/>.
    /// </summary>
    public event Action<StatId>? Changed;

    /// <summary>Правила, по которым производные считаются из основных. Только для чтения.</summary>
    public StatRules Rules => _rules;

    /// <summary>Итоговое значение с учётом модификаторов.</summary>
    public float Get(StatId id) => _stats[id].Value;

    /// <summary>
    /// База без модификаторов: у основной — то, что задано <see cref="SetBase"/>, у производной — значение
    /// по правилам из итогов основных.
    /// </summary>
    public float GetBase(StatId id) => _stats[id].Base;

    /// <summary>Задаёт базовое значение основной характеристики (очки игрока).</summary>
    /// <exception cref="ArgumentException">Характеристика производная: её база считается из основных.</exception>
    public void SetBase(StatId primary, float value)
    {
        if (!primary.IsPrimary())
            throw new ArgumentException($"{primary} производная, её база считается из основных.", nameof(primary));

        Edit(() => _stats[primary].Base = value);
    }

    public void AddModifier(Modifier modifier) => Edit(() => _stats[modifier.Stat].AddModifier(modifier));

    /// <summary>Снимает именно этот экземпляр (сравнение по ссылке). Возвращает false, если его не было.</summary>
    public bool RemoveModifier(Modifier modifier) => Edit(() => _stats[modifier.Stat].RemoveModifier(modifier));

    /// <summary>Снимает все модификаторы источника со всех характеристик. Возвращает, сколько снято.</summary>
    public int RemoveBySource(object source) => Edit(() =>
    {
        int removed = 0;
        foreach (Stat stat in _stats.Values)
            removed += stat.RemoveBySource(source);
        return removed;
    });

    /// <summary>
    /// Пакетная правка: все изменения внутри <paramref name="edit"/> (любые вызовы методов блока)
    /// считаются одной правкой. <see cref="Changed"/> рассылается один раз в конце, по одному событию
    /// на каждую характеристику, чей итог отличается от итога до пакета; промежуточные значения подписчики не видят.
    /// Пакеты можно вкладывать: рассылка идёт по выходу из внешнего. Если <paramref name="edit"/> бросит
    /// исключение, уже сделанные изменения остаются, а события по ним всё равно рассылаются.
    /// </summary>
    // Action — вызываемый объект без аргументов и результата, как std::function<void()>.
    public void Batch(Action edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        Edit(edit);
    }

    private float DerivedBase(StatId derived)
    {
        DerivedStatRule rule = _rules.For(derived);
        return rule.Primary is { } primary
            ? rule.Base + rule.PerPoint * _stats[primary].Value
            : rule.Base;
    }

    // Любая публичная правка идёт через Edit: запомнить итоги, применить правку, разослать события.
    // Func<T> — вызываемый объект с результатом T, как std::function<T()>.
    private T Edit<T>(Func<T> change)
    {
        if (_editDepth == 0)
        {
            foreach ((StatId id, Stat stat) in _stats)
                _before[id] = stat.Value;
        }

        _editDepth++;
        try
        {
            return change();
        }
        finally
        {
            // finally выполняется и при исключении, как деструктор RAII-обёртки в C++.
            _editDepth--;
            if (_editDepth == 0)
                RaiseChanged();
        }
    }

    private void Edit(Action change) => Edit(() =>
    {
        change();
        return 0;
    });

    // Вызывается из Stat.Changed посреди правки: подписчикам блока пока ничего не шлём,
    // только подтягиваем базы производных, зависящих от изменившейся основной.
    private void OnStatChanged(StatId id)
    {
        if (!id.IsPrimary())
            return;

        foreach ((StatId derivedId, Stat derived) in _stats)
        {
            if (_rules.For(derivedId).Primary == id)
                derived.Base = DerivedBase(derivedId);
        }
    }

    // Правка применена целиком: разослать события по характеристикам, чей итог отличается от начального.
    // Итог, который за правку изменился и вернулся обратно, события не даёт.
    private void RaiseChanged()
    {
        // Список собираем до рассылки: подписчик может начать новую правку прямо в обработчике,
        // и она перезапишет _before.
        StatId[] changed = _stats
            .Where(pair => pair.Value.Value != _before[pair.Key])
            .Select(pair => pair.Key)
            .OrderBy(id => id.IsPrimary())
            .ThenBy(id => id)
            .ToArray();

        foreach (StatId id in changed)
            Changed?.Invoke(id);
    }
}
