using System.Diagnostics.CodeAnalysis;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Правила, из которых собирается профиль героя (<see cref="HeroProfile"/>): характеристики, уровни,
/// ступени сложности, вместимость рюкзака, классы героя и магазин. Одни и те же правила нужны и новому профилю, и загрузке сохранения.
/// <para>
/// Магазин необязателен: правила магазина и цены передаются вместе или не передаются вовсе. Без них у профиля
/// нет магазина (<see cref="HeroProfile.Shop"/> равен <c>null</c>) — так собирают профиль проверки, которым магазин
/// не нужен. Игра берёт правила из <c>profile_rules.tres</c>, где магазин есть.
/// </para>
/// <para>
/// Классы тоже необязательны по той же причине (<see cref="HasClasses"/>); в <c>profile_rules.tres</c> они есть.
/// </para>
/// </summary>
// Класс, а не record: правила внутри — классы со словарями, и сравнение record по значению сравнило бы их по ссылке.
public sealed class ProfileRules
{
    /// <param name="stats">Как производные характеристики считаются из основных.</param>
    /// <param name="levels">Стоимость уровней, очки за уровень, стартовые основные.</param>
    /// <param name="difficulty">Ступени сложности.</param>
    /// <param name="backpackCapacity">Вместимость рюкзака. Не меньше 1.</param>
    /// <param name="shop">Размер ассортимента и веса редкостей магазина; <c>null</c> — магазина нет.</param>
    /// <param name="prices">Цены магазина; <c>null</c> — магазина нет. Задаётся вместе с <paramref name="shop"/>.</param>
    /// <exception cref="ArgumentNullException">Одно из обязательных правил равно <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Вместимость меньше 1.</exception>
    /// <exception cref="ArgumentException">Задано только одно из <paramref name="shop"/> и <paramref name="prices"/>.</exception>
    // Магазин — необязательные параметры в конце: прежние вызовы (три правила и вместимость) компилируются как были.
    public ProfileRules(
        StatRules stats,
        LevelRules levels,
        DifficultyRules difficulty,
        int backpackCapacity = Backpack.DefaultCapacity,
        ShopRules? shop = null,
        PriceRules? prices = null)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(difficulty);
        ArgumentOutOfRangeException.ThrowIfLessThan(backpackCapacity, 1);
        if ((shop is null) != (prices is null))
            throw new ArgumentException("Правила магазина и цены задаются вместе: одно без другого магазин не соберёт.",
                shop is null ? nameof(shop) : nameof(prices));

        Stats = stats;
        Levels = levels;
        Difficulty = difficulty;
        BackpackCapacity = backpackCapacity;
        Shop = shop;
        Prices = prices;
        Classes = Array.Empty<HeroClassSpec>();
        DefaultClass = HeroClass.None;
    }

    /// <summary>
    /// Правила с классами героя (DESIGN.md, 6.6). Так их собирает игра: <c>ProfileRulesDef.ToSpec()</c>.
    /// Стартовый набор у каждого класса свой (<see cref="HeroClassSpec.StartingItems"/>), общего набора нет.
    /// </summary>
    /// <param name="classes">Классы героя. Не пустой, классы не повторяются.</param>
    /// <param name="defaultClass">
    /// Класс по умолчанию: им открывается сохранение без класса (сделанное до классов) и он же у профиля,
    /// созданного без выбора класса (прямой запуск сцены без <c>Session</c>). Есть в <paramref name="classes"/>.
    /// </param>
    /// <param name="ownClassItemChance">
    /// Доля своего класса среди классовых предметов добычи и магазина, в [0, 1] (<see cref="LootRoller.PickBaseIndex"/>).
    /// </param>
    /// <exception cref="ArgumentNullException">Одно из правил, список классов или его элемент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Вместимость меньше 1 или шанс вне [0, 1].</exception>
    /// <exception cref="ArgumentException">
    /// Классов нет, класс повторяется, класса по умолчанию нет в списке или задано только одно из shop и prices.
    /// </exception>
    // Отдельная перегрузка, а не новые необязательные параметры: правила без классов (тесты, которым классы не нужны)
    // собираются прежним конструктором. : this(...) — вызов другого конструктора, как делегирование в C++11.
    public ProfileRules(
        StatRules stats,
        LevelRules levels,
        DifficultyRules difficulty,
        int backpackCapacity,
        IEnumerable<HeroClassSpec> classes,
        HeroClass defaultClass,
        float ownClassItemChance,
        ShopRules? shop = null,
        PriceRules? prices = null)
        : this(stats, levels, difficulty, backpackCapacity, shop, prices)
    {
        ArgumentNullException.ThrowIfNull(classes);
        if (!(ownClassItemChance >= 0f && ownClassItemChance <= 1f))
            throw new ArgumentOutOfRangeException(nameof(ownClassItemChance), ownClassItemChance, "Шанс своего класса должен быть в [0, 1].");

        // Своя копия: правила не меняются, даже если вызывающий потом поправит свой список.
        HeroClassSpec[] list = classes.ToArray();
        if (list.Length == 0)
            throw new ArgumentException("Список классов пуст.", nameof(classes));
        var seen = new HashSet<HeroClass>();
        foreach (HeroClassSpec spec in list)
        {
            if (spec is null)
                throw new ArgumentNullException(nameof(classes), "В списке классов есть пустой элемент.");
            if (!seen.Add(spec.Class))
                throw new ArgumentException($"Класс {spec.Class} встречается в списке дважды.", nameof(classes));
        }

        if (!seen.Contains(defaultClass))
            throw new ArgumentException($"Класса по умолчанию {defaultClass} нет в списке классов.", nameof(defaultClass));

        Classes = list;
        DefaultClass = defaultClass;
        OwnClassItemChance = ownClassItemChance;
    }

    public StatRules Stats { get; }

    public LevelRules Levels { get; }

    public DifficultyRules Difficulty { get; }

    public int BackpackCapacity { get; }

    /// <summary>Классы героя в порядке данных. Пустой список — правила без классов (см. <see cref="HasClasses"/>).</summary>
    public IReadOnlyList<HeroClassSpec> Classes { get; }

    /// <summary>Класс по умолчанию; <see cref="HeroClass.None"/> у правил без классов.</summary>
    public HeroClass DefaultClass { get; }

    /// <summary>Доля своего класса среди классовых предметов добычи и магазина; 0 у правил без классов.</summary>
    public float OwnClassItemChance { get; }

    /// <summary>
    /// Есть ли классы. Без них профиль героя без класса: экипировка принимает любое оружие и щит, смены класса нет.
    /// Так собирают профили тестов, которым классы не нужны; игра всегда берёт правила с классами.
    /// </summary>
    public bool HasClasses => Classes.Count > 0;

    /// <summary>Класс из списка по номеру; <c>null</c> — такого класса в правилах нет.</summary>
    public HeroClassSpec? FindClass(HeroClass heroClass) => Classes.FirstOrDefault(c => c.Class == heroClass);

    /// <summary>Правила магазина; <c>null</c> — магазина нет.</summary>
    public ShopRules? Shop { get; }

    /// <summary>Цены магазина; <c>null</c> — магазина нет.</summary>
    public PriceRules? Prices { get; }

    /// <summary>Есть ли магазин: заданы и <see cref="Shop"/>, и <see cref="Prices"/>.</summary>
    // [MemberNotNullWhen] — подсказка компилятору: после проверки HasShop == true оба свойства не null.
    [MemberNotNullWhen(true, nameof(Shop), nameof(Prices))]
    public bool HasShop => Shop is not null && Prices is not null;
}
