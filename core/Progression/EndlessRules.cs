using Game.Core.Rooms;

namespace Game.Core.Progression;

/// <summary>
/// Правила бесконечного режима (PLAN.md, шаг 14): что за враги в комнате на глубине N, какая там ступень сложности
/// и уровень предметов, бюджет комнаты, где босс. Глубина — номер комнаты с 1.
/// <para>
/// Конструктор плохие данные не отвергает: их перечисляет <see cref="Validate"/>, а методы с глубиной при неверных
/// данных бросают <see cref="InvalidOperationException"/> с тем же текстом.
/// </para>
/// <para>
/// ЗАГЛУШКА до 14.A2: состав комнаты — один самый дешёвый обычный враг, ступень всегда первая.
/// Настоящие уже <see cref="BudgetAt"/> и <see cref="IsBossRoom"/>.
/// </para>
/// </summary>
public sealed class EndlessRules
{
    private readonly EndlessRulesSpec _spec;
    private readonly DifficultyRules _difficulty;

    // Ошибки данных считаются один раз: спецификация и правила сложности неизменяемые.
    private readonly IReadOnlyList<string> _errors;

    /// <param name="spec">Числа режима из <c>EndlessRulesDef</c>.</param>
    /// <param name="difficulty">Ступени сложности (<c>difficulty_rules.tres</c>).</param>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    public EndlessRules(EndlessRulesSpec spec, DifficultyRules difficulty)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(difficulty);
        _spec = spec;
        _difficulty = difficulty;
        _errors = FindErrors(spec);
    }

    /// <summary>Ошибки данных текстом, по одной на элемент; пустой список — данные верны.</summary>
    public IReadOnlyList<string> Validate() => _errors;

    /// <summary>
    /// Состав комнаты на глубине: группы врагов, множители и признак босса.
    /// ЗАГЛУШКА: одна группа из одного самого дешёвого обычного врага, открытого на этой глубине
    /// (при равной цене — первый в списке); множители — из <see cref="TierAt"/>; <c>IsBoss</c> — <see cref="IsBossRoom"/>.
    /// </summary>
    /// <param name="depth">Номер комнаты с 1.</param>
    /// <param name="random">Генератор захода с зерном; заглушка его не читает.</param>
    /// <exception cref="ArgumentNullException">Генератор равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public EncounterSpec EncounterAt(int depth, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        CheckDepth(depth);
        EnsureValid();

        // MinBy — первый элемент с наименьшим ключом. Обычный враг с глубины 1 есть: это проверяет Validate.
        EndlessEnemySpec enemy = _spec.Enemies
            .Where(e => e.Role == EndlessEnemyRole.Regular && e.MinDepth <= depth)
            .MinBy(e => e.Cost)!;
        TierSpec tier = TierAt(depth);
        EncounterGroup[] groups = [new EncounterGroup(enemy.EnemyId, 1, 0f, _spec.SpawnInterval)];
        return new EncounterSpec(Array.AsReadOnly(groups), tier.EnemyHealthMultiplier, tier.EnemyDamageMultiplier, IsBossRoom(depth));
    }

    /// <summary>Параметры ступени сложности на глубине. ЗАГЛУШКА: всегда ступень 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public TierSpec TierAt(int depth) => _difficulty.Tier(TierNumberAt(depth));

    /// <summary>Номер ступени сложности на глубине. ЗАГЛУШКА: всегда 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public int TierNumberAt(int depth)
    {
        CheckDepth(depth);
        EnsureValid();
        return 1;
    }

    /// <summary>Уровень предметов на глубине: <see cref="DifficultyRules.ItemLevelForTier"/> от <see cref="TierNumberAt"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public int ItemLevelAt(int depth) => _difficulty.ItemLevelForTier(TierNumberAt(depth));

    /// <summary>
    /// Бюджет цены врагов комнаты: <c>FirstRoomBudget + BudgetPerRoom × (depth − 1)</c>. На огромной глубине
    /// ограничен <see cref="int.MaxValue"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public int BudgetAt(int depth)
    {
        CheckDepth(depth);
        EnsureValid();
        // Счёт в long: произведение двух int может переполниться, как и в C++.
        long budget = _spec.FirstRoomBudget + (long)_spec.BudgetPerRoom * (depth - 1);
        return (int)Math.Min(budget, int.MaxValue);
    }

    /// <summary>Комната с боссом: <c>BossPeriod &gt; 0</c> и глубина кратна <c>BossPeriod</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public bool IsBossRoom(int depth)
    {
        CheckDepth(depth);
        EnsureValid();
        return _spec.BossPeriod > 0 && depth % _spec.BossPeriod == 0;
    }

    private static void CheckDepth(int depth) => ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);

    private void EnsureValid()
    {
        if (_errors.Count > 0)
            throw new InvalidOperationException("Правила бесконечного режима неверны: " + string.Join(" ", _errors));
    }

    // ЗАГЛУШКА до 14.A2: только самые грубые ошибки и веса выходов; остальные проверки (роль вне перечисления,
    // множители роста, глубина элиты, темп появления) добавит следующий шаг.
    private static IReadOnlyList<string> FindErrors(EndlessRulesSpec spec)
    {
        var errors = new List<string>();
        if (spec.Enemies.Count == 0)
            errors.Add("Список врагов пуст.");

        for (int i = 0; i < spec.Enemies.Count; i++)
        {
            EndlessEnemySpec? enemy = spec.Enemies[i];
            if (enemy is null)
            {
                errors.Add($"Враг {i}: пустой элемент.");
                continue;
            }

            if (enemy.Cost <= 0)
                errors.Add($"Враг {i} («{enemy.EnemyId}»): цена {enemy.Cost} должна быть больше нуля.");
            if (enemy.MinDepth < 1)
                errors.Add($"Враг {i} («{enemy.EnemyId}»): глубина появления {enemy.MinDepth} меньше 1.");
        }

        // OfType отбрасывает null: пустые элементы уже записаны выше.
        EndlessEnemySpec[] firstRegulars = spec.Enemies.OfType<EndlessEnemySpec>()
            .Where(e => e is { Role: EndlessEnemyRole.Regular, MinDepth: 1 })
            .ToArray();
        if (spec.Enemies.Count > 0 && firstRegulars.Length == 0)
            errors.Add("Нет обычного врага с глубины 1: первую комнату заполнить нечем.");
        else if (firstRegulars.Length > 0 && spec.FirstRoomBudget < firstRegulars.Min(e => e.Cost))
            errors.Add($"Бюджет первой комнаты {spec.FirstRoomBudget} меньше цены самого дешёвого обычного врага глубины 1 ({firstRegulars.Min(e => e.Cost)}).");

        if (spec.BudgetPerRoom < 0)
            errors.Add($"Прирост бюджета за комнату {spec.BudgetPerRoom} меньше нуля.");
        if (spec.MaxEnemiesPerRoom < 1)
            errors.Add($"Потолок врагов в комнате {spec.MaxEnemiesPerRoom} меньше 1.");
        if (spec.RoomsPerTier < 1)
            errors.Add($"Комнат на ступень {spec.RoomsPerTier} меньше 1.");
        if (spec.BossPeriod < 0)
            errors.Add($"Период босса {spec.BossPeriod} меньше нуля.");
        else if (spec.BossPeriod == 0 && spec.Enemies.Any(e => e?.Role == EndlessEnemyRole.Boss))
            errors.Add("Период босса 0 (боссов нет), а в списке есть враг-босс.");
        else if (spec.BossPeriod > 0 && spec.Enemies.Count > 0 && !spec.Enemies.Any(e => e?.Role == EndlessEnemyRole.Boss))
            errors.Add($"Период босса {spec.BossPeriod}, а врага-босса в списке нет: комнату босса заполнить нечем.");

        // Веса числа выходов уходят в RoomPlanner: правило одно, его и спрашиваем.
        errors.AddRange(RoomPlanner.ValidateExitCountWeights(spec.ExitCountWeights));

        return errors.AsReadOnly();
    }
}
