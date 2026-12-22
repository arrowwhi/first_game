namespace Game.Core.Items;

/// <summary>
/// Случайные предметы: бонусы из набора слота и бросок редкости (DESIGN.md, 6.3, «Генерация предметов»).
/// Случайность идёт только через переданный <see cref="Random"/>: при одном зерне и одних данных результат один и тот же.
/// Встроенных наборов бонусов и весов редкостей нет: они ещё не выбраны и приходят как данные.
/// </summary>
// static class — только статические методы, экземпляров нет; в C++ это функции в namespace.
public static class ItemGenerator
{
    /// <summary>
    /// Собирает предмет. Бонусов столько, сколько даёт редкость (<see cref="RarityExtensions.AffixCount"/>);
    /// если в наборе их меньше, выпадают все. Бонусы выбираются равновероятно и без повторов.
    /// Значение бонуса берётся равномерно из [Min, Max] и растёт с уровнем по формуле базы
    /// (<see cref="ItemBaseSpec.AtLevel"/>), как главное свойство. Порядок бонусов на предмете — порядок выпадения.
    /// </summary>
    /// <param name="affixPool">Набор бонусов для слота этой базы. Id в наборе не повторяются. Может быть пустым.</param>
    /// <exception cref="ArgumentNullException">Один из аргументов или элемент набора равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1 или редкость вне перечисления.</exception>
    /// <exception cref="ArgumentException">В наборе бонус с одним Id встречается дважды.</exception>
    public static ItemInstance Generate(
        ItemBaseSpec itemBase,
        int level,
        Rarity rarity,
        IReadOnlyList<AffixSpec> affixPool,
        Random rng)
    {
        ArgumentNullException.ThrowIfNull(itemBase);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        if (!Enum.IsDefined(rarity))
            throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость.");
        ArgumentNullException.ThrowIfNull(affixPool);
        ArgumentNullException.ThrowIfNull(rng);

        // Своя копия набора: её будем перемешивать.
        AffixSpec[] candidates = affixPool.ToArray();
        var ids = new HashSet<string>();
        foreach (AffixSpec spec in candidates)
        {
            if (spec is null)
                throw new ArgumentNullException(nameof(affixPool), "В наборе бонусов есть пустой элемент.");
            if (!ids.Add(spec.Id))
                throw new ArgumentException($"Бонус {spec.Id} встречается в наборе дважды.", nameof(affixPool));
        }

        int count = Math.Min(rarity.AffixCount(), candidates.Length);
        var rolls = new AffixRoll[count];
        for (int i = 0; i < count; i++)
        {
            // Неполное перемешивание Фишера–Йетса: на i-е место встаёт случайный из ещё не выбранных.
            // Тот же приём, что первые count шагов std::shuffle.
            int pick = rng.Next(i, candidates.Length);
            (candidates[i], candidates[pick]) = (candidates[pick], candidates[i]);

            AffixSpec spec = candidates[i];
            float value = spec.Min + (spec.Max - spec.Min) * (float)rng.NextDouble();
            rolls[i] = new AffixRoll(spec.Id, spec.Stat, spec.Kind, itemBase.AtLevel(value, level));
        }

        return new ItemInstance(itemBase, level, rarity, rolls);
    }

    /// <summary>
    /// Бросает редкость по весам: каждая выпадает с вероятностью, пропорциональной своему весу.
    /// Редкость без веса или с весом 0 не выпадает никогда.
    /// </summary>
    /// <param name="weights">Вес каждой редкости: конечный, не меньше нуля. Хотя бы один больше нуля.</param>
    /// <exception cref="ArgumentNullException">Веса или <paramref name="rng"/> равны <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ключ вне перечисления, вес отрицательный или не конечный.</exception>
    /// <exception cref="ArgumentException">Все веса нулевые или весов нет.</exception>
    public static Rarity RollRarity(IReadOnlyDictionary<Rarity, float> weights, Random rng)
    {
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(rng);

        double total = CheckWeights(weights, nameof(weights));

        // Обход по возрастанию редкости, а не в порядке словаря: порядок обхода Dictionary не гарантирован,
        // а от него зависит, что выпадет при одном зерне.
        double point = rng.NextDouble() * total;
        double cumulative = 0.0;
        Rarity last = Rarity.Common;
        foreach (Rarity rarity in Enum.GetValues<Rarity>())
        {
            float weight = weights.GetValueOrDefault(rarity);
            if (weight <= 0f)
                continue;

            cumulative += weight;
            last = rarity;
            if (point < cumulative)
                return rarity;
        }

        // Из-за округления точка может не попасть ни в один отрезок: тогда берём последнюю с весом.
        return last;
    }

    /// <summary>
    /// Редкость по правилу «лучшая из двух» (DESIGN.md, 9): бросок по весам таблицы <paramref name="tableWeights"/>
    /// и бросок по весам «пола» <paramref name="floorWeights"/> (веса ступени сложности), итог — более редкая из двух
    /// по порядку <see cref="Rarity"/>. Броски независимы, поэтому <c>P(итог ≤ r) = Fтаблицы(r) × Fпола(r)</c>,
    /// где F(r) — доля весов редкостей не выше r.
    /// <para>
    /// Порядок обращений к <paramref name="rng"/>: сперва бросок таблицы (тот же, что <see cref="RollRarity"/>),
    /// затем бросок пола через <see cref="RaiseToFloor"/>, и тот делается, только если пол может что-то поменять.
    /// Поэтому при поле «только обычный» (100/0/0/0) генератор тратится ровно как у <see cref="RollRarity"/>.
    /// </para>
    /// </summary>
    /// <param name="tableWeights">Веса таблицы: правила как у <see cref="RollRarity"/>.</param>
    /// <param name="floorWeights">Веса пола: правила как у <see cref="RollRarity"/>. Проверяются всегда, даже без броска.</param>
    /// <exception cref="ArgumentNullException">Веса или <paramref name="rng"/> равны <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ключ вне перечисления, вес отрицательный или не конечный.</exception>
    /// <exception cref="ArgumentException">Все веса таблицы или пола нулевые или весов нет.</exception>
    public static Rarity RollRarityWithFloor(
        IReadOnlyDictionary<Rarity, float> tableWeights,
        IReadOnlyDictionary<Rarity, float> floorWeights,
        Random rng)
    {
        ArgumentNullException.ThrowIfNull(tableWeights);
        ArgumentNullException.ThrowIfNull(floorWeights);
        ArgumentNullException.ThrowIfNull(rng);
        // Обе проверки до первого броска: неверный пол — исключение, даже если до его броска дело бы не дошло.
        CheckWeights(tableWeights, nameof(tableWeights));
        CheckWeights(floorWeights, nameof(floorWeights));

        return RaiseToFloor(RollRarity(tableWeights, rng), floorWeights, rng);
    }

    /// <summary>
    /// Поднимает уже выпавшую редкость до «пола»: <c>max(<paramref name="rolled"/>, бросок по <paramref name="floorWeights"/>)</c>.
    /// Если выше <paramref name="rolled"/> у пола нет ни одной редкости с весом больше нуля, бросок не делается
    /// и генератор не тратится: итог и так равен <paramref name="rolled"/>, а распределение от пропуска не меняется
    /// (броски независимы). Так пол «только обычный» не сдвигает последующие броски общего генератора.
    /// </summary>
    /// <param name="rolled">Редкость, выпавшая по таблице.</param>
    /// <param name="floorWeights">Веса пола: правила как у <see cref="RollRarity"/>. Проверяются всегда.</param>
    /// <exception cref="ArgumentNullException">Веса или <paramref name="rng"/> равны <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="rolled"/> или ключ вне перечисления, вес отрицательный или не конечный.
    /// </exception>
    /// <exception cref="ArgumentException">Все веса пола нулевые или весов нет.</exception>
    public static Rarity RaiseToFloor(Rarity rolled, IReadOnlyDictionary<Rarity, float> floorWeights, Random rng)
    {
        if (!Enum.IsDefined(rolled))
            throw new ArgumentOutOfRangeException(nameof(rolled), rolled, "Неизвестная редкость.");
        ArgumentNullException.ThrowIfNull(floorWeights);
        ArgumentNullException.ThrowIfNull(rng);
        CheckWeights(floorWeights, nameof(floorWeights));

        if (rolled >= HighestWithWeight(floorWeights))
            return rolled;

        Rarity floor = RollRarity(floorWeights, rng);
        // Сравнение перечислений идёт по их числам, как у enum class в C++ с явными значениями.
        return floor > rolled ? floor : rolled;
    }

    /// <summary>
    /// Проверка весов по правилам <see cref="RollRarity"/>: ключи из перечисления, веса конечные и не меньше нуля,
    /// сумма больше нуля. Возвращает сумму весов. internal — для своих бросков в сборке Core (<see cref="LootRoller"/>).
    /// </summary>
    internal static double CheckWeights(IReadOnlyDictionary<Rarity, float> weights, string paramName)
    {
        ArgumentNullException.ThrowIfNull(weights, paramName);

        // Считаем в double, чтобы сумма float-весов не теряла точность.
        double total = 0.0;
        foreach ((Rarity rarity, float weight) in weights)
        {
            if (!Enum.IsDefined(rarity))
                throw new ArgumentOutOfRangeException(paramName, rarity, "Неизвестная редкость.");
            if (!(weight >= 0f) || !float.IsFinite(weight))
                throw new ArgumentOutOfRangeException(paramName, weight, $"Вес {rarity} должен быть конечным и не меньше нуля.");
            total += weight;
        }

        if (!(total > 0.0))
            throw new ArgumentException("Хотя бы у одной редкости вес должен быть больше нуля.", paramName);
        return total;
    }

    // Самая редкая редкость с весом больше нуля. Веса уже проверены: хотя бы одна такая есть.
    private static Rarity HighestWithWeight(IReadOnlyDictionary<Rarity, float> weights)
    {
        Rarity highest = Rarity.Common;
        foreach ((Rarity rarity, float weight) in weights)
        {
            if (weight > 0f && rarity > highest)
                highest = rarity;
        }

        return highest;
    }
}
