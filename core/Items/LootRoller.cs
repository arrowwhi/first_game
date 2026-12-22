namespace Game.Core.Items;

/// <summary>
/// Бросок добычи по таблице (DESIGN.md, 8) и выбор базы для выпавшего предмета.
/// Случайность идёт только через переданный <see cref="Random"/>: при одном зерне и одной таблице результат один и тот же.
/// Самого предмета здесь не строится: его собирает вызывающий через <see cref="ItemGenerator.Generate"/>
/// с базой из <see cref="PickBase"/>, редкостью из <see cref="LootDrop.ItemRarity"/> и уровнем, равным ступени сложности.
/// </summary>
public static class LootRoller
{
    /// <summary>
    /// Бросает добычу. Порядок бросков фиксирован: золото, зелье здоровья, зелье маны, шанс усиления
    /// (и, если выпало, какое), шанс предмета (и, если выпал, редкость через <see cref="ItemGenerator.RollRarity"/>),
    /// последним — шанс именного предмета.
    /// Шанс проверяется как <c>NextDouble() &lt; шанс</c>: 0 не выпадает никогда, 1 — всегда. Бросок шанса делается
    /// и при 0, и при 1, поэтому число вызовов генератора зависит только от того, что выпало.
    /// <para>
    /// Исключение — шанс именного: при <see cref="LootTableSpec.NamedChance"/> 0 он не бросается вовсе. Так один вызов
    /// по таблице без именных тратит генератор ровно как до появления именных и при том же состоянии генератора даёт
    /// прежний результат. Бросок стоит последним, поэтому и у таблицы с именными всё, что выпало в этом вызове до него,
    /// прежнее. Но генератор с шансом больше нуля тратит на одно число больше: если он общий на много бросков
    /// (как у LootController — один на заход), все следующие броски после такой таблицы сдвигаются.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException">Таблица или <paramref name="rng"/> равны <c>null</c>.</exception>
    public static LootDrop Roll(LootTableSpec table, Random rng)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rng);

        // NextInt64 с верхней границей +1: граница включительно, а long не переполнится при GoldMax = int.MaxValue.
        int gold = (int)rng.NextInt64(table.GoldMin, (long)table.GoldMax + 1);
        bool healthPotion = Chance(table.HealthPotionChance, rng);
        bool manaPotion = Chance(table.ManaPotionChance, rng);

        BuffKind? buff = null;
        if (Chance(table.BuffChance, rng))
            buff = PickBuff(table.BuffWeights, rng);

        Rarity? rarity = null;
        if (Chance(table.ItemChance, rng))
            rarity = ItemGenerator.RollRarity(table.ItemRarityWeights, rng);

        bool named = table.NamedChance > 0f && Chance(table.NamedChance, rng);

        return new LootDrop(gold, healthPotion, manaPotion, buff, rarity, named);
    }

    /// <summary>Равновероятный выбор именного предмета, когда <see cref="LootDrop.Named"/> выпал.</summary>
    /// <param name="named">Из чего выбирать. Не пустой, без <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">Список, его элемент или <paramref name="rng"/> равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Список пуст.</exception>
    public static NamedItemSpec PickNamed(IReadOnlyList<NamedItemSpec> named, Random rng)
    {
        ArgumentNullException.ThrowIfNull(named);
        ArgumentNullException.ThrowIfNull(rng);
        if (named.Count == 0)
            throw new ArgumentException("Не из чего выбирать: список именных предметов пуст.", nameof(named));
        if (named.Any(n => n is null))
            throw new ArgumentNullException(nameof(named), "В списке именных предметов есть пустой элемент.");

        return named[rng.Next(named.Count)];
    }

    /// <summary>Равновероятный выбор базы для выпавшего предмета.</summary>
    /// <param name="bases">Из чего выбирать. Не пустой, без <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">Список, его элемент или <paramref name="rng"/> равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Список пуст.</exception>
    public static ItemBaseSpec PickBase(IReadOnlyList<ItemBaseSpec> bases, Random rng)
    {
        ArgumentNullException.ThrowIfNull(bases);
        ArgumentNullException.ThrowIfNull(rng);
        if (bases.Count == 0)
            throw new ArgumentException("Не из чего выбирать: список баз пуст.", nameof(bases));
        if (bases.Any(b => b is null))
            throw new ArgumentNullException(nameof(bases), "В списке баз есть пустой элемент.");

        return bases[rng.Next(bases.Count)];
    }

    private static bool Chance(float chance, Random rng) => rng.NextDouble() < chance;

    // Тот же приём, что ItemGenerator.RollRarity: точка на отрезке длиной в сумму весов, обход по возрастанию
    // числа перечисления, а не в порядке словаря (порядок обхода Dictionary не гарантирован).
    // Таблица уже проверила веса, и при шансе больше нуля хотя бы один вес больше нуля.
    private static BuffKind PickBuff(IReadOnlyDictionary<BuffKind, float> weights, Random rng)
    {
        double total = weights.Values.Sum(w => (double)w);
        double point = rng.NextDouble() * total;
        double cumulative = 0.0;
        BuffKind? last = null;
        foreach (BuffKind kind in Enum.GetValues<BuffKind>())
        {
            float weight = weights.GetValueOrDefault(kind);
            if (weight <= 0f)
                continue;

            cumulative += weight;
            last = kind;
            if (point < cumulative)
                return kind;
        }

        // Из-за округления точка может не попасть ни в один отрезок: тогда берём последнее с весом.
        return last ?? throw new InvalidOperationException("Все веса усилений нулевые.");
    }
}
