namespace Game.Core.Items;

/// <summary>
/// Бросок добычи по таблице (DESIGN.md, 8) и выбор базы для выпавшего предмета.
/// Случайность идёт только через переданный <see cref="Random"/>: при одном зерне и одной таблице результат один и тот же.
/// Самого предмета здесь не строится: его собирает вызывающий через <see cref="ItemGenerator.Generate"/>
/// с базой из <see cref="PickBase(IReadOnlyList{ItemBaseSpec}, HeroClass, float, Random)"/>, редкостью из <see cref="LootDrop.ItemRarity"/> и уровнем, равным ступени сложности.
/// Ступень поднимает редкость «полом» — перегрузка <see cref="Roll(LootTableSpec, IReadOnlyDictionary{Rarity, float}, Random)"/>.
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

    /// <summary>
    /// Бросает добычу с «полом» редкости ступени сложности (DESIGN.md, 9): редкость предмета — лучшая из броска по
    /// весам таблицы и броска по <paramref name="rarityFloor"/> (<see cref="ItemGenerator.RaiseToFloor"/>).
    /// Если предмет не выпал (<see cref="LootTableSpec.ItemChance"/>), второго броска нет.
    /// <para>
    /// Порядок бросков: сперва все броски <see cref="Roll(LootTableSpec, Random)"/>, включая шанс именного, последним —
    /// бросок пола. Он делается, только если пол может поднять выпавшую редкость. Поэтому при поле «только обычный»
    /// (ступень 1) результат и расход генератора те же, что у прежнего <see cref="Roll(LootTableSpec, Random)"/>
    /// при том же зерне, в том числе на много бросков подряд одним генератором.
    /// </para>
    /// </summary>
    /// <param name="rarityFloor">
    /// Веса пола редкости, обычно <c>TierSpec.LootRarityWeights</c>: правила как у <see cref="ItemGenerator.RollRarity"/>.
    /// Проверяются всегда, даже если предмет не выпал.
    /// </param>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ключ пола вне перечисления, вес отрицательный или не конечный.</exception>
    /// <exception cref="ArgumentException">Все веса пола нулевые или весов нет.</exception>
    public static LootDrop Roll(LootTableSpec table, IReadOnlyDictionary<Rarity, float> rarityFloor, Random rng)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(rarityFloor);
        ArgumentNullException.ThrowIfNull(rng);
        ItemGenerator.CheckWeights(rarityFloor, nameof(rarityFloor));

        LootDrop drop = Roll(table, rng);
        if (drop.ItemRarity is not { } rolled)
            return drop;

        Rarity raised = ItemGenerator.RaiseToFloor(rolled, rarityFloor, rng);
        return raised == rolled
            ? drop
            : new LootDrop(drop.Gold, drop.HealthPotion, drop.ManaPotion, drop.Buff, raised, drop.Named);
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

    /// <summary>
    /// Выбор базы «чаще своё» (DESIGN.md, 6.6): <see cref="PickBaseIndex"/>, только сама база.
    /// </summary>
    /// <exception cref="ArgumentNullException">Список, его элемент или <paramref name="rng"/> равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Список пуст.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Класс вне перечисления или шанс вне [0, 1].</exception>
    public static ItemBaseSpec PickBase(IReadOnlyList<ItemBaseSpec> bases, HeroClass heroClass, float ownClassChance, Random rng) =>
        bases[PickBaseIndex(bases, heroClass, ownClassChance, rng)];

    /// <summary>
    /// Номер базы для выпавшего предмета с учётом класса героя (DESIGN.md, 6.6, «чаще своё»).
    /// Сначала база выбирается равновероятно, как в <see cref="PickBase(IReadOnlyList{ItemBaseSpec}, Random)"/>.
    /// Если у неё нет класса (броня, амулет), она и выпала. Если класс есть, второй бросок
    /// <c>NextDouble() &lt; ownClassChance</c> выбирает группу: базы класса героя или базы чужих классов;
    /// внутри группы третий бросок равновероятный. Пустая группа — берётся другая.
    /// Поэтому доля классовых предметов против брони та же, что без класса, а среди классовых своих
    /// <paramref name="ownClassChance"/>.
    /// <para>
    /// Класс <see cref="HeroClass.None"/> — без предпочтения: один бросок, ровно как прежний <c>PickBase</c>
    /// при том же зерне. Номер нужен магазину: набор бонусов у него хранится по номеру базы.
    /// </para>
    /// </summary>
    /// <param name="bases">Из чего выбирать. Не пустой, без <c>null</c>.</param>
    /// <param name="heroClass">Класс героя на момент выпадения.</param>
    /// <param name="ownClassChance">Доля своего класса среди классовых предметов, в [0, 1]. В данных 0,7.</param>
    /// <param name="rng">Источник случайности.</param>
    /// <exception cref="ArgumentNullException">Список, его элемент или <paramref name="rng"/> равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Список пуст.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Класс вне перечисления или шанс вне [0, 1].</exception>
    public static int PickBaseIndex(IReadOnlyList<ItemBaseSpec> bases, HeroClass heroClass, float ownClassChance, Random rng)
    {
        ArgumentNullException.ThrowIfNull(bases);
        ArgumentNullException.ThrowIfNull(rng);
        if (bases.Count == 0)
            throw new ArgumentException("Не из чего выбирать: список баз пуст.", nameof(bases));
        if (bases.Any(b => b is null))
            throw new ArgumentNullException(nameof(bases), "В списке баз есть пустой элемент.");
        if (!Enum.IsDefined(heroClass))
            throw new ArgumentOutOfRangeException(nameof(heroClass), heroClass, "Неизвестный класс героя.");
        if (!(ownClassChance >= 0f && ownClassChance <= 1f))
            throw new ArgumentOutOfRangeException(nameof(ownClassChance), ownClassChance, "Шанс своего класса должен быть в [0, 1].");

        int first = rng.Next(bases.Count);
        if (heroClass == HeroClass.None || bases[first].HeroClass == HeroClass.None)
            return first;

        // Номера своих и чужих классовых баз по порядку списка: порядок задаёт данные, результат при зерне устойчив.
        var own = new List<int>();
        var foreign = new List<int>();
        for (int i = 0; i < bases.Count; i++)
        {
            HeroClass baseClass = bases[i].HeroClass;
            if (baseClass == HeroClass.None)
                continue;
            (baseClass == heroClass ? own : foreign).Add(i);
        }

        bool wantOwn = Chance(ownClassChance, rng);
        List<int> group = wantOwn ? own : foreign;
        if (group.Count == 0)
            group = wantOwn ? foreign : own;
        return group[rng.Next(group.Count)];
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
