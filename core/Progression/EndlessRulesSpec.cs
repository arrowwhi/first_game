namespace Game.Core.Progression;

/// <summary>
/// Числа бесконечного режима из ресурса <c>EndlessRulesDef</c> (PLAN.md, шаг 14): враги с ценой, глубиной и ролью,
/// бюджет комнаты и его рост, период босса, глубина элиты, длина ступени, рост на последней ступени, темп появления
/// и веса числа выходов. Чистые данные: конструктор только копирует списки и ничего не проверяет,
/// проверка — <see cref="EndlessRules.Validate"/>.
/// </summary>
// Класс, а не record: внутри списки, и сравнение record по значению сравнило бы их по ссылке.
public sealed class EndlessRulesSpec
{
    /// <param name="enemies">Враги режима. Копируется.</param>
    /// <param name="firstRoomBudget">Бюджет цены врагов в первой комнате.</param>
    /// <param name="budgetPerRoom">Прирост бюджета за каждую следующую комнату.</param>
    /// <param name="maxEnemiesPerRoom">Потолок числа врагов в комнате.</param>
    /// <param name="bossPeriod">Каждая N-я комната с боссом; 0 — боссов нет.</param>
    /// <param name="eliteFromDepth">С какой глубины может появиться элита.</param>
    /// <param name="roomsPerTier">Сколько комнат на одну ступень сложности.</param>
    /// <param name="healthGrowthPastLastTier">
    /// Множитель здоровья за каждую комнату, начиная с первой комнаты последней ступени
    /// (глубина <c>(MaxTier − 1) × RoomsPerTier + 1</c>), например 1.05.
    /// </param>
    /// <param name="damageGrowthPastLastTier">
    /// Множитель урона за каждую комнату, начиная с первой комнаты последней ступени
    /// (глубина <c>(MaxTier − 1) × RoomsPerTier + 1</c>).
    /// </param>
    /// <param name="groupDelay">Задержка между стартами соседних групп, с.</param>
    /// <param name="spawnInterval">Шаг появления врагов внутри группы, с.</param>
    /// <param name="exitCountWeights">Веса 1, 2 и 3 выходов (для <c>Game.Core.Rooms.RoomPlanner</c>). Копируется.</param>
    /// <exception cref="ArgumentNullException">Список равен <c>null</c>.</exception>
    public EndlessRulesSpec(
        IReadOnlyList<EndlessEnemySpec> enemies,
        int firstRoomBudget,
        int budgetPerRoom,
        int maxEnemiesPerRoom,
        int bossPeriod,
        int eliteFromDepth,
        int roomsPerTier,
        float healthGrowthPastLastTier,
        float damageGrowthPastLastTier,
        float groupDelay,
        float spawnInterval,
        IReadOnlyList<float> exitCountWeights)
    {
        ArgumentNullException.ThrowIfNull(enemies);
        ArgumentNullException.ThrowIfNull(exitCountWeights);

        // AsReadOnly — обёртка над своей копией: привести её обратно к массиву и поменять нельзя.
        Enemies = Array.AsReadOnly(enemies.ToArray());
        FirstRoomBudget = firstRoomBudget;
        BudgetPerRoom = budgetPerRoom;
        MaxEnemiesPerRoom = maxEnemiesPerRoom;
        BossPeriod = bossPeriod;
        EliteFromDepth = eliteFromDepth;
        RoomsPerTier = roomsPerTier;
        HealthGrowthPastLastTier = healthGrowthPastLastTier;
        DamageGrowthPastLastTier = damageGrowthPastLastTier;
        GroupDelay = groupDelay;
        SpawnInterval = spawnInterval;
        ExitCountWeights = Array.AsReadOnly(exitCountWeights.ToArray());
    }

    /// <summary>Враги режима: Id, цена, глубина появления, роль.</summary>
    public IReadOnlyList<EndlessEnemySpec> Enemies { get; }

    /// <summary>Бюджет цены врагов в первой комнате.</summary>
    public int FirstRoomBudget { get; }

    /// <summary>Прирост бюджета за каждую следующую комнату.</summary>
    public int BudgetPerRoom { get; }

    /// <summary>Потолок числа врагов в комнате.</summary>
    public int MaxEnemiesPerRoom { get; }

    /// <summary>Каждая N-я комната с боссом; 0 — боссов нет.</summary>
    public int BossPeriod { get; }

    /// <summary>С какой глубины может появиться элита.</summary>
    public int EliteFromDepth { get; }

    /// <summary>Сколько комнат на одну ступень сложности.</summary>
    public int RoomsPerTier { get; }

    /// <summary>
    /// Множитель здоровья врагов за каждую комнату, начиная с первой комнаты последней ступени
    /// (глубина <c>(MaxTier − 1) × RoomsPerTier + 1</c>): например 1.05, не меньше 1.
    /// </summary>
    public float HealthGrowthPastLastTier { get; }

    /// <summary>
    /// Множитель урона врагов за каждую комнату, начиная с первой комнаты последней ступени
    /// (глубина <c>(MaxTier − 1) × RoomsPerTier + 1</c>): например 1.05, не меньше 1.
    /// </summary>
    public float DamageGrowthPastLastTier { get; }

    /// <summary>Задержка между стартами соседних групп, с.</summary>
    public float GroupDelay { get; }

    /// <summary>Шаг появления врагов внутри группы, с.</summary>
    public float SpawnInterval { get; }

    /// <summary>Веса 1, 2 и 3 выходов: элемент i — вес числа выходов i + 1 (передаются в <c>Game.Core.Rooms.RoomPlanner</c>).</summary>
    public IReadOnlyList<float> ExitCountWeights { get; }
}
