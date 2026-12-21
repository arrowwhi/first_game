using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Параметры одной ступени сложности (DESIGN.md, 9): насколько сильнее монстры и насколько лучше добыча.
/// Уровень выпадающих предметов сюда не входит: он равен номеру ступени (<see cref="DifficultyRules.ItemLevelForTier"/>).
/// Позже ресурс ступени в слое Godot будет отдавать эту запись через <c>ToSpec()</c>.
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
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или ключ вне перечисления.</exception>
    /// <exception cref="ArgumentException">Все веса нулевые.</exception>
    public TierSpec(float enemyHealthMultiplier, float enemyDamageMultiplier, IReadOnlyDictionary<Rarity, float> lootRarityWeights)
    {
        RequirePositive(enemyHealthMultiplier, nameof(enemyHealthMultiplier));
        RequirePositive(enemyDamageMultiplier, nameof(enemyDamageMultiplier));

        EnemyHealthMultiplier = enemyHealthMultiplier;
        EnemyDamageMultiplier = enemyDamageMultiplier;
        // AsReadOnly — обёртка над своей копией: привести её обратно к Dictionary и поменять нельзя.
        LootRarityWeights = RarityWeightCheck.Copy(lootRarityWeights, nameof(lootRarityWeights)).AsReadOnly();
    }

    public float EnemyHealthMultiplier { get; }

    public float EnemyDamageMultiplier { get; }

    /// <summary>Веса редкостей выпадающих предметов. Только для чтения.</summary>
    public IReadOnlyDictionary<Rarity, float> LootRarityWeights { get; }

    // NaN не больше нуля, поэтому его ловит первая проверка; бесконечность — вторая.
    private static void RequirePositive(float value, string paramName)
    {
        if (!(value > 0f) || !float.IsFinite(value))
            throw new ArgumentOutOfRangeException(paramName, value, "Множитель должен быть конечным и больше нуля.");
    }
}
