using Game.Core.Items;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Core.Talents;

namespace Game.Core.Progression;

/// <summary>
/// Всё постоянное состояние героя между заходами (DESIGN.md, 10): класс, характеристики, уровень и очки, экипировка,
/// рюкзак, золото, открытые ступени сложности и ассортимент магазина. Его будет держать автозагрузка <c>Session</c>,
/// его же сохраняет и восстанавливает <c>Game.Core.Save.SaveMapper</c>.
/// <para>
/// Связь уровня с характеристиками профиль держит сам: при создании и после каждого
/// <see cref="Progression.HeroLevel.PointsChanged"/> он вызывает <see cref="Progression.HeroLevel.ApplyTo(StatBlock, Func{StatId, float})"/>,
/// поэтому базы основных в <see cref="Stats"/> всегда равны стартовой базе плюс разложенные очки. Стартовая база —
/// класса героя (<see cref="StartingPrimary"/>): она следует за классом при создании, смене и загрузке.
/// Модификаторы надетых предметов вешает <see cref="Items.Equipment"/> на тот же <see cref="Stats"/>.
/// </para>
/// <para>
/// Магазин (<see cref="Shop"/>) есть, если он есть в правилах (<see cref="ProfileRules.HasShop"/>). Его ассортимент —
/// часть профиля: он сохраняется вместе с героем и меняется только покупкой и явным <see cref="RestockShop"/>.
/// </para>
/// <para>
/// Класс героя (<see cref="Class"/>, DESIGN.md, 6.6) хранится в экипировке: она по нему решает, что можно надеть.
/// Меняется он только через <see cref="TryChangeClass"/>. Стартовый набор выдаётся один раз на класс:
/// кому он уже выдан, записано в <see cref="StartingKitsGiven"/>. У правил без классов (<see cref="ProfileRules.HasClasses"/>)
/// класс <see cref="HeroClassId.None"/> и смены класса нет.
/// </para>
/// <para>
/// Таланты (DESIGN.md, 6.7): у каждого класса с деревом своя раскладка постоянных очков (<see cref="TalentsOf"/>),
/// смена класса чужие раскладки не трогает. Очков в каждой — уровень героя минус один.
/// </para>
/// <para>
/// Рекорд бесконечного режима (<see cref="EndlessBest"/>, PLAN.md, шаг 14) — наибольшее число пройденных комнат
/// за один заход. Он только растёт: <see cref="RecordEndlessDepth"/> записывает его на каждой зачистке.
/// </para>
/// </summary>
public sealed class HeroProfile
{
    // Классы, которым выдан стартовый набор. HashSet — как std::unordered_set; наружу только чтение.
    private readonly HashSet<string> _startingKitsGiven = new();

    // Раскладки талантов по Id класса; класса без дерева здесь нет.
    private readonly Dictionary<string, TalentLoadout> _talents = new(StringComparer.Ordinal);

    /// <summary>
    /// Новый профиль: класс по умолчанию (<see cref="ProfileRules.DefaultClass"/>), стартовый набор не выдан,
    /// уровень 1, ничего не надето, рюкзак пуст, золота нет, открыта ступень 1, ассортимент магазина пуст
    /// (его заполняет первый <see cref="RestockShop"/>). Героя для новой игры собирает <see cref="CreateNew"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Правила равны <c>null</c>.</exception>
    public HeroProfile(ProfileRules rules)
        : this(rules, NewHeroLevel(rules), new Wallet(), NewTiers(rules))
    {
    }

    /// <summary>
    /// Профиль из готовых частей, например восстановленных из сохранения. Рюкзак и экипировка создаются пустыми:
    /// предметы кладутся и надеваются после создания. Ассортимент магазина приходит сразу: у <see cref="Shop"/>
    /// нет метода «положить товар».
    /// </summary>
    /// <param name="rules">Правила профиля.</param>
    /// <param name="heroLevel">Уровень и очки. Построен на <see cref="ProfileRules.Levels"/> этих же правил.</param>
    /// <param name="wallet">Золото.</param>
    /// <param name="tiers">Открытые ступени. Построены на <see cref="ProfileRules.Difficulty"/> этих же правил.</param>
    /// <param name="shopStock">
    /// Ассортимент магазина по порядку; <c>null</c> — пустой. Не больше <see cref="ShopRules.StockSize"/>, без <c>null</c>
    /// и повторов. Непустой ассортимент без магазина в правилах — ошибка.
    /// </param>
    /// <param name="heroClass">
    /// Класс героя; <c>null</c> — <see cref="ProfileRules.DefaultClass"/>. Есть в <see cref="ProfileRules.Classes"/>;
    /// у правил без классов только <see cref="HeroClassId.None"/>.
    /// </param>
    /// <param name="startingKitsGiven">Классы, которым стартовый набор уже выдан; <c>null</c> — никому. Все есть в правилах.</param>
    /// <param name="endlessBest">Рекорд бесконечного режима (<see cref="EndlessBest"/>), не меньше нуля.</param>
    /// <exception cref="ArgumentNullException">Один из обязательных аргументов или товар равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Рекорд отрицательный.</exception>
    /// <exception cref="ArgumentException">
    /// Уровень или ступени построены на других правилах, ассортимент неверен, у правил нет магазина
    /// или класса нет в правилах.
    /// </exception>
    public HeroProfile(
        ProfileRules rules,
        HeroLevel heroLevel,
        Wallet wallet,
        DifficultyTiers tiers,
        IEnumerable<ItemInstance>? shopStock = null,
        string? heroClass = null,
        IEnumerable<string>? startingKitsGiven = null,
        int endlessBest = 0)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(heroLevel);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(tiers);
        ArgumentOutOfRangeException.ThrowIfNegative(endlessBest);
        // Сравнение по ссылке: правила — классы без своего Equals, нужен именно тот же объект.
        if (!ReferenceEquals(heroLevel.Rules, rules.Levels))
            throw new ArgumentException("Уровень героя построен на других правилах уровней.", nameof(heroLevel));
        if (!ReferenceEquals(tiers.Rules, rules.Difficulty))
            throw new ArgumentException("Ступени построены на других правилах сложности.", nameof(tiers));

        // ToList — один проход по перечислению: его можно было бы прочитать только раз (как input iterator в C++).
        List<ItemInstance> stock = shopStock?.ToList() ?? [];
        if (rules.HasShop)
            Shop = new Shop(rules.Shop, rules.Prices, stock);
        else if (stock.Count > 0)
            throw new ArgumentException("У правил профиля нет магазина, а ассортимент передан.", nameof(shopStock));

        string chosen = heroClass ?? rules.DefaultClass;
        HeroClassSpec? classSpec = rules.FindClass(chosen);
        if (rules.HasClasses ? classSpec is null : chosen != HeroClassId.None)
            throw new ArgumentException($"Класса {chosen} нет в правилах профиля.", nameof(heroClass));
        foreach (string given in startingKitsGiven ?? [])
        {
            if (rules.FindClass(given) is null)
                throw new ArgumentException($"Стартовый набор выдан классу {given}, а его нет в правилах профиля.", nameof(startingKitsGiven));
            _startingKitsGiven.Add(given);
        }

        Rules = rules;
        Stats = new StatBlock(rules.Stats);
        HeroLevel = heroLevel;
        Equipment = new Equipment(Stats);
        if (classSpec is not null)
            Equipment.SetClass(classSpec.Class, classSpec.HasShieldSlot);
        Backpack = new Backpack(rules.BackpackCapacity);
        Wallet = wallet;
        Tiers = tiers;
        EndlessBest = endlessBest;
        foreach (HeroClassSpec spec in rules.Classes)
        {
            if (spec.Talents is { } tree)
                _talents.Add(spec.Class, new TalentLoadout(tree, heroLevel));
        }

        // Класс уже в экипировке: база основных — его (из сохранения тоже, класс восстановлен до этой строки).
        ApplyLevel();
        // Подписка без отписки: уровень принадлежит профилю и живёт ровно столько же.
        HeroLevel.PointsChanged += ApplyLevel;
    }

    /// <summary>
    /// Новая игра (DESIGN.md, 6.6): новый профиль выбранного класса, на котором надет стартовый набор класса
    /// (<see cref="HeroClassSpec.StartingItems"/>); класс записан в <see cref="StartingKitsGiven"/>. Каждый предмет —
    /// <see cref="ItemInstance"/> без бонусов с базой из справочника. Это единственный путь к новому герою: им пользуются
    /// и новая игра в <c>Session</c>, и профиль по умолчанию для прямого запуска сцен (с <see cref="ProfileRules.DefaultClass"/>).
    /// Профиль из сохранения сюда не идёт: его экипировка — выбор игрока, в том числе пустые руки.
    /// </summary>
    /// <exception cref="ArgumentNullException">Правила или справочник равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// Класса нет в правилах, базы стартового предмета нет в справочнике, она не подходит к месту или она чужого класса.
    /// </exception>
    // Статический метод-фабрика, как static-функция класса в C++: конструктор остаётся «пустым» профилем,
    // а заполнение по данным живёт здесь.
    public static HeroProfile CreateNew(ProfileRules rules, IItemCatalog catalog, string heroClass)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(catalog);
        HeroClassSpec spec = rules.FindClass(heroClass)
            ?? throw new ArgumentException($"Класса {heroClass} нет в правилах профиля.", nameof(heroClass));

        var profile = new HeroProfile(rules, NewHeroLevel(rules), new Wallet(), NewTiers(rules), heroClass: heroClass);
        IReadOnlyList<(EquipSlot Slot, ItemInstance Item)> kit = BuildStartingKit(spec, catalog);
        foreach ((EquipSlot slot, ItemInstance item) in kit)
        {
            if (!profile.Equipment.TryEquip(item, slot, out _))
                throw new InvalidOperationException($"Стартовый предмет «{item.Base.Id}» не надет в место {slot} после проверки.");
        }

        // Пустой набор выданным не считается (см. TryChangeClass).
        if (kit.Count > 0)
            profile._startingKitsGiven.Add(heroClass);
        return profile;
    }

    public ProfileRules Rules { get; }

    /// <summary>Класс сменился (<see cref="TryChangeClass"/>); аргумент — новый класс. Приходит один раз, после всей смены.</summary>
    public event Action<string>? ClassChanged;

    /// <summary>Класс героя; <see cref="HeroClassId.None"/> у правил без классов. Хранится в <see cref="Equipment"/>.</summary>
    public string Class => Equipment.Class;

    /// <summary>Классы, которым стартовый набор уже выдан: второй раз он не выдаётся. Только для чтения.</summary>
    public IReadOnlyCollection<string> StartingKitsGiven => _startingKitsGiven;

    /// <summary>Характеристики героя: базы основных от класса и уровня, модификаторы от экипировки.</summary>
    public StatBlock Stats { get; }

    /// <summary>
    /// Стартовая база основной характеристики героя до раскладки очков (DESIGN.md, 6.6): база текущего класса
    /// (<see cref="HeroClassSpec.BasePrimaries"/>), а если своей базы у класса нет или классов нет вовсе —
    /// общая из <see cref="LevelRules.StartingPrimary"/>. База в <see cref="Stats"/> = это значение + разложенные очки.
    /// </summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public float StartingPrimary(StatId primary) =>
        ClassSpec is { } spec ? spec.StartingPrimary(primary, Rules.Levels) : Rules.Levels.StartingPrimary(primary);

    /// <summary>
    /// Данные текущего класса из правил профиля; <c>null</c> у правил без классов (<see cref="HeroClassId.None"/>).
    /// По ним интерфейс решает, какие производные показывать (<see cref="ClassStatRelevance.IsShown"/>).
    /// </summary>
    public HeroClassSpec? ClassSpec => Rules.FindClass(Class);

    /// <summary>
    /// Раскладка талантов текущего класса; <c>null</c> — у класса нет дерева. После смены класса это другой объект:
    /// подписчик берёт его заново по <see cref="ClassChanged"/>.
    /// </summary>
    public TalentLoadout? Talents => TalentsOf(Class);

    /// <summary>
    /// Раскладка талантов класса, не обязательно текущего; <c>null</c> — класса нет в правилах или у него нет дерева.
    /// Объект один на всю жизнь профиля.
    /// </summary>
    public TalentLoadout? TalentsOf(string heroClass) => _talents.GetValueOrDefault(heroClass);

    /// <summary>Уровень, опыт и очки.</summary>
    // Свойство названо как его тип. C# это разрешает («Color Color»): по контексту видно, где тип, а где свойство.
    public HeroLevel HeroLevel { get; }

    /// <summary>Надетые предметы; построена на <see cref="Stats"/>.</summary>
    public Equipment Equipment { get; }

    public Backpack Backpack { get; }

    public Wallet Wallet { get; }

    /// <summary>Открытые ступени сложности по уровням.</summary>
    public DifficultyTiers Tiers { get; }

    /// <summary>
    /// Магазин лагеря с ассортиментом этого героя; <c>null</c>, если у правил нет магазина (<see cref="ProfileRules.HasShop"/>).
    /// Покупка и продажа — <see cref="Progression.Shop.TryBuy"/> и <see cref="Progression.Shop.Sell"/> с <see cref="Wallet"/>
    /// и <see cref="Backpack"/> этого профиля.
    /// </summary>
    public Shop? Shop { get; }

    /// <summary>
    /// Рекорд бесконечного режима: наибольшее число комнат, пройденных за один заход. 0 у нового профиля.
    /// Меняется только через <see cref="RecordEndlessDepth"/>.
    /// </summary>
    // private set — снаружи только чтение, как публичный геттер при приватном поле в C++.
    public int EndlessBest { get; private set; }

    /// <summary>
    /// Записывает рекорд, если <paramref name="roomsCleared"/> больше текущего. Зовётся на каждой зачистке комнаты,
    /// поэтому рекорд не теряется при выходе из захода через паузу.
    /// </summary>
    /// <param name="roomsCleared">Сколько комнат пройдено в текущем заходе.</param>
    /// <returns><c>true</c>, если рекорд стал новым; меньшее или равное число ничего не меняет.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Число отрицательное.</exception>
    public bool RecordEndlessDepth(int roomsCleared)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(roomsCleared);
        if (roomsCleared <= EndlessBest)
            return false;
        EndlessBest = roomsCleared;
        return true;
    }

    /// <summary>
    /// Пересоздаёт ассортимент магазина
    /// (<see cref="Progression.Shop.Restock(int, IReadOnlyDictionary{Rarity, float}, ShopStockSource, Random, string, float)"/>).
    /// Уровень предметов — по высшей открытой ступени героя среди всех уровней
    /// (<see cref="DifficultyRules.ItemLevelForTier"/> от <see cref="DifficultyTiers.HighestOverall"/>), редкость —
    /// лучшая из броска по весам магазина и «пола» этой же ступени (<see cref="TierSpec.LootRarityWeights"/>),
    /// как у добычи с монстров. На ступени 1 пол «только обычный», и ассортимент тот же, что без пола.
    /// База — «чаще своё» по классу героя на момент обновления (<see cref="ProfileRules.OwnClassItemChance"/>, DESIGN.md, 6.6).
    /// <para>
    /// ЧЕРНОВИК правила уровня и редкости. Когда звать, решает лагерь: после возврата из захода и при входе,
    /// если ассортимент пуст.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">У профиля нет магазина.</exception>
    public void RestockShop(ShopStockSource source, Random rng)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rng);
        if (Shop is null)
            throw new InvalidOperationException("У профиля нет магазина: в правилах не заданы ShopRules и PriceRules.");

        int tier = Tiers.HighestOverall;
        Shop.Restock(Rules.Difficulty.ItemLevelForTier(tier), Rules.Difficulty.Tier(tier).LootRarityWeights, source, rng,
            Class, Rules.OwnClassItemChance);
    }

    /// <summary>
    /// Сколько свободных ячеек рюкзака нужно, чтобы сменить класс на <paramref name="target"/>: оружие и щит,
    /// которые новый класс не принимает, плюс предметы стартового набора (если он ещё не выдан), чьё место останется
    /// занятым. 0 — для неизвестного класса и для текущего. Только отвечает, ничего не меняет.
    /// </summary>
    public int ClassChangeSpaceNeeded(string target)
    {
        if (target == Class || Rules.FindClass(target) is not { } spec)
            return 0;

        List<EquipSlot> removed = SlotsToClear(spec);
        if (_startingKitsGiven.Contains(target))
            return removed.Count;
        int kitToBackpack = spec.StartingItems.Count(start => Equipment.Get(start.Slot) is not null && !removed.Contains(start.Slot));
        return removed.Count + kitToBackpack;
    }

    /// <summary>
    /// Смена класса в лагере (DESIGN.md, 6.6) одной операцией. Порядок:
    /// <list type="number">
    /// <item>оружие и щит, которые новый класс не принимает (<see cref="Equipment.ClassRefusal"/>), уходят в конец рюкзака
    /// по порядку мест; броня и амулет остаются;</item>
    /// <item>экипировка получает новый класс, активным становится <see cref="EquipSlot.Weapon1"/>;</item>
    /// <item>разложенные очки возвращаются (<see cref="Progression.HeroLevel.ResetAllocation"/>), базы основных
    /// становятся базой нового класса (<see cref="StartingPrimary"/>);</item>
    /// <item>если классу ещё не выдан стартовый набор, он надевается в освободившиеся места
    /// (место занято — предмет в рюкзак), а класс записывается в <see cref="StartingKitsGiven"/>.</item>
    /// </list>
    /// Перед первым изменением проверяется всё: класс есть в правилах, в рюкзаке хватает места
    /// (<see cref="ClassChangeSpaceNeeded"/>), базы стартового набора есть в справочнике и подходят классу.
    /// При отказе ничего не меняется. Характеристики меняются одной пакетной правкой (<see cref="StatBlock.Batch"/>),
    /// <see cref="ClassChanged"/> приходит один раз в конце; события экипировки и рюкзака — по ходу, как у <see cref="ItemTransfer"/>.
    /// </summary>
    /// <param name="target">Новый класс.</param>
    /// <param name="catalog">Справочник баз: из него собирается стартовый набор.</param>
    /// <exception cref="ArgumentNullException">Справочник равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Стартовый набор класса неверен (нет базы, чужой класс, не то место): ничего не изменилось.</exception>
    /// <exception cref="InvalidOperationException">Подписчик событий изменил рюкзак или экипировку во время смены.</exception>
    public ClassChangeResult TryChangeClass(string target, IItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (target == Class)
            return ClassChangeResult.SameClass;
        if (Rules.FindClass(target) is not { } spec)
            return ClassChangeResult.UnknownClass;
        if (Backpack.FreeSlots < ClassChangeSpaceNeeded(target))
            return ClassChangeResult.BackpackFull;

        List<EquipSlot> toClear = SlotsToClear(spec);
        bool giveKit = !_startingKitsGiven.Contains(target);
        // Набор собирается до первого изменения: неверные данные бросят исключение, пока профиль цел.
        IReadOnlyList<(EquipSlot Slot, ItemInstance Item)> kit = giveKit ? BuildStartingKit(spec, catalog) : [];

        Stats.Batch(() =>
        {
            foreach (EquipSlot slot in toClear)
            {
                ItemInstance item = Equipment.Unequip(slot)
                    ?? throw new InvalidOperationException($"Место {slot} опустело во время смены класса.");
                if (!Backpack.TryAdd(item))
                    throw new InvalidOperationException($"Предмет {item.Base.Id} не лёг в рюкзак после проверки места.");
            }

            Equipment.SetClass(spec.Class, spec.HasShieldSlot);
            Equipment.SetActiveWeapon(EquipSlot.Weapon1);
            HeroLevel.ResetAllocation();
            // Если очков не было, ResetAllocation события не шлёт: базу нового класса ставим явно.
            ApplyLevel();

            foreach ((EquipSlot slot, ItemInstance item) in kit)
            {
                bool placed = Equipment.Get(slot) is null ? Equipment.TryEquip(item, slot, out _) : Backpack.TryAdd(item);
                if (!placed)
                    throw new InvalidOperationException($"Стартовый предмет {item.Base.Id} не встал ни в место {slot}, ни в рюкзак.");
            }

            // Пустой набор выданным не считается: классу, скопированному в админке, оружие добавляют позже,
            // и герой, уже ставший этим классом, должен получить набор при следующей смене на него.
            if (giveKit && kit.Count > 0)
                _startingKitsGiven.Add(target);
        });

        ClassChanged?.Invoke(target);
        return ClassChangeResult.Changed;
    }

    // Базы основных = стартовая база класса + разложенные очки. Повторный вызов ничего не меняет.
    private void ApplyLevel() => HeroLevel.ApplyTo(Stats, StartingPrimary);

    // Места, которые придётся освободить при смене на класс spec: там лежит то, что новый класс не принимает.
    private List<EquipSlot> SlotsToClear(HeroClassSpec spec) =>
        Enum.GetValues<EquipSlot>()
            .Where(slot => Equipment.Get(slot) is { } item
                && Equipment.ClassRefusal(item, spec.Class, spec.HasShieldSlot) != EquipRefusal.None)
            .ToList();

    // Предметы стартового набора без бонусов. Бросает ArgumentException, если базы нет, она не подходит к месту
    // или чужого класса: это ошибка данных, и она должна всплыть до любых изменений профиля.
    private static List<(EquipSlot Slot, ItemInstance Item)> BuildStartingKit(HeroClassSpec spec, IItemCatalog catalog)
    {
        var kit = new List<(EquipSlot, ItemInstance)>();
        foreach (StartingItem start in spec.StartingItems)
        {
            if (!catalog.TryGetBase(start.BaseId, out ItemBaseSpec? itemBase))
                throw new ArgumentException(
                    $"Стартовый предмет класса {spec.Class} для места {start.Slot}: базы «{start.BaseId}» нет в справочнике предметов.",
                    nameof(catalog));

            var item = new ItemInstance(itemBase, start.Level, start.Rarity, Array.Empty<AffixRoll>());
            if (!start.Slot.Accepts(item.Slot))
                throw new ArgumentException(
                    $"Стартовый предмет «{start.BaseId}» ({itemBase.Slot}) не подходит к месту {start.Slot}.", nameof(catalog));
            if (Equipment.ClassRefusal(item, spec.Class, spec.HasShieldSlot) != EquipRefusal.None)
                throw new ArgumentException(
                    $"Стартовый предмет «{start.BaseId}» класса {itemBase.HeroClass}, а набор класса {spec.Class}.", nameof(catalog));
            kit.Add((start.Slot, item));
        }

        return kit;
    }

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
