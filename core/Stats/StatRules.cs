namespace Game.Core.Stats;

/// <summary>
/// Как считается база одной производной характеристики: <c>Base + PerPoint × итог Primary</c>.
/// Без <see cref="Primary"/> база постоянна и равна <see cref="Base"/>.
/// </summary>
// StatId? — значение, которого может не быть, как std::optional<StatId>.
public sealed record DerivedStatRule(float Base, StatId? Primary = null, float PerPoint = 0f);

/// <summary>
/// Данные о том, как производные характеристики считаются из основных.
/// Логика принимает их как данные: числа баланса подбираются отдельно и сюда не зашиты.
/// </summary>
public sealed class StatRules
{
    private static readonly DerivedStatRule Zero = new(0f);

    private readonly Dictionary<StatId, DerivedStatRule> _derived;

    /// <param name="derived">Правило для каждой производной. Не указанная производная получает базу 0 без связи.</param>
    /// <exception cref="ArgumentException">Ключ не производная характеристика или связь ведёт не на основную.</exception>
    public StatRules(IReadOnlyDictionary<StatId, DerivedStatRule> derived)
    {
        foreach ((StatId id, DerivedStatRule rule) in derived)
        {
            if (!id.IsDerived())
                throw new ArgumentException($"{id} не производная характеристика.", nameof(derived));
            if (rule.Primary is { } primary && !primary.IsPrimary())
                throw new ArgumentException($"{id} связана с {primary}, а связь возможна только с основной.", nameof(derived));
        }

        // Своя копия: правила не меняются после создания, даже если вызывающий потом поправит свой словарь.
        _derived = new Dictionary<StatId, DerivedStatRule>(derived);
    }

    /// <summary>Правило для производной; для не указанной — база 0 без связи.</summary>
    public DerivedStatRule For(StatId derived) => _derived.GetValueOrDefault(derived, Zero);

    /// <summary>
    /// Производные, которые растут от основной <paramref name="primary"/> (связь с ней и <c>PerPoint</c> больше нуля),
    /// по возрастанию <see cref="StatId"/>. Для подсказки «что даёт характеристика»: текст строится из данных.
    /// </summary>
    public IReadOnlyList<StatId> DerivedFrom(StatId primary)
    {
        var result = new List<StatId>();
        foreach (StatId id in Enum.GetValues<StatId>())
        {
            if (id.IsDerived() && For(id) is { Primary: { } p, PerPoint: > 0f } && p == primary)
                result.Add(id);
        }
        return result;
    }

    /// <summary>
    /// ЧЕРНОВЫЕ числа, баланс не выбран. Связи взяты из таблицы DESIGN.md 6.1.
    /// ВРЕМЕННОЕ свойство: живёт только до появления ресурса *Def с этими числами на шаге перевода
    /// героя и врагов на характеристики. После этого игровой код берёт правила из .tres
    /// (CLAUDE.md, «Данные», правило 2), а Default не читает.
    /// </summary>
    // { get; } = new(...) — свойство с одним объектом на всю программу, создаётся один раз,
    // как static-переменная функции в C++.
    public static StatRules Default { get; } = new(new Dictionary<StatId, DerivedStatRule>
    {
        // Выносливость
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        [StatId.HealthRegen] = new(0f, StatId.Endurance, 0.2f),
        // Интеллект
        [StatId.MaxMana] = new(50f, StatId.Intelligence, 5f),
        [StatId.ManaRegen] = new(1f, StatId.Intelligence, 0.1f),
        [StatId.MagicPower] = new(0f, StatId.Intelligence, 0.02f),
        [StatId.BarrierCapacity] = new(0f, StatId.Intelligence, 2f),
        // Сила
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
        [StatId.ShieldDurability] = new(0f, StatId.Strength, 2f),
        // Ловкость
        [StatId.RangedPower] = new(0f, StatId.Agility, 0.02f),
        [StatId.AttackSpeed] = new(1f, StatId.Agility, 0.01f),
        // Без связи с основными
        [StatId.Armor] = new(0f),
        [StatId.MoveSpeed] = new(6f),
        [StatId.CritChance] = new(0.05f),
        [StatId.ExtraLives] = new(0f),
    });
}
