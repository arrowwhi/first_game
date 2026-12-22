using Game.Core.Items;
using Game.Core.Save;
using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Всё постоянное состояние героя между заходами (DESIGN.md, 10): характеристики, уровень и очки, экипировка,
/// рюкзак, золото и открытые ступени сложности. Его будет держать автозагрузка <c>Session</c>,
/// его же сохраняет и восстанавливает <c>Game.Core.Save.SaveMapper</c>.
/// <para>
/// Связь уровня с характеристиками профиль держит сам: при создании и после каждого
/// <see cref="Progression.HeroLevel.PointsChanged"/> он вызывает <see cref="Progression.HeroLevel.ApplyTo"/>,
/// поэтому базы основных в <see cref="Stats"/> всегда равны стартовой базе плюс разложенные очки.
/// Модификаторы надетых предметов вешает <see cref="Items.Equipment"/> на тот же <see cref="Stats"/>.
/// </para>
/// </summary>
public sealed class HeroProfile
{
    /// <summary>Новый профиль: уровень 1, ничего не надето, рюкзак пуст, золота нет, открыта ступень 1.</summary>
    /// <exception cref="ArgumentNullException">Правила равны <c>null</c>.</exception>
    public HeroProfile(ProfileRules rules)
        : this(rules, NewHeroLevel(rules), new Wallet(), NewTiers(rules))
    {
    }

    /// <summary>
    /// Профиль из готовых частей, например восстановленных из сохранения. Рюкзак и экипировка создаются пустыми:
    /// предметы кладутся и надеваются после создания.
    /// </summary>
    /// <param name="rules">Правила профиля.</param>
    /// <param name="heroLevel">Уровень и очки. Построен на <see cref="ProfileRules.Levels"/> этих же правил.</param>
    /// <param name="wallet">Золото.</param>
    /// <param name="tiers">Открытые ступени. Построены на <see cref="ProfileRules.Difficulty"/> этих же правил.</param>
    /// <exception cref="ArgumentNullException">Один из аргументов равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Уровень или ступени построены на других правилах.</exception>
    public HeroProfile(ProfileRules rules, HeroLevel heroLevel, Wallet wallet, DifficultyTiers tiers)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(heroLevel);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(tiers);
        // Сравнение по ссылке: правила — классы без своего Equals, нужен именно тот же объект.
        if (!ReferenceEquals(heroLevel.Rules, rules.Levels))
            throw new ArgumentException("Уровень героя построен на других правилах уровней.", nameof(heroLevel));
        if (!ReferenceEquals(tiers.Rules, rules.Difficulty))
            throw new ArgumentException("Ступени построены на других правилах сложности.", nameof(tiers));

        Rules = rules;
        Stats = new StatBlock(rules.Stats);
        HeroLevel = heroLevel;
        Equipment = new Equipment(Stats);
        Backpack = new Backpack(rules.BackpackCapacity);
        Wallet = wallet;
        Tiers = tiers;

        HeroLevel.ApplyTo(Stats);
        // Подписка без отписки: уровень принадлежит профилю и живёт ровно столько же.
        HeroLevel.PointsChanged += () => HeroLevel.ApplyTo(Stats);
    }

    /// <summary>
    /// Новая игра: новый профиль, на котором надеты стартовые предметы правил (<see cref="ProfileRules.StartingItems"/>).
    /// Каждый — <see cref="ItemInstance"/> без бонусов с базой из справочника. Это единственный путь к новому герою:
    /// им пользуются и новая игра в <c>Session</c>, и профиль по умолчанию для прямого запуска сцен.
    /// Профиль из сохранения сюда не идёт: его экипировка — выбор игрока, в том числе пустые руки.
    /// </summary>
    /// <exception cref="ArgumentNullException">Правила или справочник равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Базы стартового предмета нет в справочнике или она не подходит к месту.</exception>
    // Статический метод-фабрика, как static-функция класса в C++: конструктор остаётся «пустым» профилем,
    // а заполнение по данным живёт здесь.
    public static HeroProfile CreateNew(ProfileRules rules, IItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(catalog);

        var profile = new HeroProfile(rules);
        foreach (StartingItem start in rules.StartingItems)
        {
            if (!catalog.TryGetBase(start.BaseId, out ItemBaseSpec? itemBase))
                throw new ArgumentException(
                    $"Стартовый предмет для места {start.Slot}: базы «{start.BaseId}» нет в справочнике предметов.",
                    nameof(rules));

            var item = new ItemInstance(itemBase, start.Level, start.Rarity, Array.Empty<AffixRoll>());
            if (!profile.Equipment.TryEquip(item, start.Slot, out _))
                throw new ArgumentException(
                    $"Стартовый предмет «{start.BaseId}» ({itemBase.Slot}) не подходит к месту {start.Slot}.",
                    nameof(rules));
        }

        return profile;
    }

    public ProfileRules Rules { get; }

    /// <summary>Характеристики героя: базы основных от уровня, модификаторы от экипировки.</summary>
    public StatBlock Stats { get; }

    /// <summary>Уровень, опыт и очки.</summary>
    // Свойство названо как его тип. C# это разрешает («Color Color»): по контексту видно, где тип, а где свойство.
    public HeroLevel HeroLevel { get; }

    /// <summary>Надетые предметы; построена на <see cref="Stats"/>.</summary>
    public Equipment Equipment { get; }

    public Backpack Backpack { get; }

    public Wallet Wallet { get; }

    /// <summary>Открытые ступени сложности по уровням.</summary>
    public DifficultyTiers Tiers { get; }

    // Вспомогательные функции для цепочки конструкторов: в : this(...) нельзя написать проверку отдельной строкой,
    // а без неё rules.Levels при null бросил бы NullReferenceException вместо ArgumentNullException.
    private static HeroLevel NewHeroLevel(ProfileRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new HeroLevel(rules.Levels);
    }

    private static DifficultyTiers NewTiers(ProfileRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new DifficultyTiers(rules.Difficulty);
    }
}
