using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Параметры одной ступени сложности (DESIGN.md, 9): насколько сильнее монстры, сколько опыта и золота за них дают
/// и насколько лучше добыча. Уровень выпадающих предметов сюда не входит: он равен номеру ступени
/// (<see cref="DifficultyRules.ItemLevelForTier"/>). Ресурс ступени в слое Godot (<c>TierDef</c>) отдаёт эту запись
/// через <c>ToSpec()</c>.
/// </summary>
// Класс, а не record: внутри словарь, и сравнение record по значению сравнило бы его по ссылке.
public sealed class TierSpec
{
    /// <param name="enemyHealthMultiplier">Множитель здоровья монстров. Конечный, больше нуля.</param>
    /// <param name="enemyDamageMultiplier">Множитель урона монстров. Конечный, больше нуля.</param>
    /// <param name="lootRarityWeights">
    /// Качество добычи: веса «пола» редкости (<see cref="LootRarityWeights"/>). Правила как у
    /// <see cref="ItemGenerator.RollRarity"/>: конечные, не меньше нуля, хотя бы один больше нуля.
    /// </param>
    /// <param name="experienceMultiplier">
    /// Множитель опыта за убийство монстра (<see cref="ScaleExperience"/>). Конечный, больше нуля. По умолчанию 1:
    /// ступень без этого числа даёт опыт как раньше.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или ключ вне перечисления.</exception>
    /// <exception cref="ArgumentException">Все веса нулевые.</exception>
    // Параметр со значением по умолчанию — как аргумент по умолчанию в C++: старые вызовы с тремя аргументами работают.
    public TierSpec(
        float enemyHealthMultiplier,
        float enemyDamageMultiplier,
        IReadOnlyDictionary<Rarity, float> lootRarityWeights,
        float experienceMultiplier = 1f)
    {
        RequirePositive(enemyHealthMultiplier, nameof(enemyHealthMultiplier));
        RequirePositive(enemyDamageMultiplier, nameof(enemyDamageMultiplier));
        RequirePositive(experienceMultiplier, nameof(experienceMultiplier));

        EnemyHealthMultiplier = enemyHealthMultiplier;
        EnemyDamageMultiplier = enemyDamageMultiplier;
        ExperienceMultiplier = experienceMultiplier;
        // AsReadOnly — обёртка над своей копией: привести её обратно к Dictionary и поменять нельзя.
        LootRarityWeights = RarityWeightCheck.Copy(lootRarityWeights, nameof(lootRarityWeights)).AsReadOnly();
    }

    /// <summary>
    /// Ступень с множителем золота. Остальные параметры — как у конструктора без него.
    /// Отдельная перегрузка, а не ещё один аргумент по умолчанию: прежний конструктор остаётся как был.
    /// </summary>
    /// <param name="goldMultiplier">Множитель золота с монстров (<see cref="ScaleGold"/>). Конечный, больше нуля.</param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или ключ вне перечисления.</exception>
    /// <exception cref="ArgumentException">Все веса нулевые.</exception>
    // `: this(...)` — делегирующий конструктор, как в C++11: общие проверки пишутся один раз.
    public TierSpec(
        float enemyHealthMultiplier,
        float enemyDamageMultiplier,
        IReadOnlyDictionary<Rarity, float> lootRarityWeights,
        float experienceMultiplier,
        float goldMultiplier)
        : this(enemyHealthMultiplier, enemyDamageMultiplier, lootRarityWeights, experienceMultiplier)
    {
        RequirePositive(goldMultiplier, nameof(goldMultiplier));
        GoldMultiplier = goldMultiplier;
    }

    public float EnemyHealthMultiplier { get; }

    public float EnemyDamageMultiplier { get; }

    /// <summary>Множитель опыта за убийство монстра.</summary>
    public float ExperienceMultiplier { get; }

    /// <summary>
    /// Множитель золота с монстров. 1, если ступень создана конструктором без него. Применяет <see cref="ScaleGold"/>.
    /// </summary>
    // `{ get; } = 1f` — значение по умолчанию для свойства только для чтения: его ставит любой конструктор,
    // который сам не присвоил другое (как инициализатор члена в C++11).
    public float GoldMultiplier { get; } = 1f;

    /// <summary>
    /// Веса «пола» редкости выпадающих предметов (DESIGN.md, 9). Не заменяют веса таблицы добычи монстра, а поднимают
    /// её результат: редкость предмета — лучшая из броска по таблице и броска по этим весам
    /// (<see cref="ItemGenerator.RollRarityWithFloor"/>). Пол «только обычный» (100/0/0/0) ничего не меняет.
    /// По тем же весам высшей открытой ступени поднимается редкость ассортимента магазина. Только для чтения.
    /// </summary>
    public IReadOnlyDictionary<Rarity, float> LootRarityWeights { get; }

    /// <summary>
    /// Опыт за убийство на этой ступени: <paramref name="experience"/> × <see cref="ExperienceMultiplier"/>,
    /// округлённый до целого (половина — вверх). Отрицательный опыт считается нулём.
    /// </summary>
    public int ScaleExperience(int experience)
    {
        if (experience <= 0)
            return 0;
        // Счёт в double: у float 24 бита мантиссы, и большой опыт потерял бы единицы. Больше int не бывает.
        double scaled = Math.Round(experience * (double)ExperienceMultiplier, MidpointRounding.AwayFromZero);
        return scaled >= int.MaxValue ? int.MaxValue : (int)scaled;
    }

    /// <summary>
    /// Золото с монстра на этой ступени: <paramref name="gold"/> × <see cref="GoldMultiplier"/>, округлённое до целого
    /// (половина — вверх). Если золото выпало (больше нуля), итог не меньше 1: множитель меньше единицы не превращает
    /// монету в пустое место. Отрицательное золото считается нулём.
    /// </summary>
    public int ScaleGold(int gold)
    {
        if (gold <= 0)
            return 0;
        // Счёт в double по той же причине, что в ScaleExperience. Больше int не бывает.
        double scaled = Math.Round(gold * (double)GoldMultiplier, MidpointRounding.AwayFromZero);
        if (scaled >= int.MaxValue)
            return int.MaxValue;
        return Math.Max(1, (int)scaled);
    }

    // NaN не больше нуля, поэтому его ловит первая проверка; бесконечность — вторая.
    private static void RequirePositive(float value, string paramName)
    {
        if (!(value > 0f) || !float.IsFinite(value))
            throw new ArgumentOutOfRangeException(paramName, value, "Множитель должен быть конечным и больше нуля.");
    }
}
