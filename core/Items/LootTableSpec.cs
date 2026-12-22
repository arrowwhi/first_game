namespace Game.Core.Items;

/// <summary>
/// Таблица добычи одного вида монстра (DESIGN.md, 8): сколько золота, с каким шансом зелья, усиление и предмет,
/// какой редкости предмет и с каким шансом именной предмет (DESIGN.md, 9). Бросает её <see cref="LootRoller.Roll"/>.
/// Уровня предмета и длительности усиления здесь нет: уровень равен ступени сложности, длительность задаёт тот,
/// кто применяет усиление. Ресурс <c>LootTableDef</c> в слое Godot отдаёт эту запись через <c>ToSpec()</c>.
/// </summary>
// Класс, а не record, как TierSpec: внутри словари, и сравнение record по значению сравнило бы их по ссылке.
public sealed class LootTableSpec
{
    /// <param name="goldMin">Наименьшее золото. Не меньше нуля.</param>
    /// <param name="goldMax">Наибольшее золото, включительно. Не меньше <paramref name="goldMin"/>.</param>
    /// <param name="healthPotionChance">Шанс зелья здоровья, в [0, 1].</param>
    /// <param name="manaPotionChance">Шанс зелья маны, в [0, 1].</param>
    /// <param name="buffChance">Шанс временного усиления, в [0, 1].</param>
    /// <param name="buffWeights">
    /// Веса усилений: какое выпадет, если усиление выпало. Ключи из <see cref="BuffKind"/>, веса конечные и не меньше нуля.
    /// Если <paramref name="buffChance"/> больше нуля, хотя бы один вес больше нуля.
    /// </param>
    /// <param name="itemChance">Шанс предмета, в [0, 1].</param>
    /// <param name="itemRarityWeights">
    /// Веса редкостей предмета для <see cref="ItemGenerator.RollRarity"/>: ключи из <see cref="Rarity"/>, веса конечные
    /// и не меньше нуля. Если <paramref name="itemChance"/> больше нуля, хотя бы один вес больше нуля.
    /// </param>
    /// <exception cref="ArgumentNullException">Словарь весов равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или ключ вне перечисления.</exception>
    /// <exception cref="ArgumentException">Золото: нижняя граница больше верхней; все веса нулевые при шансе больше нуля.</exception>
    public LootTableSpec(
        int goldMin,
        int goldMax,
        float healthPotionChance,
        float manaPotionChance,
        float buffChance,
        IReadOnlyDictionary<BuffKind, float> buffWeights,
        float itemChance,
        IReadOnlyDictionary<Rarity, float> itemRarityWeights)
        // Таблица без именных: шанс 0. Делегирующий конструктор, как в C++11.
        : this(goldMin, goldMax, healthPotionChance, manaPotionChance, buffChance, buffWeights, itemChance, itemRarityWeights, namedChance: 0f)
    {
    }

    /// <summary>Таблица с шансом именного предмета. Остальные параметры — как у конструктора без него.</summary>
    /// <param name="namedChance">
    /// Шанс именного предмета, в [0, 1]. Бросается отдельно от обычного предмета: именной падает в дополнение к нему.
    /// </param>
    /// <exception cref="ArgumentNullException">Словарь весов равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или ключ вне перечисления.</exception>
    /// <exception cref="ArgumentException">Золото: нижняя граница больше верхней; все веса нулевые при шансе больше нуля.</exception>
    public LootTableSpec(
        int goldMin,
        int goldMax,
        float healthPotionChance,
        float manaPotionChance,
        float buffChance,
        IReadOnlyDictionary<BuffKind, float> buffWeights,
        float itemChance,
        IReadOnlyDictionary<Rarity, float> itemRarityWeights,
        float namedChance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(goldMin);
        if (goldMin > goldMax)
            throw new ArgumentException($"Нижняя граница золота {goldMin} больше верхней {goldMax}.", nameof(goldMin));
        RequireChance(healthPotionChance, nameof(healthPotionChance));
        RequireChance(manaPotionChance, nameof(manaPotionChance));
        RequireChance(buffChance, nameof(buffChance));
        RequireChance(itemChance, nameof(itemChance));
        RequireChance(namedChance, nameof(namedChance));

        GoldMin = goldMin;
        GoldMax = goldMax;
        HealthPotionChance = healthPotionChance;
        ManaPotionChance = manaPotionChance;
        BuffChance = buffChance;
        ItemChance = itemChance;
        NamedChance = namedChance;
        // AsReadOnly — обёртка над своей копией: привести её обратно к Dictionary и поменять нельзя.
        BuffWeights = CopyWeights(buffWeights, buffChance > 0f, nameof(buffWeights)).AsReadOnly();
        ItemRarityWeights = CopyWeights(itemRarityWeights, itemChance > 0f, nameof(itemRarityWeights)).AsReadOnly();
    }

    public int GoldMin { get; }

    /// <summary>Наибольшее золото, включительно.</summary>
    public int GoldMax { get; }

    public float HealthPotionChance { get; }

    public float ManaPotionChance { get; }

    public float BuffChance { get; }

    /// <summary>Веса усилений. Только для чтения.</summary>
    public IReadOnlyDictionary<BuffKind, float> BuffWeights { get; }

    public float ItemChance { get; }

    /// <summary>Веса редкостей предмета. Только для чтения.</summary>
    public IReadOnlyDictionary<Rarity, float> ItemRarityWeights { get; }

    /// <summary>Шанс именного предмета, в [0, 1]. 0 — именной не выпадает и генератор на него не тратится.</summary>
    public float NamedChance { get; }

    // NaN не попадает ни в одно сравнение, поэтому условие записано через отрицание «внутри [0, 1]».
    private static void RequireChance(float chance, string paramName)
    {
        if (!(chance >= 0f && chance <= 1f))
            throw new ArgumentOutOfRangeException(paramName, chance, "Шанс должен быть в [0, 1].");
    }

    // Обобщённая функция с ограничением where TKey : struct, Enum — как шаблон C++ с requires std::is_enum_v<TKey>.
    // Правила те же, что у ItemGenerator.RollRarity, но проверка идёт сразу при создании таблицы.
    private static Dictionary<TKey, float> CopyWeights<TKey>(
        IReadOnlyDictionary<TKey, float> weights,
        bool requirePositive,
        string paramName)
        where TKey : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(weights, paramName);

        var copy = new Dictionary<TKey, float>();
        bool anyPositive = false;
        foreach ((TKey key, float weight) in weights)
        {
            if (!Enum.IsDefined(key))
                throw new ArgumentOutOfRangeException(paramName, key, "Ключ вне перечисления.");
            if (!(weight >= 0f) || !float.IsFinite(weight))
                throw new ArgumentOutOfRangeException(paramName, weight, $"Вес {key} должен быть конечным и не меньше нуля.");
            anyPositive |= weight > 0f;
            copy[key] = weight;
        }

        if (requirePositive && !anyPositive)
            throw new ArgumentException("Шанс больше нуля, а все веса нулевые: выпасть нечему.", paramName);
        return copy;
    }
}
