namespace Game.Core.Progression;

/// <summary>
/// Какие ступени сложности открыты на каждом уровне (арене) (DESIGN.md, 9). Уровень задаётся строковым Id
/// (<c>LevelDef.Id</c>, например <c>"level_01"</c>). Для уровня хранится высшая открытая ступень;
/// у уровня без записи открыта только ступень 1.
/// <para>
/// Прохождение высшей открытой ступени открывает следующую, если она есть в <see cref="DifficultyRules"/>.
/// Повторное прохождение более низкой ступени ничего не открывает.
/// </para>
/// </summary>
public sealed class DifficultyTiers
{
    private readonly Dictionary<string, int> _highest = new();
    private readonly IReadOnlyDictionary<string, int> _highestView;

    /// <summary>Прогресс без записей: на всех уровнях открыта только ступень 1.</summary>
    public DifficultyTiers(DifficultyRules rules)
        : this(rules, new Dictionary<string, int>())
    {
    }

    /// <summary>
    /// Восстанавливает прогресс из словаря «Id уровня → высшая открытая ступень» (из сохранения).
    /// <para>
    /// ЧЕРНОВИК, правило восстановления после смены баланса. Если в новых <see cref="DifficultyRules"/> ступеней
    /// стало меньше, сохранённая ступень выше <see cref="DifficultyRules.MaxTier"/> обрезается до
    /// <see cref="DifficultyRules.MaxTier"/>, каждая по своему уровню. Старое сохранение открывается, а прогресс
    /// остаётся на высшей ступени, которая есть.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Пустой Id уровня.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ступень меньше 1.</exception>
    public DifficultyTiers(DifficultyRules rules, IReadOnlyDictionary<string, int> highestByLevel)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(highestByLevel);

        foreach ((string levelId, int tier) in highestByLevel)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(levelId, nameof(highestByLevel));
            // Нижняя граница — ошибка данных, верхняя — смена баланса: такую ступень обрезаем, а не отвергаем.
            ArgumentOutOfRangeException.ThrowIfLessThan(tier, 1, nameof(highestByLevel));
            _highest[levelId] = Math.Min(tier, rules.MaxTier);
        }

        Rules = rules;
        _highestView = _highest.AsReadOnly();
    }

    /// <summary>Открылась новая ступень; аргументы — Id уровня и открытая ступень.</summary>
    public event Action<string, int>? Unlocked;

    public DifficultyRules Rules { get; }

    /// <summary>Записи «Id уровня → высшая открытая ступень» для сохранения. Уровней без записи здесь нет.</summary>
    public IReadOnlyDictionary<string, int> HighestByLevel => _highestView;

    /// <summary>
    /// Высшая открытая ступень среди всех уровней; без записей — 1.
    /// ЧЕРНОВИК: по ней магазин выбирает уровень предметов и «пол» их редкости.
    /// </summary>
    public int HighestOverall => _highest.Count == 0 ? 1 : _highest.Values.Max();

    /// <summary>Высшая открытая ступень уровня; у уровня без записи — 1.</summary>
    /// <exception cref="ArgumentException">Пустой Id уровня.</exception>
    public int HighestUnlocked(string levelId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(levelId);
        return _highest.GetValueOrDefault(levelId, 1);
    }

    /// <summary>Открыта ли ступень на уровне: <c>1 ≤ tier ≤ HighestUnlocked</c>. Ступень вне правил — не открыта.</summary>
    /// <exception cref="ArgumentException">Пустой Id уровня.</exception>
    public bool IsUnlocked(string levelId, int tier) => tier >= 1 && tier <= HighestUnlocked(levelId);

    /// <summary>
    /// Отмечает, что ступень уровня пройдена. Если это высшая открытая ступень и за ней в правилах есть следующая,
    /// открывается следующая и приходит <see cref="Unlocked"/>. Иначе ничего не меняется.
    /// </summary>
    /// <returns><c>true</c> — открыта новая ступень, <c>false</c> — ничего не изменилось.</returns>
    /// <exception cref="ArgumentException">Пустой Id уровня.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ступень вне [1, <see cref="DifficultyRules.MaxTier"/>].</exception>
    /// <exception cref="InvalidOperationException">Ступень ещё не открыта: пройти её было нельзя.</exception>
    public bool MarkCleared(string levelId, int tier)
    {
        int highest = HighestUnlocked(levelId);
        Rules.CheckTier(tier);
        if (tier > highest)
            throw new InvalidOperationException($"Ступень {tier} уровня {levelId} ещё не открыта: открыта до {highest}.");
        if (tier < highest || tier == Rules.MaxTier)
            return false;

        _highest[levelId] = tier + 1;
        Unlocked?.Invoke(levelId, tier + 1);
        return true;
    }
}
