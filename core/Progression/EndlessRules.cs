using Game.Core.Rooms;

namespace Game.Core.Progression;

/// <summary>
/// Правила бесконечного режима (PLAN.md, шаг 14): что за враги в комнате на глубине N, какая там ступень сложности
/// и уровень предметов, бюджет комнаты, где босс. Глубина — номер комнаты с 1.
/// <para>
/// Ступень: каждые <see cref="EndlessRulesSpec.RoomsPerTier"/> комнат — следующая ступень <see cref="DifficultyRules"/>.
/// Множители здоровья и урона внутри ступени растут плавно к следующей, с первой комнаты последней ступени —
/// геометрически (<see cref="EndlessRulesSpec.HealthGrowthPastLastTier"/>, <see cref="EndlessRulesSpec.DamageGrowthPastLastTier"/>).
/// Состав комнаты набирается случайно по бюджету (<see cref="BudgetAt"/>), в комнате босса первым идёт босс.
/// </para>
/// <para>
/// Конструктор плохие данные не отвергает: их перечисляет <see cref="Validate"/>, а методы с глубиной при неверных
/// данных бросают <see cref="InvalidOperationException"/> с тем же текстом.
/// </para>
/// </summary>
public sealed class EndlessRules
{
    /// <summary>
    /// Потолок множителей здоровья и урона врагов из <see cref="TierAt"/>. Геометрический рост с первой комнаты
    /// последней ступени на большой глубине уходит в бесконечность; потолок держит множитель конечным, чтобы
    /// <see cref="TierSpec"/> строился на любой глубине, а здоровье врага оставалось обычным числом.
    /// </summary>
    // const — константа времени компиляции, как constexpr в C++.
    public const float MaxEnemyMultiplier = 1_000_000f;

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
        _errors = FindErrors(spec, difficulty);
    }

    /// <summary>Ошибки данных текстом, по одной на элемент; пустой список — данные верны.</summary>
    public IReadOnlyList<string> Validate() => _errors;

    /// <summary>
    /// Состав комнаты на глубине: группы врагов, множители и признак босса.
    /// <list type="bullet">
    /// <item>Открыты враги с <c>MinDepth &lt;= depth</c>: обычные всегда, элита с <see cref="EndlessRulesSpec.EliteFromDepth"/>,
    /// босс только в комнате босса (<see cref="IsBossRoom"/>).</item>
    /// <item>В комнате босса первым берётся один босс, равновероятно среди открытых; остальным достаётся
    /// <c>max(0, бюджет − цена босса)</c>, а босс входит в потолок <see cref="EndlessRulesSpec.MaxEnemiesPerRoom"/>.</item>
    /// <item>Пока врагов меньше потолка и остатка бюджета хватает хоть на кого-то из открытых обычных и элиты, берётся
    /// случайный из тех, кто по карману (равновероятно), и его цена вычитается.</item>
    /// <item>Если не взят никто, берётся самый дешёвый открытый обычный (при равной цене — первый в списке):
    /// хотя бы один враг в комнате есть всегда.</item>
    /// <item>Группы — по одной на Id врага в порядке первого появления (босс первым); у группы i задержка
    /// <c>i × GroupDelay</c>, шаг — <see cref="EndlessRulesSpec.SpawnInterval"/>.</item>
    /// </list>
    /// Множители — из <see cref="TierAt"/>, <c>IsBoss</c> — <see cref="IsBossRoom"/>.
    /// </summary>
    /// <param name="depth">Номер комнаты с 1.</param>
    /// <param name="random">Генератор захода с зерном: при одном зерне состав тот же.</param>
    /// <exception cref="ArgumentNullException">Генератор равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public EncounterSpec EncounterAt(int depth, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        CheckDepth(depth);
        EnsureValid();

        bool isBoss = IsBossRoom(depth);
        long remaining = BudgetAt(depth);
        var picked = new List<EndlessEnemySpec>();

        if (isBoss)
        {
            // Открытый босс есть: Validate проверяет, что босс открыт к глубине BossPeriod, а комнаты босса не мельче.
            EndlessEnemySpec[] bosses = _spec.Enemies
                .Where(e => e.Role == EndlessEnemyRole.Boss && e.MinDepth <= depth)
                .ToArray();
            EndlessEnemySpec boss = bosses[random.Next(bosses.Length)];
            picked.Add(boss);
            remaining = Math.Max(0, remaining - boss.Cost);
        }

        EndlessEnemySpec[] open = _spec.Enemies
            .Where(e => e.MinDepth <= depth
                && (e.Role == EndlessEnemyRole.Regular || (e.Role == EndlessEnemyRole.Elite && depth >= _spec.EliteFromDepth)))
            .ToArray();

        while (picked.Count < _spec.MaxEnemiesPerRoom)
        {
            // Лямбда захватывает remaining по ссылке, как [&] в C++: условие читает текущий остаток.
            EndlessEnemySpec[] affordable = open.Where(e => e.Cost <= remaining).ToArray();
            if (affordable.Length == 0)
                break;
            EndlessEnemySpec enemy = affordable[random.Next(affordable.Length)];
            picked.Add(enemy);
            remaining -= enemy.Cost;
        }

        // MinBy — первый элемент с наименьшим ключом. Обычный враг с глубины 1 есть: это проверяет Validate.
        if (picked.Count == 0)
            picked.Add(open.Where(e => e.Role == EndlessEnemyRole.Regular).MinBy(e => e.Cost)!);

        TierSpec tier = TierAt(depth);
        return new EncounterSpec(ToGroups(picked), tier.EnemyHealthMultiplier, tier.EnemyDamageMultiplier, isBoss);
    }

    /// <summary>
    /// Параметры ступени сложности на глубине. Номер ступени <c>t = 1 + (depth − 1) / RoomsPerTier</c> без ограничения,
    /// доля пути внутри ступени <c>p = ((depth − 1) mod RoomsPerTier) / RoomsPerTier</c>.
    /// <list type="bullet">
    /// <item>Пока <c>t &lt; MaxTier</c>: множители здоровья и урона линейно от ступени <c>t</c> к ступени <c>t + 1</c> по <c>p</c>.
    /// На первой комнате ступени множитель равен множителю ступени.</item>
    /// <item>С первой комнаты последней ступени: множитель последней ступени × <c>рост^(depth − начало последней ступени)</c>,
    /// где начало — <c>(MaxTier − 1) × RoomsPerTier + 1</c>. Рост непрерывен с линейной частью.</item>
    /// <item>Множители не больше <see cref="MaxEnemyMultiplier"/>.</item>
    /// </list>
    /// Веса редкости, множители опыта и золота — ступени <see cref="TierNumberAt"/> без сглаживания.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public TierSpec TierAt(int depth)
    {
        CheckDepth(depth);
        EnsureValid();

        int roomsPerTier = _spec.RoomsPerTier;
        int maxTier = _difficulty.MaxTier;
        // Деление int на int — целое, как в C++.
        int tierNumber = 1 + (depth - 1) / roomsPerTier;
        double progress = (double)((depth - 1) % roomsPerTier) / roomsPerTier;

        double health;
        double damage;
        if (tierNumber < maxTier)
        {
            TierSpec from = _difficulty.Tier(tierNumber);
            TierSpec to = _difficulty.Tier(tierNumber + 1);
            health = Lerp(from.EnemyHealthMultiplier, to.EnemyHealthMultiplier, progress);
            damage = Lerp(from.EnemyDamageMultiplier, to.EnemyDamageMultiplier, progress);
        }
        else
        {
            TierSpec last = _difficulty.Tier(maxTier);
            // Счёт в long: (MaxTier − 1) × RoomsPerTier может не поместиться в int.
            long lastTierStart = (long)(maxTier - 1) * roomsPerTier + 1;
            double roomsPast = depth - lastTierStart;
            health = last.EnemyHealthMultiplier * Math.Pow(_spec.HealthGrowthPastLastTier, roomsPast);
            damage = last.EnemyDamageMultiplier * Math.Pow(_spec.DamageGrowthPastLastTier, roomsPast);
        }

        TierSpec tier = _difficulty.Tier(Math.Min(tierNumber, maxTier));
        return new TierSpec(
            Cap(health),
            Cap(damage),
            tier.LootRarityWeights,
            tier.ExperienceMultiplier,
            tier.GoldMultiplier);
    }

    /// <summary>
    /// Номер ступени сложности на глубине: <c>min(1 + (depth − 1) / RoomsPerTier, MaxTier)</c>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Глубина меньше 1.</exception>
    /// <exception cref="InvalidOperationException">Данные неверны (<see cref="Validate"/>).</exception>
    public int TierNumberAt(int depth)
    {
        CheckDepth(depth);
        EnsureValid();
        return Math.Min(1 + (depth - 1) / _spec.RoomsPerTier, _difficulty.MaxTier);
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

    // Группы по Id в порядке первого появления; задержка группы — её номер × GroupDelay.
    private IReadOnlyList<EncounterGroup> ToGroups(List<EndlessEnemySpec> picked)
    {
        var order = new List<string>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (EndlessEnemySpec enemy in picked)
        {
            // TryGetValue — поиск без второго обращения к словарю, как find() у std::map.
            if (counts.TryGetValue(enemy.EnemyId, out int count))
            {
                counts[enemy.EnemyId] = count + 1;
            }
            else
            {
                counts[enemy.EnemyId] = 1;
                order.Add(enemy.EnemyId);
            }
        }

        var groups = new EncounterGroup[order.Count];
        for (int i = 0; i < order.Count; i++)
            groups[i] = new EncounterGroup(order[i], counts[order[i]], i * _spec.GroupDelay, _spec.SpawnInterval);
        return Array.AsReadOnly(groups);
    }

    // Счёт в double: значения float в нём точны, а результат при p < 1 не перескакивает конец отрезка.
    private static double Lerp(float from, float to, double progress) => from + (to - from) * progress;

    // NaN сюда не приходит: множители ступеней конечные и больше нуля, рост конечный и не меньше 1.
    private static float Cap(double multiplier) => (float)Math.Min(multiplier, MaxEnemyMultiplier);

    private static void CheckDepth(int depth) => ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);

    private void EnsureValid()
    {
        if (_errors.Count > 0)
            throw new InvalidOperationException("Правила бесконечного режима неверны: " + string.Join(" ", _errors));
    }

    private static IReadOnlyList<string> FindErrors(EndlessRulesSpec spec, DifficultyRules difficulty)
    {
        var errors = new List<string>();
        if (spec.Enemies.Count == 0)
            errors.Add("Список врагов пуст.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < spec.Enemies.Count; i++)
        {
            EndlessEnemySpec? enemy = spec.Enemies[i];
            if (enemy is null)
            {
                errors.Add($"Враг {i}: пустой элемент.");
                continue;
            }

            string where = $"Враг {i} («{enemy.EnemyId}»)";
            if (string.IsNullOrWhiteSpace(enemy.EnemyId))
                errors.Add($"Враг {i}: пустой Id.");
            else if (!ids.Add(enemy.EnemyId))
                errors.Add($"{where}: Id повторяется.");
            if (!Enum.IsDefined(enemy.Role))
                errors.Add($"{where}: неизвестная роль {(int)enemy.Role}.");
            if (enemy.Cost <= 0)
                errors.Add($"{where}: цена {enemy.Cost} должна быть больше нуля.");
            if (enemy.MinDepth < 1)
                errors.Add($"{where}: глубина появления {enemy.MinDepth} меньше 1.");
        }

        // OfType отбрасывает null: пустые элементы уже записаны выше.
        EndlessEnemySpec[] enemies = spec.Enemies.OfType<EndlessEnemySpec>().ToArray();
        EndlessEnemySpec[] firstRegulars = enemies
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
        if (spec.EliteFromDepth < 1)
            errors.Add($"Глубина появления элиты {spec.EliteFromDepth} меньше 1.");

        EndlessEnemySpec[] bosses = enemies.Where(e => e.Role == EndlessEnemyRole.Boss).ToArray();
        if (spec.BossPeriod < 0)
            errors.Add($"Период босса {spec.BossPeriod} меньше нуля.");
        else if (spec.BossPeriod == 0 && bosses.Length > 0)
            errors.Add("Период босса 0 (боссов нет), а в списке есть враг-босс.");
        else if (spec.BossPeriod > 0 && spec.Enemies.Count > 0 && bosses.Length == 0)
            errors.Add($"Период босса {spec.BossPeriod}, а врага-босса в списке нет: комнату босса заполнить нечем.");
        else if (spec.BossPeriod > 0 && bosses.Length > 0 && bosses.Min(e => e.MinDepth) > spec.BossPeriod)
            errors.Add($"Первая комната босса на глубине {spec.BossPeriod}, а самый ранний босс открывается с глубины {bosses.Min(e => e.MinDepth)}: комнату босса заполнить нечем.");

        AddGrowthError(errors, "здоровья", spec.HealthGrowthPastLastTier);
        AddGrowthError(errors, "урона", spec.DamageGrowthPastLastTier);
        AddSecondsError(errors, "Задержка между группами", spec.GroupDelay);
        AddSecondsError(errors, "Шаг появления в группе", spec.SpawnInterval);

        // Плавный рост и рост на последней ступени держат множители неубывающими, только если не убывают сами ступени.
        for (int tier = 1; tier < difficulty.MaxTier; tier++)
        {
            TierSpec from = difficulty.Tier(tier);
            TierSpec to = difficulty.Tier(tier + 1);
            if (to.EnemyHealthMultiplier < from.EnemyHealthMultiplier)
                errors.Add($"Множитель здоровья ступени {tier + 1} ({to.EnemyHealthMultiplier}) меньше, чем у ступени {tier} ({from.EnemyHealthMultiplier}).");
            if (to.EnemyDamageMultiplier < from.EnemyDamageMultiplier)
                errors.Add($"Множитель урона ступени {tier + 1} ({to.EnemyDamageMultiplier}) меньше, чем у ступени {tier} ({from.EnemyDamageMultiplier}).");
        }

        // Веса числа выходов уходят в RoomPlanner: правило одно, его и спрашиваем.
        errors.AddRange(RoomPlanner.ValidateExitCountWeights(spec.ExitCountWeights));

        return errors.AsReadOnly();
    }

    // NaN не меньше 1, поэтому его ловит проверка конечности.
    private static void AddGrowthError(List<string> errors, string what, float growth)
    {
        if (!float.IsFinite(growth) || growth < 1f)
            errors.Add($"Рост {what} за последней ступенью {growth} должен быть конечным и не меньше 1.");
    }

    private static void AddSecondsError(List<string> errors, string what, float seconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0f)
            errors.Add($"{what} {seconds} с: нужно конечное число не меньше нуля.");
    }
}
