using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Параметры одной ступени сложности (DESIGN.md, 9): насколько сильнее монстры, сколько опыта за них дают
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
    /// Качество добычи: веса редкостей для <see cref="ItemGenerator.RollRarity"/>. Конечные, не меньше нуля,
    /// хотя бы один больше нуля.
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

    public float EnemyHealthMultiplier { get; }

    public float EnemyDamageMultiplier { get; }

    /// <summary>Множитель опыта за убийство монстра.</summary>
    public float ExperienceMultiplier { get; }

    /// <summary>Веса редкостей выпадающих предметов. Только для чтения.</summary>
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

    // NaN не больше нуля, поэтому его ловит первая проверка; бесконечность — вторая.
    private static void RequirePositive(float value, string paramName)
    {
        if (!(value > 0f) || !float.IsFinite(value))
            throw new ArgumentOutOfRangeException(paramName, value, "Множитель должен быть конечным и больше нуля.");
    }
}
