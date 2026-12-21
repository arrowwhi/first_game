using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Постоянный уровень героя (DESIGN.md, 6.2): опыт, уровень, свободные и разложенные очки основных характеристик.
/// <para>
/// <see cref="Experience"/> — опыт внутри текущего уровня, от 0 до <see cref="ExperienceToNext"/> (не включая):
/// при переходе на следующий уровень стоимость вычитается. Так в сохранении хватает трёх чисел, а полоска опыта
/// показывает <c>Experience / ExperienceToNext</c> без пересчёта прошлых уровней.
/// </para>
/// Связь с характеристиками — <see cref="ApplyTo"/>: он записывает в <see cref="StatBlock"/> базы основных
/// (стартовая база из <see cref="LevelRules"/> плюс разложенные очки). Предметы и способности идут модификаторами
/// и этим не затрагиваются.
/// <para>
/// Отказ (не хватает очков) возвращается как <c>false</c> и ничего не меняет. Исключения — только на ошибки вызова.
/// События рассылаются после того, как изменение применено целиком.
/// </para>
/// </summary>
public sealed class HeroLevel
{
    private static readonly StatId[] Primaries = Enum.GetValues<StatId>().Where(id => id.IsPrimary()).ToArray();

    private readonly Dictionary<StatId, int> _allocated = new();

    // Обёртка только для чтения над тем же словарём: не копия, видит все изменения,
    // но привести её обратно к Dictionary и поменять нельзя.
    private readonly IReadOnlyDictionary<StatId, int> _allocatedView;

    /// <summary>Новый герой: уровень 1, опыта и очков нет.</summary>
    public HeroLevel(LevelRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Rules = rules;
        Level = 1;
        foreach (StatId primary in Primaries)
            _allocated[primary] = 0;
        _allocatedView = _allocated.AsReadOnly();
    }

    /// <summary>Уровень вырос; аргумент — новый уровень. Одно начисление даёт одно событие, даже если уровней несколько.</summary>
    // event — список подписчиков, примерно std::vector<std::function<void(int)>>; вызвать его может только этот класс.
    public event Action<int>? LeveledUp;

    /// <summary>Изменился опыт (и, возможно, уровень).</summary>
    public event Action? ExperienceChanged;

    /// <summary>Изменились свободные или разложенные очки.</summary>
    public event Action? PointsChanged;

    public LevelRules Rules { get; }

    /// <summary>Уровень героя, начинается с 1.</summary>
    public int Level { get; private set; }

    /// <summary>Опыт внутри текущего уровня: от 0 до <see cref="ExperienceToNext"/>, не включая.</summary>
    public int Experience { get; private set; }

    /// <summary>Сколько опыта стоит переход на следующий уровень.</summary>
    public int ExperienceToNext => Rules.CostToNext(Level);

    /// <summary>Свободные очки, которые ещё не разложены.</summary>
    public int UnspentPoints { get; private set; }

    /// <summary>Разложенные очки по каждой из четырёх основных; для сохранения и экрана характеристик.</summary>
    // Вид только для чтения на внутренний словарь, как const std::map& наружу.
    public IReadOnlyDictionary<StatId, int> Allocated => _allocatedView;

    /// <summary>
    /// Восстанавливает состояние из простых значений (из сохранения). Проверяется только то, что видно без истории:
    /// уровень не меньше 1, опыт в [0, стоимость уровня), очки не отрицательные, ключи — основные характеристики.
    /// Сумма очков с уровнем не сверяется: при смене <see cref="LevelRules.PointsPerLevel"/> старое сохранение
    /// должно открываться.
    /// </summary>
    /// <param name="allocated">Разложенные очки; не указанная основная — 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона.</exception>
    /// <exception cref="ArgumentException">Ключ не основная характеристика.</exception>
    // Статический метод-фабрика: в C++ это static-функция класса, которая возвращает готовый объект.
    public static HeroLevel FromState(
        LevelRules rules,
        int level,
        int experience,
        int unspentPoints,
        IReadOnlyDictionary<StatId, int> allocated)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(experience);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(experience, rules.CostToNext(level));
        ArgumentOutOfRangeException.ThrowIfNegative(unspentPoints);
        ArgumentNullException.ThrowIfNull(allocated);

        var hero = new HeroLevel(rules)
        {
            // Инициализатор объекта: присваивает свойства сразу после конструктора. private set доступен,
            // потому что код внутри своего класса.
            Level = level,
            Experience = experience,
            UnspentPoints = unspentPoints,
        };

        foreach ((StatId id, int points) in allocated)
        {
            if (!id.IsPrimary())
                throw new ArgumentException($"{id} не основная характеристика.", nameof(allocated));
            if (points < 0)
                throw new ArgumentOutOfRangeException(nameof(allocated), points, $"Очков в {id} не может быть меньше нуля.");
            hero._allocated[id] = points;
        }

        return hero;
    }

    /// <summary>
    /// Начисляет опыт. Пока опыта хватает на следующий уровень, уровень растёт, стоимость вычитается,
    /// а за каждый уровень прибавляется <see cref="LevelRules.PointsPerLevel"/> свободных очков.
    /// Одно большое начисление может дать несколько уровней. 0 ничего не меняет.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Опыт отрицательный.</exception>
    public void AddExperience(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (amount == 0)
            return;

        // long, чтобы сумма опыта не переполнилась до вычитания стоимостей.
        long experience = (long)Experience + amount;
        int level = Level;
        int points = UnspentPoints;
        int cost = Rules.CostToNext(level);
        while (experience >= cost)
        {
            experience -= cost;
            level++;
            points = checked(points + Rules.PointsPerLevel);
            cost = Rules.CostToNext(level);
        }

        // Всё посчитано без изменений, дальше только запись и события.
        int gained = level - Level;
        Level = level;
        Experience = (int)experience;
        UnspentPoints = points;

        ExperienceChanged?.Invoke();
        if (gained > 0)
        {
            LeveledUp?.Invoke(level);
            if (Rules.PointsPerLevel > 0)
                PointsChanged?.Invoke();
        }
    }

    /// <summary>Сколько очков разложено в основную характеристику.</summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public int AllocatedTo(StatId primary)
    {
        RequirePrimary(primary);
        return _allocated[primary];
    }

    /// <summary>
    /// Раскладывает свободные очки в основную характеристику. Отказ (<c>false</c>, ничего не меняется),
    /// если свободных очков меньше <paramref name="points"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Характеристика не основная: очки идут только в Силу, Ловкость, Интеллект, Выносливость.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Очков меньше 1.</exception>
    public bool TryAllocate(StatId primary, int points)
    {
        RequirePrimary(primary);
        ArgumentOutOfRangeException.ThrowIfLessThan(points, 1);
        if (points > UnspentPoints)
            return false;

        UnspentPoints -= points;
        _allocated[primary] += points;
        PointsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Сброс раскладки: все разложенные очки снова становятся свободными. Возвращает, сколько очков вернулось.
    /// Если возвращать нечего, ничего не меняется и события нет.
    /// ЧЕРНОВИК: в DESIGN.md сброс не описан, будет ли он в игре и сколько стоит, не решено.
    /// </summary>
    public int ResetAllocation()
    {
        int returned = _allocated.Values.Sum();
        if (returned == 0)
            return 0;

        foreach (StatId primary in Primaries)
            _allocated[primary] = 0;
        UnspentPoints = checked(UnspentPoints + returned);
        PointsChanged?.Invoke();
        return returned;
    }

    /// <summary>
    /// Записывает в <paramref name="stats"/> базы четырёх основных: <c>стартовая база + разложенные очки</c>.
    /// Одной пакетной правкой (<see cref="StatBlock.Batch"/>): подписчики блока видят только итог.
    /// Повторный вызов ничего не меняет: <see cref="StatBlock.SetBase"/> перезаписывает базу, а не прибавляет.
    /// Модификаторы предметов и способностей остаются на месте.
    /// </summary>
    public void ApplyTo(StatBlock stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        stats.Batch(() =>
        {
            foreach (StatId primary in Primaries)
                stats.SetBase(primary, Rules.StartingPrimary(primary) + _allocated[primary]);
        });
    }

    // Имя параметра совпадает с параметром вызывающих методов: оно попадает в ParamName исключения.
    private static void RequirePrimary(StatId primary)
    {
        if (!primary.IsPrimary())
            throw new ArgumentException($"{primary} не основная характеристика: очки раскладываются только в основные.", nameof(primary));
    }
}
