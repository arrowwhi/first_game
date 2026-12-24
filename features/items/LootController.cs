using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Items;

/// <summary>
/// Оркестратор добычи захода (DESIGN.md, 8): по смерти врага бросает его таблицу, раскладывает на арене монеты,
/// зелья, усиление и предмет, применяет подобранное к герою и копит добычу захода до переноса в профиль.
/// Корень сцены <c>features/items/loot_controller.tscn</c>.
/// <para>
/// О заходе и об интерфейсе не знает (CLAUDE.md, правила 3 и 4 зависимостей): смерти врагов ему передаёт сборщик
/// (<c>Main</c> подписывает <see cref="DropFor"/> на сигнал захода), интерфейс слушает его сигналы. Героя знает только
/// через его компоненты из <c>shared/components</c> и цель типа <c>Node3D</c>.
/// </para>
/// <para>
/// Порядок работы: <see cref="Setup"/> в начале захода, затем <see cref="DropFor"/> на каждую смерть, в конце
/// <see cref="TakeRunLoot"/> (забрать накопленное). Повторный <see cref="Setup"/> начинает новый заход: убирает лежащее
/// и снимает усиления; не забранное через <see cref="TakeRunLoot"/> при этом пропадает, поэтому забирать до него.
/// </para>
/// <para>
/// Шаг 11: ступень сложности захода приходит в <see cref="Setup(Node3D, HealthComponent, StatsComponent, Node3D, ItemDatabaseDef, LootTableMapDef, int, TierSpec, ulong, int)"/>
/// параметрами <see cref="TierSpec"/>: «пол» редкости (лучшая из броска по таблице врага и броска по весам ступени)
/// и множитель золота. Автозагрузку контроллер не читает: ступень передаёт сборщик (<c>Main</c>).
/// </para>
/// <para>
/// Шаг 14, комнаты: <see cref="SetLootTier"/> меняет уровень предметов и параметры ступени посреди захода (без
/// очистки), <see cref="CollectRemaining"/> при выходе из комнаты подбирает разом лежащие золото и предметы.
/// </para>
/// </summary>
public partial class LootController : Node
{
    /// <summary>
    /// Изменилось золото, подобранное за заход. <paramref name="total"/> — всё золото захода, включая уже перенесённое
    /// в профиль через <see cref="TakeRunLoot"/>: счётчик в HUD после победы не обнуляется.
    /// </summary>
    [Signal] public delegate void GoldChangedEventHandler(int total);

    /// <summary>
    /// Подобран предмет. <paramref name="name"/> — название для интерфейса: у обычного — базы
    /// (<see cref="ItemBaseDef.DisplayName"/>), у именного — его (<see cref="NamedItemDef.DisplayName"/>), без названия — Id;
    /// <paramref name="rarity"/> — число <see cref="Rarity"/>; <paramref name="named"/> — предмет именной;
    /// <paramref name="icon"/> — значок предмета (<see cref="ItemDatabaseDef.IconFor"/>), <c>null</c> — значка нет.
    /// </summary>
    [Signal] public delegate void ItemPickedEventHandler(string name, int rarity, bool named, Texture2D? icon);

    /// <summary>Герой коснулся предмета, а места в рюкзаке захода нет: предмет остался лежать.</summary>
    [Signal] public delegate void BackpackFullEventHandler();

    /// <summary>
    /// Усиление начало действовать или продлено. <paramref name="kind"/> — число <see cref="BuffKind"/>,
    /// <paramref name="duration"/> — сколько секунд осталось теперь.
    /// </summary>
    [Signal] public delegate void BuffStartedEventHandler(int kind, float duration);

    /// <summary>Усиление кончилось или снято (смерть героя, новый заход). <paramref name="kind"/> — число <see cref="BuffKind"/>.</summary>
    [Signal] public delegate void BuffEndedEventHandler(int kind);

    /// <summary>
    /// Подобрано зелье маны: вернуть герою <paramref name="fraction"/> максимума маны.
    /// Зелье подбирается всегда, в том числе при полной мане. Ману восполняет подписчик: в игре это
    /// <c>Main</c>, который связывает сигнал с <c>ManaComponent.RestoreFraction</c> героя.
    /// </summary>
    [Signal] public delegate void ManaPotionPickedEventHandler(float fraction);

    /// <summary>
    /// Шаг 12: подобрано зелье здоровья, герой уже вылечен на <paramref name="fraction"/> максимума здоровья.
    /// Для звука подбора: само лечение видно по сигналам здоровья героя.
    /// </summary>
    [Signal] public delegate void HealthPotionPickedEventHandler(float fraction);

    [Export] private PickupRulesDef _rules = null!;

    /// <summary>Все усиления, по одному на вид <see cref="BuffKind"/> (явный список, CLAUDE.md, «Данные», правило 5).</summary>
    [Export] private Godot.Collections.Array<BuffDef> _buffs = new();

    [ExportGroup("Сцены")]
    [Export] private PackedScene _coinScene = null!;
    [Export] private PackedScene _healthPotionScene = null!;
    [Export] private PackedScene _manaPotionScene = null!;
    [Export] private PackedScene _buffScene = null!;
    [Export] private PackedScene _itemScene = null!;

    /// <summary>
    /// Вариант оформления именного предмета на арене: номер материала в <c>_variantMaterials</c> сцены предмета
    /// (у обычных — номер редкости 0–3, у именного — следующий).
    /// </summary>
    [Export] private int _namedItemVariant = 4;

    // Зависимости захода из Setup.
    private Node3D? _target;
    private HealthComponent? _heroHealth;
    // Здоровье, на чьи сигналы контроллер подписан сейчас (отдельно от _heroHealth, как в HudRoot).
    private HealthComponent? _boundHealth;
    private StatsComponent? _heroStats;
    private Node3D? _pickupsRoot;
    private ItemDatabaseDef? _database;
    private LootTableMapDef? _lootMap;

    // Параметры ступени из Setup: пол редкости и множитель золота. null — без ступени (прежний Setup): пол
    // «только обычный» и золото без множителя, добыча как до шага 11.
    private TierSpec? _tierLoot;

    private Random _rng = new(0);
    private RunLoot _runLoot = new(0);
    private readonly BuffTimers _buffTimers = new();
    private readonly Dictionary<BuffKind, BuffDef> _buffDefs = new();
    private readonly Dictionary<BuffKind, BuffSpec> _buffSpecs = new();
    private readonly List<Pickup> _pickups = new();

    // Номер захода: отложенная раскладка добычи прошлого захода (см. DropFor) после Setup или ClearArena не появляется.
    private int _generation;
    // Враги без строки в карте добычи, о которых уже предупредили: одно предупреждение на Id, а не на каждую смерть.
    private readonly HashSet<string> _warnedUnmappedEnemies = new();
    // Выпал именной, а список именных пуст: предупреждаем один раз за заход.
    private bool _warnedNoNamed;
    private bool _buffsBuilt;

    /// <summary>Вызван ли <see cref="Setup"/>.</summary>
    public bool IsSetUp { get; private set; }

    /// <summary>Зерно генератора добычи этого захода.</summary>
    public ulong Seed { get; private set; }

    /// <summary>Ступень сложности захода: уровень выпадающих предметов.</summary>
    public int Tier { get; private set; } = 1;

    /// <summary>
    /// Уровень предметов следующих бросков: то же число, что <see cref="Tier"/>. Имя для бесконечного режима, где уровень
    /// предметов задаёт глубина комнаты (<see cref="SetLootTier"/>), а не номер ступени.
    /// </summary>
    public int ItemLevel => Tier;

    /// <summary>Класс героя этого захода: по нему база предмета выбирается «чаще своё». None — без предпочтения.</summary>
    public HeroClass HeroClass { get; private set; } = HeroClass.None;

    /// <summary>Доля своего класса среди классовых предметов этого захода.</summary>
    public float OwnClassChance { get; private set; }

    /// <summary>Множитель золота ступени захода; 1 — без множителя (Setup без параметров ступени).</summary>
    public float GoldMultiplier => _tierLoot?.GoldMultiplier ?? 1f;

    /// <summary>Есть ли у захода пол редкости ступени (Setup с параметрами ступени).</summary>
    public bool HasRarityFloor => _tierLoot != null;

    /// <summary>
    /// Что выпало при последнем <see cref="DropFor"/>: золото уже с множителем ступени, редкость — с полом.
    /// <c>null</c> — с последнего <see cref="Setup"/> бросков не было. Для проверок: по нему видно распределение
    /// без раскладки на арене.
    /// </summary>
    public LootDrop? LastDrop { get; private set; }

    /// <summary>Золото, подобранное и ещё не забранное через <see cref="TakeRunLoot"/>.</summary>
    public int RunGold => _runLoot.Gold;

    /// <summary>Всё золото, подобранное за заход, включая уже забранное. Это число показывает HUD.</summary>
    public int GoldCollected { get; private set; }

    /// <summary>Предметы, подобранные и ещё не забранные, в порядке подбора.</summary>
    public IReadOnlyList<ItemInstance> RunItems => _runLoot.Items;

    /// <summary>Сколько ещё предметов поместится в рюкзак захода.</summary>
    public int FreeItemSlots => _runLoot.FreeSlots;

    /// <summary>Объекты, лежащие на арене сейчас. Для песочницы.</summary>
    public IReadOnlyList<Pickup> Pickups => _pickups;

    /// <summary>
    /// Копия списка лежащих объектов массивом Godot: для проверок скриптом на GDScript, который не видит
    /// IReadOnlyList из C#. Сколько предметов в рюкзаке захода — <see cref="RunItemCount"/>, их базы — <see cref="GetRunItemIds"/>.
    /// </summary>
    public Godot.Collections.Array<Pickup> GetPickups() => new(_pickups);

    /// <summary>Сколько предметов в рюкзаке захода.</summary>
    public int RunItemCount => _runLoot.Items.Count;

    /// <summary>Id баз предметов рюкзака захода по порядку подбора. Для проверок скриптом.</summary>
    public string[] GetRunItemIds() => _runLoot.Items.Select(i => i.Base.Id).ToArray();

    /// <summary>Id именных предметов рюкзака захода по порядку подбора, у обычных пустая строка. Для проверок скриптом.</summary>
    public string[] GetRunItemNamedIds() => _runLoot.Items.Select(i => i.NamedId ?? "").ToArray();

    /// <summary>Сколько секунд осталось усилению вида <paramref name="kind"/> (число <see cref="BuffKind"/>); 0 — не действует.</summary>
    public float BuffTimeLeft(int kind) => _buffTimers.Remaining((BuffKind)kind);

    /// <summary>
    /// Начинает заход добычи: убирает лежащее, снимает усиления, заводит генератор с зерном и пустую добычу захода.
    /// Не забранная через <see cref="TakeRunLoot"/> добыча прошлого захода пропадает.
    /// </summary>
    /// <param name="target">Цель притяжения монет: герой как <c>Node3D</c>.</param>
    /// <param name="heroHealth">Здоровье героя: лечение зельем; мёртвый герой ничего не подбирает.</param>
    /// <param name="heroStats">Характеристики героя: на них вешаются модификаторы усилений.</param>
    /// <param name="pickupsRoot">Куда класть объекты на арене.</param>
    /// <param name="database">Базы и бонусы предметов.</param>
    /// <param name="lootMap">Какая таблица у какого врага.</param>
    /// <param name="tier">Ступень сложности захода: уровень предметов, не меньше 1.</param>
    /// <param name="seed">Зерно: одинаковое зерно и одинаковые смерти дают одинаковую добычу.</param>
    /// <param name="freeBackpackSlots">Сколько ячеек рюкзака профиля свободно: столько предметов можно подобрать.</param>
    /// <remarks>
    /// Без параметров ступени: пол редкости «только обычный», золото без множителя. Так зовут тестовые сцены
    /// и скрипты; заход зовёт перегрузку с <see cref="TierSpec"/>.
    /// </remarks>
    public void Setup(
        Node3D target,
        HealthComponent heroHealth,
        StatsComponent heroStats,
        Node3D pickupsRoot,
        ItemDatabaseDef database,
        LootTableMapDef lootMap,
        int tier,
        ulong seed,
        int freeBackpackSlots)
    {
        SetupCore(target, heroHealth, heroStats, pickupsRoot, database, lootMap, tier, null, seed, freeBackpackSlots);
    }

    /// <summary>
    /// То же, что <see cref="Setup(Node3D, HealthComponent, StatsComponent, Node3D, ItemDatabaseDef, LootTableMapDef, int, ulong, int)"/>,
    /// плюс параметры ступени: редкость предмета поднимается полом <see cref="TierSpec.LootRarityWeights"/>
    /// (<see cref="LootRoller.Roll(LootTableSpec, IReadOnlyDictionary{Rarity, float}, Random)"/>), золото каждого
    /// броска умножается через <see cref="TierSpec.ScaleGold"/>.
    /// <para>
    /// Godot регистрирует для скриптов только методы с типами, которые он умеет передавать; <see cref="TierSpec"/> —
    /// обычный класс C#, поэтому эта перегрузка видна только из C#, а скриптам GDScript остаётся прежняя.
    /// </para>
    /// </summary>
    /// <param name="tier">Номер ступени: уровень предметов, не меньше 1.</param>
    /// <param name="tierLoot">Параметры той же ступени из правил ступеней.</param>
    /// <param name="heroClass">
    /// Класс героя на этот заход (DESIGN.md, 6.6): база выпавшего предмета выбирается «чаще своё»
    /// (<see cref="LootRoller.PickBase(IReadOnlyList{ItemBaseSpec}, HeroClass, float, Random)"/>).
    /// <see cref="HeroClass.None"/> — без предпочтения, как до классов. Класс в заходе не меняется: его меняют в лагере.
    /// </param>
    /// <param name="ownClassChance">Доля своего класса среди классовых предметов, в [0, 1] (<c>ProfileRules.OwnClassItemChance</c>).</param>
    public void Setup(
        Node3D target,
        HealthComponent heroHealth,
        StatsComponent heroStats,
        Node3D pickupsRoot,
        ItemDatabaseDef database,
        LootTableMapDef lootMap,
        int tier,
        TierSpec tierLoot,
        ulong seed,
        int freeBackpackSlots,
        HeroClass heroClass = HeroClass.None,
        float ownClassChance = 0f)
    {
        if (tierLoot == null)
            GD.PushError($"{Name}: Setup без параметров ступени {tier}: пол редкости и множитель золота не применяются.");
        SetupCore(target, heroHealth, heroStats, pickupsRoot, database, lootMap, tier, tierLoot, seed, freeBackpackSlots);
        HeroClass = heroClass;
        OwnClassChance = Math.Clamp(ownClassChance, 0f, 1f);
    }

    private void SetupCore(
        Node3D target,
        HealthComponent heroHealth,
        StatsComponent heroStats,
        Node3D pickupsRoot,
        ItemDatabaseDef database,
        LootTableMapDef lootMap,
        int tier,
        TierSpec? tierLoot,
        ulong seed,
        int freeBackpackSlots)
    {
        // Прошлый заход: лежащее убрать, усиления снять с прежних характеристик, от прежнего здоровья отписаться.
        ClearArena();
        ClearBuffs();
        UnbindHealth();

        ApplyLootTier(tier, tierLoot, "ступень");

        _target = target;
        _heroHealth = heroHealth;
        _heroStats = heroStats;
        _pickupsRoot = pickupsRoot;
        _database = database;
        _lootMap = lootMap;
        LastDrop = null;
        Seed = seed;
        // System.Random принимает зерно int: смешиваем (XOR) две половины ulong, чтобы не терять старшие биты.
        _rng = new Random(unchecked((int)(seed ^ (seed >> 32))));
        _runLoot = new RunLoot(Math.Max(0, freeBackpackSlots));
        GoldCollected = 0;
        _warnedNoNamed = false;
        HeroClass = HeroClass.None;
        OwnClassChance = 0f;

        BuildBuffs();
        IsSetUp = ValidateSetup();
        BindHealth();
        EmitSignalGoldChanged(GoldCollected);
    }

    /// <summary>
    /// Шаг 14: меняет уровень предметов, пол редкости и множитель золота для следующих бросков добычи, не начиная нового
    /// захода. Лежащие объекты, добыча, которая уже выпала и появится в конце кадра, действующие усиления, золото
    /// и предметы захода не меняются. Генератор и его зерно прежние. Новый <see cref="Setup"/> ставит свои параметры.
    /// <para>
    /// Видна только из C#: <see cref="TierSpec"/> — обычный класс C#, Godot такой метод скриптам не регистрирует
    /// (как перегрузку <see cref="Setup"/> со ступенью). Сценарии зовут её через пробу
    /// (<c>features/dev_tools/probes/LootTierProbe.cs</c>).
    /// </para>
    /// </summary>
    /// <param name="itemLevel">Уровень следующих предметов, не меньше 1 (меньше — 1 и ошибка в журнале).</param>
    /// <param name="tier">Параметры ступени: веса пола редкости и множитель золота. <c>null</c> — ошибка, ничего не меняется.</param>
    public void SetLootTier(int itemLevel, TierSpec tier)
    {
        if (tier == null)
        {
            GD.PushError($"{Name}: SetLootTier без параметров ступени, добыча прежняя.");
            return;
        }

        ApplyLootTier(itemLevel, tier, "уровень предметов");
    }

    // Общая часть Setup и SetLootTier: уровень предметов и параметры ступени следующих бросков.
    // what — как назвать число в ошибке («ступень» у Setup, как до шага 14).
    private void ApplyLootTier(int itemLevel, TierSpec? tierLoot, string what)
    {
        if (itemLevel < 1)
        {
            GD.PushError($"{Name}: {what} {itemLevel} меньше 1, предметы будут уровня 1.");
            itemLevel = 1;
        }

        Tier = itemLevel;
        _tierLoot = tierLoot;
    }

    /// <summary>
    /// Враг <paramref name="enemyId"/> умер в точке <paramref name="position"/>: бросок по его таблице и раскладка
    /// выпавшего вокруг этой точки. Именной предмет (<see cref="LootDrop.Named"/>) выбирается равновероятно из
    /// <see cref="ItemDatabaseDef.NamedSpecs"/>, его уровень — ступень, как у обычного предмета; на арене он лежит
    /// рядом с обычным, как ещё один предмет. Бросок делается сразу (порядок бросков — порядок смертей), а объекты появляются
    /// в конце кадра: смерть обычно приходит из сигнала зоны, пока движок рассылает события физики, а добавлять
    /// в это время новые зоны в дерево нельзя.
    /// </summary>
    public void DropFor(string enemyId, Vector3 position)
    {
        if (!IsSetUp)
        {
            GD.PushError($"{Name}: DropFor до Setup, добыча врага {enemyId} пропущена.");
            return;
        }

        // Незнакомый враг (нет строки в карте) получает таблицу по умолчанию: игра не падает, а журнал предупреждает
        // один раз — карту стоит дополнить. HashSet.Add вернёт false, если Id уже был (как insert().second в C++).
        if (!_lootMap!.HasEntry(enemyId) && _warnedUnmappedEnemies.Add(enemyId))
            GD.PushWarning($"{Name}: врага «{enemyId}» нет в карте добычи {_lootMap.Id}, у него таблица по умолчанию.");

        LootDrop drop = RollFor(enemyId);
        LastDrop = drop;

        ItemInstance? item = null;
        if (drop.ItemRarity is { } rarity)
        {
            ItemBaseSpec itemBase = LootRoller.PickBase(_database!.BaseSpecs(), HeroClass, OwnClassChance, _rng);
            item = ItemGenerator.Generate(itemBase, Tier, rarity, _database.AffixesFor(itemBase), _rng);
        }

        // Именной выбирается после обычного предмета этой смерти. Генератор один на заход, поэтому бросок шанса
        // именного (у таблицы с NamedChance > 0, сейчас у босса) и выбор именного сдвигают все следующие броски захода
        // относительно кода без именных: та же добыча при том же зерне — только до первой такой смерти.
        ItemInstance? named = null;
        if (drop.Named)
        {
            IReadOnlyList<NamedItemSpec> pool = _database!.NamedSpecs();
            if (pool.Count > 0)
                named = LootRoller.PickNamed(pool, _rng).Create(Tier);
            else if (!_warnedNoNamed)
            {
                _warnedNoNamed = true;
                GD.PushWarning($"{Name}: выпал именной предмет, а список именных в {_database.ResourcePath} пуст.");
            }
        }

        int generation = _generation;
        // Callable.From оборачивает лямбду в вызываемый объект Godot; CallDeferred ставит его в очередь конца кадра
        // (в C++ — лямбда с захватом [=] в очереди главного цикла).
        Callable.From(() =>
        {
            if (generation == _generation && IsInstanceValid(this))
                SpawnDrop(drop, item, named, position);
        }).CallDeferred();
    }

    // Бросок таблицы врага с полом редкости ступени и золото с множителем ступени. Без ступени — прежний бросок:
    // и добыча, и расход генератора те же, что до шага 11. Со ступенью 1 (пол «только обычный», золото ×1) тоже те же:
    // бросок пола делается, только если он может поднять редкость (ItemGenerator.RaiseToFloor).
    // Золото умножается после броска, по каждой смерти отдельно, с округлением половины вверх (TierSpec.ScaleGold):
    // выпавшее золото не меньше 1, а HUD, добыча захода и кошелёк профиля считают уже умноженные монеты.
    private LootDrop RollFor(string enemyId)
    {
        LootTableSpec table = _lootMap!.TableFor(enemyId);
        if (_tierLoot == null)
            return LootRoller.Roll(table, _rng);

        LootDrop drop = LootRoller.Roll(table, _tierLoot.LootRarityWeights, _rng);
        int gold = _tierLoot.ScaleGold(drop.Gold);
        return gold == drop.Gold
            ? drop
            : new LootDrop(gold, drop.HealthPotion, drop.ManaPotion, drop.Buff, drop.ItemRarity, drop.Named);
    }

    /// <summary>
    /// Опыт героя за убийство врага <paramref name="enemyId"/>: поле <see cref="LootTableDef.Experience"/> его таблицы
    /// по той же карте, что и добыча. Начисляет опыт сборщик (<c>Main</c>), контроллер профиля не знает.
    /// До <see cref="Setup"/> или с неверной картой — 0 и ошибка в журнале; отрицательное число в данных — 0.
    /// </summary>
    public int ExperienceFor(string enemyId)
    {
        if (!IsSetUp)
        {
            GD.PushError($"{Name}: ExperienceFor до Setup, опыт за врага {enemyId} не начислен.");
            return 0;
        }

        int experience = _lootMap!.TableDefFor(enemyId).Experience;
        if (experience >= 0)
            return experience;

        GD.PushError($"{Name}: отрицательный опыт {experience} в таблице врага «{enemyId}», начислено 0.");
        return 0;
    }

    /// <summary>Убирает с арены всё лежащее, в том числе добычу, которая ещё не появилась (отложена до конца кадра).</summary>
    public void ClearArena()
    {
        _generation++;
        foreach (Pickup pickup in _pickups)
        {
            if (IsInstanceValid(pickup))
                pickup.QueueFree();
        }
        _pickups.Clear();
    }

    /// <summary>
    /// Шаг 14, выход из комнаты: подбирает разом всё, что лежит на арене. Монеты и предметы уходят в добычу захода тем же
    /// путём, что при касании (<see cref="GoldChanged"/> на каждую монету, <see cref="ItemPicked"/> на каждый предмет);
    /// предмет, которому нет места в рюкзаке захода, пропадает с <see cref="BackpackFull"/>. Зелья и усиления пропадают
    /// без эффекта и без сигналов. Добыча, которая выпала в этом кадре и ещё не появилась (см. <see cref="DropFor"/>),
    /// не подбирается: она появится в конце кадра как обычно.
    /// <para>
    /// Можно звать из обработчика сигнала физики: объекты только убираются из списка и удаляются в конце кадра
    /// (<c>QueueFree</c>), как при обычном подборе. Повторный вызов в том же кадре ничего не находит и возвращает ноль.
    /// До <see cref="Setup"/>, при выключенной добыче и у мёртвого героя ничего не делает: мёртвый герой не подбирает.
    /// </para>
    /// </summary>
    /// <returns>X — сколько золота подобрано (сумма монет), Y — сколько предметов попало в рюкзак захода.</returns>
    public Vector2I CollectRemaining()
    {
        if (!IsSetUp || _heroHealth == null || !IsInstanceValid(_heroHealth) || _heroHealth.IsDead)
            return Vector2I.Zero;

        int gold = 0;
        int items = 0;
        // Копия списка: подбор убирает из него объекты.
        foreach (Pickup pickup in _pickups.ToArray())
        {
            // Удалённый или ждущий удаления (кончился срок) объект уже не лежит: его уберёт TreeExiting.
            if (!IsInstanceValid(pickup) || pickup.IsQueuedForDeletion())
                continue;

            switch (pickup.Kind)
            {
                case PickupKind.Coin:
                    gold += pickup.Gold;
                    PickCoin(pickup);
                    break;

                case PickupKind.Item:
                    if (PickItem(pickup))
                        items++;
                    else if (_pickups.Contains(pickup))
                        Take(pickup); // места нет: предмет пропадает, «рюкзак полон» уже отправлен
                    break;

                default:
                    // Зелья и усиления при выходе из комнаты пропадают без эффекта.
                    Take(pickup);
                    break;
            }
        }

        return new Vector2I(gold, items);
    }

    /// <summary>Снимает все действующие усиления: модификаторы уходят с характеристик героя, на каждое приходит <see cref="BuffEnded"/>.</summary>
    public void ClearBuffs()
    {
        foreach (BuffKind kind in _buffTimers.Clear())
            EndBuff(kind);
    }

    /// <summary>
    /// Забирает накопленное за заход (золото и предметы) и обнуляет его. Повторный вызов без нового подбора возвращает
    /// пустую добычу: ничего не переносится дважды. Подбирать после этого можно дальше (например, после победы),
    /// но предметов — не больше, чем осталось места в рюкзаке профиля.
    /// </summary>
    public RunLootTaken TakeRunLoot() => _runLoot.Take();

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписка на здоровье снята в _ExitTree, восстанавливаем.
        BindHealth();
    }

    public override void _ExitTree()
    {
        UnbindHealth();
    }

    public override void _PhysicsProcess(double delta)
    {
        // Время усилений идёт по кадрам физики: с --fixed-fps результат повторяется.
        foreach (BuffKind kind in _buffTimers.Tick((float)delta))
            EndBuff(kind);
    }

    // Список усилений — по виду. Строится один раз, при первом Setup: Setup может прийти и до _Ready.
    // Повтор вида — ошибка данных, второй пропускается.
    private void BuildBuffs()
    {
        if (_buffsBuilt)
            return;
        _buffsBuilt = true;

        foreach (BuffDef? def in _buffs)
        {
            if (def == null)
            {
                GD.PushError($"{Name}: пустой элемент в списке усилений.");
                continue;
            }

            if (!_buffDefs.TryAdd(def.Kind, def))
            {
                GD.PushError($"{Name}: усиление вида {def.Kind} задано дважды ({def.Id}), второе пропущено.");
                continue;
            }

            _buffSpecs[def.Kind] = def.ToSpec();
        }
    }

    // ---------- Раскладка ----------

    private void SpawnDrop(LootDrop drop, ItemInstance? item, ItemInstance? named, Vector3 center)
    {
        if (_pickupsRoot == null || !IsInstanceValid(_pickupsRoot) || !_pickupsRoot.IsInsideTree())
            return;

        // Список того, что положить: сцена и как её настроить. Action<Pickup> — указатель на функцию, как std::function.
        var spawns = new List<(PackedScene Scene, Action<Pickup> Configure)>();
        foreach (int coin in CoinSplit.Split(drop.Gold, Math.Max(1, _rules.MaxCoinsPerDrop)))
            spawns.Add((_coinScene, p =>
            {
                p.SetGold(coin);
                // К мёртвому герою монеты не летят (см. OnHeroDied).
                if (_heroHealth != null && IsInstanceValid(_heroHealth) && !_heroHealth.IsDead)
                    p.Attract(_target, _rules.CoinAttractRadius, _rules.CoinAttractSpeed);
            }));
        if (drop.HealthPotion)
            spawns.Add((_healthPotionScene, _ => { }));
        if (drop.ManaPotion)
            spawns.Add((_manaPotionScene, _ => { }));
        if (drop.Buff is { } buff)
            spawns.Add((_buffScene, p => p.SetBuff(buff, (int)buff - 1)));
        if (item != null)
            spawns.Add((_itemScene, p => p.SetItem(item, (int)item.Rarity - 1)));
        if (named != null)
            spawns.Add((_itemScene, p => p.SetItem(named, _namedItemVariant)));

        for (int i = 0; i < spawns.Count; i++)
        {
            Pickup pickup = spawns[i].Scene.Instantiate<Pickup>();
            spawns[i].Configure(pickup);
            pickup.SetLifetime(_rules.Lifetime);
            _pickupsRoot.AddChild(pickup);
            pickup.GlobalPosition = center + ScatterOffset(i, spawns.Count);

            // Объект подписан, пока лежит: он дочерний узел корня арены и шлёт Touched только себе подобным обработчиком.
            // Отписка не нужна: источник сигнала — сам объект, подписка уходит вместе с ним.
            pickup.Touched += OnPickupTouched;
            pickup.TreeExiting += () => _pickups.Remove(pickup);
            _pickups.Add(pickup);
        }
    }

    // Раскладка без случайности: один объект — в точке смерти, несколько — по кругу через равные углы.
    // Так добыча не накладывается, а порядок бросков генератора не зависит от числа объектов.
    private Vector3 ScatterOffset(int index, int count)
    {
        if (count <= 1)
            return Vector3.Zero;

        float angle = Mathf.Tau * index / count;
        return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * _rules.ScatterRadius;
    }

    // ---------- Подбор ----------

    private void OnPickupTouched(Pickup pickup)
    {
        TryPick(pickup);
    }

    // Применяет объект к герою. Подобран — объект убирается; отказ — остаётся лежать.
    private void TryPick(Pickup pickup)
    {
        if (!IsSetUp || !_pickups.Contains(pickup) || _heroHealth == null || !IsInstanceValid(_heroHealth))
            return;
        // Мёртвый герой ничего не подбирает: лежащее после поражения в профиль не попадает.
        if (_heroHealth.IsDead)
            return;

        switch (pickup.Kind)
        {
            case PickupKind.Coin:
                PickCoin(pickup);
                break;

            case PickupKind.HealthPotion:
                // ЧЕРНОВИК: при полном здоровье зелье не подбирается и лежит дальше.
                if (_heroHealth.Current >= _heroHealth.MaxHealth)
                    return;
                Take(pickup);
                _heroHealth.Heal(_rules.HealthPotionFraction * _heroHealth.MaxHealth);
                EmitSignalHealthPotionPicked(_rules.HealthPotionFraction);
                break;

            case PickupKind.ManaPotion:
                Take(pickup);
                EmitSignalManaPotionPicked(_rules.ManaPotionFraction);
                break;

            case PickupKind.Buff:
                Take(pickup);
                StartBuff(pickup.Buff);
                break;

            case PickupKind.Item:
                // ЧЕРНОВИК: места нет — предмет лежит дальше, HUD показывает «Рюкзак полон».
                PickItem(pickup);
                break;
        }
    }

    // Монета — в добычу захода: общий путь касания и CollectRemaining.
    private void PickCoin(Pickup pickup)
    {
        Take(pickup);
        _runLoot.AddGold(pickup.Gold);
        GoldCollected += pickup.Gold;
        EmitSignalGoldChanged(GoldCollected);
    }

    // Предмет — в рюкзак захода: общий путь касания и CollectRemaining. true — подобран и убран. Места нет — false,
    // BackpackFull, объект остаётся в списке (решает вызывающий). Предмет без ItemInstance — ошибка, убран, false.
    private bool PickItem(Pickup pickup)
    {
        if (pickup.Item == null)
        {
            GD.PushError($"{Name}: у предмета {pickup.Name} нет ItemInstance, убран.");
            Take(pickup);
            return false;
        }

        if (!_runLoot.TryAddItem(pickup.Item))
        {
            EmitSignalBackpackFull();
            return false;
        }

        Take(pickup);
        EmitSignalItemPicked(ItemName(pickup.Item), (int)pickup.Item.Rarity, pickup.Item.IsNamed, _database?.IconFor(pickup.Item));
        return true;
    }

    // Убирает объект из списка до применения: лечение шлёт HealthChanged, и повторная проверка зелий
    // (OnHeroHealthChanged) этот объект уже не увидит.
    private void Take(Pickup pickup)
    {
        _pickups.Remove(pickup);
        pickup.QueueFree();
    }

    // ---------- Усиления ----------

    private void StartBuff(BuffKind kind)
    {
        if (!_buffSpecs.TryGetValue(kind, out BuffSpec? spec) || _heroStats == null || !IsInstanceValid(_heroStats))
        {
            GD.PushError($"{Name}: нет усиления вида {kind} в списке _buffs, подбор без эффекта.");
            return;
        }

        // Повторный подбор того же вида только продлевает таймер: модификаторы не удваиваются.
        if (_buffTimers.Start(kind, spec.Duration))
        {
            StatBlock block = _heroStats.Block;
            // Источник модификаторов — ресурс усиления: по нему они снимаются разом (StatBlock.RemoveBySource).
            // Batch — один пересчёт и одно событие на характеристику вместо нескольких.
            block.Batch(() =>
            {
                foreach (Modifier modifier in spec.CreateModifiers(_buffDefs[kind]))
                    block.AddModifier(modifier);
            });
        }

        EmitSignalBuffStarted((int)kind, _buffTimers.Remaining(kind));
    }

    // Таймер уже снят (Tick или Clear): снимаем модификаторы и сообщаем.
    private void EndBuff(BuffKind kind)
    {
        if (_heroStats != null && IsInstanceValid(_heroStats) && _buffDefs.TryGetValue(kind, out BuffDef? def))
            _heroStats.Block.RemoveBySource(def);
        EmitSignalBuffEnded((int)kind);
    }

    // ---------- Здоровье героя ----------

    // Название предмета для интерфейса: у именного DisplayName именного, у обычного DisplayName базы, а если названия
    // нет — Id (сохранение ссылается на Id, название можно менять когда угодно).
    private string ItemName(ItemInstance item)
    {
        if (item.NamedId is { } namedId)
        {
            return _database != null && _database.TryGetNamedDef(namedId, out NamedItemDef? namedDef) && namedDef.DisplayName.Length > 0
                ? namedDef.DisplayName
                : namedId;
        }

        return _database != null && _database.TryGetBaseDef(item.Base.Id, out ItemBaseDef? def) && def.DisplayName.Length > 0
            ? def.DisplayName
            : item.Base.Id;
    }

    // Подписка на здоровье героя. Герой живёт рядом с контроллером, но не дочерний узел: отписка в UnbindHealth
    // (_ExitTree и новый Setup). Повторный вызов с тем же компонентом ничего не делает: второй Connect того же
    // обработчика Godot считает ошибкой.
    private void BindHealth()
    {
        if (_heroHealth == null || !IsInstanceValid(_heroHealth) || _boundHealth == _heroHealth || !IsInsideTree())
            return;

        UnbindHealth();
        _boundHealth = _heroHealth;
        _boundHealth.Died += OnHeroDied;
        _boundHealth.HealthChanged += OnHeroHealthChanged;
    }

    private void UnbindHealth()
    {
        if (_boundHealth != null && IsInstanceValid(_boundHealth))
        {
            _boundHealth.Died -= OnHeroDied;
            _boundHealth.HealthChanged -= OnHeroHealthChanged;
        }

        _boundHealth = null;
    }

    private void OnHeroDied()
    {
        // Смерть снимает все усиления. Монеты перестают лететь к мёртвому герою.
        ClearBuffs();
        foreach (Pickup pickup in _pickups)
            pickup.Attract(null, 0f, 0f);
    }

    private void OnHeroHealthChanged(float current, float max)
    {
        if (current <= 0f || current >= max)
            return;

        // Герой стоит на зелье, которое не подобралось при полном здоровье, и получил урон: подбираем без нового входа.
        // Копия списка: TryPick убирает из него объекты.
        foreach (Pickup pickup in _pickups.ToArray())
        {
            if (pickup.Kind == PickupKind.HealthPotion && IsInstanceValid(pickup) && pickup.IsTouched)
            {
                TryPick(pickup);
                break;
            }
        }
    }

    private bool ValidateSetup()
    {
        var errors = new List<string>();
        if (_rules == null)
            errors.Add("не заданы правила подбора (_rules)");
        if (_coinScene == null || _healthPotionScene == null || _manaPotionScene == null || _buffScene == null || _itemScene == null)
            errors.Add("не заданы сцены подбираемых объектов");
        if (_target == null || _heroHealth == null || _heroStats == null || _pickupsRoot == null)
            errors.Add("Setup: не задан герой или корень объектов");
        if (_database == null || _lootMap == null)
            errors.Add("Setup: не заданы база предметов или карта добычи");
        else if (_lootMap.Validate() is { Count: > 0 } mapErrors)
            errors.Add($"карта добычи {_lootMap.ResourcePath}: {string.Join("; ", mapErrors)}");
        foreach (BuffKind kind in Enum.GetValues<BuffKind>())
        {
            if (!_buffSpecs.ContainsKey(kind))
                errors.Add($"нет усиления вида {kind} в _buffs");
        }

        if (errors.Count == 0)
            return true;

        GD.PushError($"{Name}: добыча выключена: {string.Join("; ", errors)}.");
        return false;
    }
}
