using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Abilities;
using Game.Core.Progression;
using Game.Core.Talents;
using Game.Enemies;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Run;

/// <summary>
/// Оркестратор захода: ведёт волны уровня по порядку, считает оставшихся врагов,
/// объявляет перерыв, победу и поражение. Состоянием захода владеет он (до шага 9 автозагрузок нет).
/// </summary>
/// <remarks>
/// <para>
/// Сам заход не запускает. Владелец (сборка в app/) сначала подключает подписчиков (hud.SetupRun(run)),
/// затем вызывает StartRun(). Об интерфейсе контроллер не знает: интерфейс слушает его сигналы,
/// читает свойства и вызывает StartNextWave().
/// </para>
/// <para>
/// Общие правила контракта. Номера волн считаются с 1. Состояние и свойства обновляются до испускания
/// сигнала: обработчик видит уже новое состояние. Won и Lost конечные.
/// </para>
/// <para>
/// Победа — пройдена последняя волна списка Level.Waves. Особых волн нет: усиленный монстр волны 5
/// и босс волны 10 (шаг 7) — просто группы этих волн.
/// </para>
/// <para>
/// Врагов создаёт WaveSpawner: по расписанию групп (StartDelay, SpawnInterval), с подсветкой места
/// за SpawnWarningTime. Контроллер запускает его на старте волны, считает появившихся по EnemySpawned
/// и останавливает при поражении.
/// </para>
/// <para>
/// Способности (шаг 8). Если задан RunAbilitiesController (в run.tscn это дочерний узел Abilities), в перерыве
/// перед волной идёт очередь выборов: сначала выбор применяемой (номер волны в Level.ActiveChoiceBeforeWaves),
/// затем обычный выбор (перед волнами со 2-й, то есть после пройденной). Пустое предложение пропускается.
/// Выбор начинается сигналом AbilityChoiceRequested, игрок отвечает ChooseAbility(id), конец очереди —
/// AbilityChoicesFinished. Пока очередь не пуста, StartNextWave ничего не делает. Если перед волной 1 есть выбор,
/// StartRun открывает перерыв перед ней (IntermissionStarted(1, total)) вместо волны 1.
/// Игра на время выбора не на паузе: выбор идёт в перерыве, врагов нет. Без контроллера способностей
/// выборов нет и всё идёт как раньше. Ещё контроллер создаёт события боя захода (RunCombatEvents) и пересылает в них
/// Hero.ShotFired («при выстреле»), сигналы оружия и щита героя через HeroCombatRelay («при попадании оружием»,
/// «снаряд выпущен», «удар по площади поставлен», «при блоке») и смерть врага захода («при убийстве»).
/// В перерыве после пройденной волны герой восстанавливает Level.IntermissionHealFraction максимума здоровья (не перед волной 1).
/// </para>
/// <para>
/// Ступень сложности (шаг 11). Сборщик захода до StartRun вызывает SetupTier: номер ступени и множители здоровья и урона
/// врагов. Контроллер передаёт множители спаунеру, тот — каждому созданному врагу, в том числе призванному.
/// Без SetupTier заход идёт на ступени 1 с множителями 1. Откуда берутся числа (правила ступеней, выбор игрока),
/// контроллер не знает.
/// </para>
/// <para>
/// Уровень и точки появления (шаг 14). Корень захода Main до StartRun вызывает SetupLevel (уровень, выбранный в лагере)
/// и SetSpawnPoints (точки появления арены этого уровня). Без этих вызовов работают [Export]-поля сцены: так настроены
/// песочницы и тестовые сцены (run_sandbox.tscn и другие), где арена стоит в сцене прямо.
/// </para>
/// <para>
/// Бесконечный режим (шаг 14). Источник волн у захода один: список Level.Waves либо правила Level.Endless. У бесконечного
/// уровня IsEndless == true, TotalWaves == 0, волна N — комната на глубине N: состав, множители врагов и номер ступени
/// считает EndlessRules (Core) перед каждой волной, спаунер получает состав через StartEncounter. RunWon не приходит,
/// заход кончается только RunLost. Правила ступеней и зерно задаёт SetupEndless до StartRun. Сцены врагов из правил
/// контроллер держит у себя загруженными на весь заход.
/// </para>
/// <para>
/// Поток комнат (шаг 14). Если заходом правит RoomFlowController, он до StartRun зовёт SetupRoomFlow: тогда
/// WavesStartedByRoomFlow == true, внешний StartNextWave() ничего не делает (кнопки «Дальше» нет), а следующую волну
/// начинает поток вызовом StartRoomWave с точками появления новой комнаты.
/// </para>
/// <para>
/// Дерево талантов (DESIGN.md, 6.7). SetupTalents до StartRun создаёт очки захода Talents поверх постоянной раскладки
/// профиля; без вызова их нет. Опыт захода приходит через AddTalentExperience, тратить очки и выбирать стихию мага
/// можно только в перерыве после выбора способностей (CanSpendTalents) — методами TryBuyTalent и ChooseTalentBranch.
/// Эффекты берут ранги из AbilityContext.Talents: это тот же объект. Новый заход — новая сцена, временное сгорает само.
/// </para>
/// </remarks>
public partial class RunController : Node
{
    /// <summary>
    /// Началась волна wave из totalWaves. Следом сразу приходит EnemiesRemainingChanged(total, total).
    /// В обработчике уже State == WaveInProgress, CurrentWave == wave, EnemiesRemaining и EnemiesTotal новой волны.
    /// </summary>
    [Signal] public delegate void WaveStartedEventHandler(int wave, int totalWaves);

    /// <summary>
    /// Изменилось число оставшихся врагов текущей волны: на старте волны (remaining == total)
    /// и после каждой смерти врага. Приходит и после поражения: живые враги могут умирать дальше.
    /// </summary>
    [Signal] public delegate void EnemiesRemainingChangedEventHandler(int remaining, int total);

    /// <summary>
    /// Волна wave пройдена: убит последний её враг. Приходит после EnemiesRemainingChanged(0, total).
    /// В обработчике State уже Intermission или, если волна последняя, Won.
    /// Следом приходит IntermissionStarted или RunWon.
    /// </summary>
    [Signal] public delegate void WaveClearedEventHandler(int wave, int totalWaves);

    /// <summary>
    /// Начался перерыв перед волной nextWave. Перерыв длится, пока кто-то не вызовет StartNextWave().
    /// В обработчике State == Intermission, CurrentWave == nextWave - 1.
    /// Не рассчитывайте, что перед ним всегда был WaveCleared: StartRun открывает перерыв перед волной 1
    /// (IntermissionStarted(1, total), CurrentWave == 0) для выбора первой применяемой способности.
    /// Идёт ли в перерыве выбор, обработчик видит по IsChoosingAbility; сам выбор начнётся следом (AbilityChoiceRequested).
    /// </summary>
    [Signal] public delegate void IntermissionStartedEventHandler(int nextWave, int totalWaves);

    /// <summary>Заход выигран: пройдена последняя волна. Приходит после WaveCleared. State == Won.</summary>
    [Signal] public delegate void RunWonEventHandler();

    /// <summary>
    /// Заход проигран: герой погиб. State == Lost. Новые враги после этого не появляются, живые остаются.
    /// Дополнительная жизнь (DESIGN.md, раздел 4) смерть перехватывает: герой воскресает, Hero.Died не приходит,
    /// и заход идёт дальше. Сигнал приходит, только когда жизней не осталось.
    /// </summary>
    [Signal] public delegate void RunLostEventHandler();

    /// <summary>
    /// Начался выбор способности: kind — число AbilityChoiceKind (1 — применяемая, 2 — обычный). Варианты — CurrentChoice.
    /// Приходит после IntermissionStarted и после каждого ChooseAbility, если в очереди есть следующий выбор.
    /// </summary>
    [Signal] public delegate void AbilityChoiceRequestedEventHandler(int kind);

    /// <summary>
    /// Очередь выборов перерыва пуста: можно начинать следующую волну (StartNextWave). Приходит после последнего
    /// ChooseAbility перерыва. Если в перерыве выборов не было вовсе, не приходит: тогда IsChoosingAbility == false
    /// уже в обработчике IntermissionStarted.
    /// </summary>
    [Signal] public delegate void AbilityChoicesFinishedEventHandler();

    /// <summary>
    /// Умер враг захода: <paramref name="enemyId"/> — его EnemyDef.Id (пусто, если Def не задан), <paramref name="position"/> —
    /// его GlobalPosition в момент смерти. Приходит из обработки Enemy.Died, один раз на врага, до EnemiesRemainingChanged
    /// (и, если враг последний, до WaveCleared и RunWon). Приходит и после поражения. По нему выпадает добыча (шаг 9).
    /// О призванных врагах (призыв босса, шаг 7) не приходит: с них нет ни добычи, ни опыта.
    /// </summary>
    [Signal] public delegate void EnemyDiedEventHandler(string enemyId, Vector3 position);

    /// <summary>
    /// Шаг 7: враг волны появился и уже посчитан (в том числе призванный). Для интерфейса: по нему HUD узнаёт босса.
    /// Подписчик сам подписывается на нужные сигналы врага и сам от них отписывается.
    /// </summary>
    [Signal] public delegate void EnemySpawnedEventHandler(Enemy enemy);

    // Зависимости. В открытый контракт не входят: менеджер волн может их поменять.

    /// <summary>Уровень захода по умолчанию; SetupLevel до старта его заменяет.</summary>
    [Export] private LevelDef _level = null!;

    /// <summary>Цель врагов и источник поражения (Hero.Died).</summary>
    [Export] private Hero _hero = null!;

    /// <summary>Родитель созданных врагов.</summary>
    [Export] private Node3D _enemiesRoot = null!;

    /// <summary>
    /// Узел, чьи дочерние Node3D — точки появления врагов (в arena_01.tscn это SpawnPoints). Умолчание сцены;
    /// SetSpawnPoints до старта его заменяет.
    /// </summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>
    /// Менеджер волн. В run.tscn это дочерний узел WaveSpawner. Если не задан, контроллер создаёт его сам
    /// дочерним узлом с маркером по умолчанию: голый RunController в тестовой сцене тоже работает.
    /// </summary>
    [Export] private WaveSpawner _spawner = null!;

    /// <summary>Способности захода. Не задан — выборов способностей нет (голый контроллер в тестовых сценах).</summary>
    [Export] private RunAbilitiesController? _abilities;

    /// <summary>Зерно генератора предложений способностей; 0 — случайное.</summary>
    [Export] private int _abilitySeed;

    // List<T> — динамический массив, как std::vector в C++.
    private readonly List<Node3D> _alive = new();
    // Обёртка только для чтения над тем же списком, без копии: как отдать наружу const std::vector<Node3D*>&.
    // Вызывающий видит каждое изменение _alive, но сам ни добавить, ни убрать элемент не может.
    private readonly ReadOnlyCollection<Node3D> _aliveView;

    // События боя захода: создаются вместе с заходом и раздаются способностям через Setup.
    private readonly RunCombatEvents _combatEvents = new();

    // Пересылка сигналов оружия и щита героя в _combatEvents («при попадании оружием», «снаряд выпущен»,
    // «удар по площади поставлен», «при блоке»). Подключается вместе с подпиской на Hero.ShotFired.
    private readonly HeroCombatRelay _combatRelay = new();

    // Ресурс дерева талантов класса: эффекты его узлов создаёт контроллер способностей.
    private TalentTreeDef? _talentTree;

    // Очередь выборов текущего перерыва и варианты текущего выбора. Queue — очередь, как std::queue.
    private readonly Queue<AbilityChoiceKind> _pendingChoices = new();
    private IReadOnlyList<AbilityDef> _currentChoice = System.Array.Empty<AbilityDef>();

    // ---------- Бесконечный режим (шаг 14) ----------

    // Ступени сложности и зерно из SetupEndless; null — SetupEndless не звали.
    private DifficultyRules? _endlessDifficulty;
    private int _endlessSeed;
    // Правила по глубине и генератор состава комнат. Строятся, когда известны и уровень, и ступени.
    private EndlessRules? _endlessRules;
    private System.Random? _endlessRandom;
    // Сцены врагов правил по Id врага. Сильные ссылки на весь заход: сцена не выгружается между комнатами,
    // и спаунер не ловит «Handle is not initialized» на сцене, которую успели освободить.
    private readonly Dictionary<string, PackedScene> _endlessScenes = new();
    // Ошибки данных бесконечного режима, найденные при постройке правил; их показывает ValidateSetup.
    private readonly List<string> _endlessErrors = new();

    public RunController()
    {
        _aliveView = _alive.AsReadOnly();
    }

    /// <summary>Текущее состояние захода. NotStarted до StartRun.</summary>
    // Свойство с private set: снаружи только чтение (в C++ — открытый геттер и закрытое поле).
    public RunState State { get; private set; } = RunState.NotStarted;

    /// <summary>
    /// Номер волны, с 1. До старта 0; во время волны — номер идущей; в перерыве и после победы —
    /// номер последней пройденной; после поражения — номер волны, на которой погиб герой.
    /// </summary>
    public int CurrentWave { get; private set; }

    /// <summary>
    /// Сколько волн в уровне: Level.Waves.Count. До проверки данных 0, если уровень не задан.
    /// В бесконечном режиме (IsEndless) всегда 0: волнам нет конца.
    /// </summary>
    public int TotalWaves => _level == null || IsEndless ? 0 : _level.Waves.Count;

    /// <summary>
    /// Шаг 14: бесконечный режим — у уровня заданы правила Level.Endless. Волна N — комната на глубине N,
    /// победы нет, TotalWaves == 0.
    /// </summary>
    public bool IsEndless => _level?.Endless != null;

    /// <summary>
    /// Шаг 14: волну начинает поток комнат (SetupRoomFlow): внешний StartNextWave() ничего не делает, следующую волну
    /// начинает StartRoomWave. По нему HUD не показывает панель «Дальше».
    /// </summary>
    public bool WavesStartedByRoomFlow { get; private set; }

    /// <summary>
    /// Шаг 14: правила бесконечного режима по глубине (уровень предметов, ступень, комната босса). null — уровень
    /// не бесконечный, SetupEndless ещё не звали или данные не построились (ошибки покажет StartRun).
    /// </summary>
    public EndlessRules? EndlessRules => _endlessRules;

    /// <summary>
    /// Враги текущей волны, ещё не убитые, включая ещё не появившихся. В перерыве и после победы 0.
    /// </summary>
    public int EnemiesRemaining { get; private set; }

    /// <summary>Всего врагов в текущей волне (WaveDef.TotalEnemies()). До первой волны 0.</summary>
    public int EnemiesTotal { get; private set; }

    /// <summary>Уровень захода.</summary>
    public LevelDef Level => _level;

    /// <summary>
    /// Шаг 14: родитель созданных врагов (поле _enemiesRoot). Его детей — трупы и призванных прошлой комнаты — убирает
    /// поток комнат при смене комнаты. null — не задан (о нём сообщит StartRun).
    /// </summary>
    public Node3D? EnemiesRoot => _enemiesRoot;

    /// <summary>
    /// Ступень сложности захода, с 1. Задаёт SetupTier; по умолчанию 1. В бесконечном режиме — номер ступени
    /// глубины текущей волны (EndlessRules.TierNumberAt), меняется перед каждой волной.
    /// </summary>
    public int Tier { get; private set; } = 1;

    /// <summary>
    /// Множитель здоровья врагов ступени. Задаёт SetupTier; по умолчанию 1. В бесконечном режиме меняется перед
    /// каждой волной: множитель глубины из EndlessRules.
    /// </summary>
    public float EnemyHealthMultiplier { get; private set; } = 1f;

    /// <summary>Множитель урона врагов ступени. Задаёт SetupTier; по умолчанию 1. В бесконечном режиме — как здоровье.</summary>
    public float EnemyDamageMultiplier { get; private set; } = 1f;

    /// <summary>
    /// Враги текущей волны, которые уже появились и ещё не прислали Enemy.Died. Нужны интерфейсу для стрелок.
    /// Враг уходит из списка в том же вызове, где пришёл его Died (до анимации смерти и до QueueFree),
    /// поэтому удалённых узлов в списке не бывает. Тех, кто ещё не появился (место только подсвечено), в списке нет.
    /// Читать можно каждый кадр в _Process; ссылки на элементы между кадрами не хранить.
    /// Тип элементов Node3D: интерфейсу нужна только позиция.
    /// </summary>
    public IReadOnlyList<Node3D> AliveEnemies => _aliveView;

    /// <summary>Способности захода; null — в этом заходе их нет.</summary>
    public RunAbilitiesController? Abilities => _abilities;

    /// <summary>
    /// Дерево талантов захода: постоянные ранги, временные очки и ранги. null — SetupTalents не звали или у класса нет
    /// дерева. Интерфейс его только читает: тратит очки через TryBuyTalent и ChooseTalentBranch.
    /// </summary>
    public RunTalents? Talents { get; private set; }

    /// <summary>
    /// Можно ли сейчас тратить очки талантов: перерыв, выбор способностей закончен, герой не ушёл в дверь
    /// (поток комнат на время перехода зовёт <see cref="SetTalentSpendingBlocked"/>).
    /// </summary>
    public bool CanSpendTalents =>
        Talents != null && State == RunState.Intermission && !IsChoosingAbility && !_talentSpendingBlocked;

    private bool _talentSpendingBlocked;

    /// <summary>
    /// Запрет тратить очки талантов на время перехода между комнатами: состояние захода при этом остаётся перерывом.
    /// Зовёт поток комнат в начале и в конце перехода.
    /// </summary>
    public void SetTalentSpendingBlocked(bool blocked) => _talentSpendingBlocked = blocked;

    /// <summary>События боя захода («при выстреле», «при убийстве»). Живут столько же, сколько контроллер.</summary>
    public RunCombatEvents CombatEvents => _combatEvents;

    /// <summary>Идёт выбор способности: есть варианты, ждём ChooseAbility.</summary>
    public bool IsChoosingAbility => _currentChoice.Count > 0;

    /// <summary>Какой выбор идёт сейчас; None — никакой.</summary>
    public AbilityChoiceKind ChoiceKind { get; private set; } = AbilityChoiceKind.None;

    /// <summary>Варианты текущего выбора (до трёх), в порядке показа. Пусто — выбора нет.</summary>
    public IReadOnlyList<AbilityDef> CurrentChoiceList => _currentChoice;

    /// <summary>То же, что CurrentChoiceList, массивом движка: для GDScript (IReadOnlyList оттуда не виден). Копия.</summary>
    public Godot.Collections.Array<AbilityDef> CurrentChoice => new(_currentChoice);

    // Подписки на чужие узлы — в _EnterTree, отписки — в _ExitTree: если контроллер вынуть из дерева
    // и вернуть, подписки восстановятся (в C++ — пара «подключить в конструкторе, отключить в деструкторе»,
    // только привязанная ко входу в дерево, а не к жизни объекта).
    public override void _EnterTree()
    {
        if (_spawner == null)
        {
            // Добавлять детей себе в собственном _EnterTree можно: занят только родитель контроллера.
            _spawner = new WaveSpawner { Name = "WaveSpawner" };
            AddChild(_spawner);
        }

        _spawner.EnemySpawned += OnEnemySpawned;
        _spawner.SummonsSettled += TryCompleteWave;

        // Герой не дочерний узел: он может уйти из дерева раньше контроллера или позже.
        // Пустое поле не роняет игру здесь: о нём сообщит проверка в StartRun.
        if (_hero != null)
        {
            _hero.Died += OnHeroDied;
            _hero.ShotFired += OnHeroShotFired;
            _combatRelay.Connect(_hero, _combatEvents);
        }
    }

    public override void _ExitTree()
    {
        if (_spawner != null && IsInstanceValid(_spawner))
        {
            _spawner.EnemySpawned -= OnEnemySpawned;
            _spawner.SummonsSettled -= TryCompleteWave;
        }

        if (_hero != null && IsInstanceValid(_hero))
        {
            _hero.Died -= OnHeroDied;
            _hero.ShotFired -= OnHeroShotFired;
        }
        _combatRelay.Disconnect();
    }

    /// <summary>
    /// Задаёт ступень сложности захода: номер (для интерфейса) и множители врагов. Звать до StartRun: потом ступень
    /// не меняется, вызов пишет ошибку и ничего не делает. Ступень меньше 1 или множитель не больше нуля (или
    /// бесконечный) — тоже ошибка, остаётся прежняя ступень.
    /// </summary>
    public void SetupTier(int tier, float enemyHealthMultiplier, float enemyDamageMultiplier)
    {
        if (State != RunState.NotStarted)
        {
            GD.PushError($"{Name}: SetupTier({tier}) после начала захода, ступень не изменена.");
            return;
        }

        if (tier < 1 || !IsValidMultiplier(enemyHealthMultiplier) || !IsValidMultiplier(enemyDamageMultiplier))
        {
            GD.PushError($"{Name}: неверная ступень {tier} (множители {enemyHealthMultiplier}, {enemyDamageMultiplier}), "
                + $"остаётся ступень {Tier}.");
            return;
        }

        Tier = tier;
        EnemyHealthMultiplier = enemyHealthMultiplier;
        EnemyDamageMultiplier = enemyDamageMultiplier;
    }

    /// <summary>
    /// Начинает очки талантов захода поверх постоянной раскладки класса; null — у класса дерева нет.
    /// <paramref name="tree"/> — ресурс того же дерева: по нему узлы получают эффекты в бою. Звать до StartRun
    /// и до подключения HUD: после старта вызов пишет ошибку и ничего не делает.
    /// </summary>
    public void SetupTalents(TalentLoadout? permanent, TalentTreeDef? tree)
    {
        if (State != RunState.NotStarted)
        {
            GD.PushError($"{Name}: SetupTalents после начала захода, таланты не изменены.");
            return;
        }

        Talents = permanent == null ? null : new RunTalents(permanent);
        _talentTree = tree;
    }

    /// <summary>
    /// Опыт захода в очки талантов: <paramref name="experience"/> — до множителя ступени. После исхода захода ничего
    /// не делает: враги ещё могут умирать, но тратить очки уже негде.
    /// </summary>
    public void AddTalentExperience(int experience)
    {
        if (State is RunState.WaveInProgress or RunState.Intermission)
            Talents?.AddExperience(experience);
    }

    /// <summary>
    /// Покупает ранг узла за временное очко. false — отказ, ничего не изменилось: правила узла (причину даёт
    /// Talents.CheckBuy) или сейчас не время (CanSpendTalents). Вызывает презентер панели талантов.
    /// </summary>
    public bool TryBuyTalent(string nodeId) =>
        CanSpendTalents && Talents!.TryBuy(nodeId) == TalentRefusal.None;

    /// <summary>
    /// Первый выбор стихии мага в заходе, он остаётся и после захода. false — уже выбрана (сменить можно только в лагере)
    /// или сейчас не время (CanSpendTalents).
    /// </summary>
    public bool ChooseTalentBranch(string branchId) => CanSpendTalents && Talents!.TryChooseBranch(branchId);

    /// <summary>
    /// Задаёт уровень захода вместо уровня из сцены (поле _level). Звать до StartRun: после старта уровень не меняется,
    /// вызов пишет ошибку и ничего не делает. Данные уровня проверяет StartRun.
    /// </summary>
    public void SetupLevel(LevelDef level)
    {
        if (State != RunState.NotStarted)
        {
            GD.PushError($"{Name}: SetupLevel({level?.Id}) после начала захода, уровень не изменён.");
            return;
        }

        _level = level;
        BuildEndless();
    }

    /// <summary>
    /// Шаг 14: правила ступеней и зерно бесконечного режима. Звать до StartRun: после старта вызов пишет ошибку
    /// и ничего не делает. Нужен, только если уровень бесконечный (Level.Endless); без него такой заход не начнётся.
    /// Зерно 0 — случайное. Из этого генератора берётся состав комнат; выбор комнат и дверей — у потока комнат.
    /// </summary>
    public void SetupEndless(DifficultyRules difficulty, int seed)
    {
        if (State != RunState.NotStarted)
        {
            GD.PushError($"{Name}: SetupEndless после начала захода, правила не изменены.");
            return;
        }

        _endlessDifficulty = difficulty;
        _endlessSeed = seed;
        BuildEndless();
    }

    /// <summary>
    /// То же, что SetupEndless, но ступени — ресурсом (DifficultyRulesDef): путь для сценариев GDScript, которым
    /// тип Core DifficultyRules не виден. Своё имя, а не перегрузка: из GDScript перегрузки не видны.
    /// </summary>
    public void SetupEndlessFromData(DifficultyRulesDef difficulty, int seed)
    {
        SetupEndless(difficulty.ToSpec(), seed);
    }

    /// <summary>
    /// Шаг 14: волну начинает поток комнат (WavesStartedByRoomFlow). Звать до StartRun: после старта вызов пишет ошибку
    /// и ничего не делает. Зовёт сам RoomFlowController в своём Setup.
    /// </summary>
    public void SetupRoomFlow()
    {
        if (State != RunState.NotStarted)
        {
            GD.PushError($"{Name}: SetupRoomFlow после начала захода, признак не изменён.");
            return;
        }

        WavesStartedByRoomFlow = true;
    }

    /// <summary>
    /// Шаг 14: следующая волна от потока комнат — в новой комнате с точками появления <paramref name="spawnPoints"/>
    /// (дочерние Node3D). Работает только при WavesStartedByRoomFlow, в перерыве и после выбора способностей, как
    /// StartNextWave; иначе возвращает false и ничего не делает. Узел без точек — ошибка в журнал и false.
    /// </summary>
    public bool StartRoomWave(Node3D spawnPoints)
    {
        if (!WavesStartedByRoomFlow || State != RunState.Intermission || IsChoosingAbility)
            return false;

        if (spawnPoints == null || !IsInstanceValid(spawnPoints) || !HasSpawnPoint(spawnPoints))
        {
            GD.PushError($"{Name}: StartRoomWave без точек появления, волна не начата.");
            return false;
        }

        _spawnPoints = spawnPoints;
        _spawner.Setup(_hero, _enemiesRoot, _spawnPoints);
        BeginWave(CurrentWave + 1);
        return true;
    }

    // Правила по глубине и сцены врагов. Строятся, когда известны и уровень, и ступени; при смене уровня или ступеней —
    // заново. Ошибки данных копятся в _endlessErrors, их выводит ValidateSetup.
    private void BuildEndless()
    {
        _endlessRules = null;
        _endlessRandom = null;
        _endlessScenes.Clear();
        _endlessErrors.Clear();
        if (_level?.Endless is not { } def || _endlessDifficulty == null)
            return;

        // ToSpec читает Id врагов из сцен (копия каждой сцены создаётся и сразу удаляется).
        EndlessRulesSpec spec = def.ToSpec();
        var rules = new EndlessRules(spec, _endlessDifficulty);
        foreach (string error in rules.Validate())
            _endlessErrors.Add($"{def.Id}: {error}");

        for (int i = 0; i < def.Enemies.Count; i++)
        {
            EndlessEnemyDef? enemy = def.Enemies[i];
            string id = spec.Enemies[i].EnemyId;
            if (enemy?.EnemyScene == null)
                _endlessErrors.Add($"{def.Id}: у врага {i} не задана сцена (EnemyScene)");
            else if (id.Length == 0)
                _endlessErrors.Add($"{def.Id}: корень сцены {enemy.EnemyScene.ResourcePath} не Enemy или у него не задан EnemyDef");
            else
                _endlessScenes[id] = enemy.EnemyScene;
        }

        if (_endlessErrors.Count > 0)
            return;

        _endlessRules = rules;
        _endlessRandom = new System.Random(_endlessSeed != 0 ? _endlessSeed : System.Random.Shared.Next(1, int.MaxValue));
    }

    /// <summary>
    /// Задаёт узел точек появления врагов (его дочерние Node3D) вместо узла из сцены (поле _spawnPoints): так Main
    /// передаёт точки арены, которую сам поставил. Звать до StartRun: после старта вызов пишет ошибку и ничего не делает.
    /// Есть ли у узла точки, проверяет StartRun.
    /// </summary>
    public void SetSpawnPoints(Node3D spawnPoints)
    {
        if (State != RunState.NotStarted)
        {
            GD.PushError($"{Name}: SetSpawnPoints({spawnPoints?.Name}) после начала захода, точки появления не изменены.");
            return;
        }

        _spawnPoints = spawnPoints;
    }

    /// <summary>
    /// Начинает заход: из NotStarted сразу волна 1 (WaveInProgress, CurrentWave == 1), сигналы
    /// WaveStarted(1, total) и EnemiesRemainingChanged(n, n). В любом другом состоянии ничего не делает.
    /// Подписчиков подключать до вызова. Перед стартом проверяет данные уровня и узлы; при ошибке
    /// пишет её в журнал (GD.PushError), и заход не начинается (State остаётся NotStarted).
    /// Если перед волной 1 есть выбор способности, вместо волны открывает перерыв перед ней: State == Intermission,
    /// CurrentWave == 0, сигналы IntermissionStarted(1, total) и AbilityChoiceRequested.
    /// </summary>
    public void StartRun()
    {
        if (State != RunState.NotStarted)
            return;

        if (!ValidateSetup())
            return;

        _spawner.Setup(_hero, _enemiesRoot, _spawnPoints);
        _spawner.MaxAliveSummoned = _level.MaxAliveSummoned;
        _spawner.SetDifficulty(EnemyHealthMultiplier, EnemyDamageMultiplier);
        // Способности до первого сигнала: перерыв перед волной 1 уже строит предложение.
        _abilities?.Setup(_hero, _combatEvents, _abilitySeed != 0 ? new System.Random(_abilitySeed) : new System.Random(), Talents, _talentTree);

        if (QueueChoices(1))
        {
            State = RunState.Intermission;
            CurrentWave = 0;
            EmitSignalIntermissionStarted(1, TotalWaves);
            RequestChoiceIfStill(0);
            return;
        }

        BeginWave(1);
    }

    /// <summary>
    /// Ответ на выбор способности: берёт вариант id текущего выбора (эффект применяется сразу) и переходит
    /// к следующему выбору очереди (AbilityChoiceRequested) или заканчивает очередь (AbilityChoicesFinished).
    /// Возвращает false и ничего не меняет вне перерыва, без выбора или если id нет среди вариантов.
    /// Вызывает презентер экрана выбора.
    /// </summary>
    public bool ChooseAbility(string id)
    {
        if (State != RunState.Intermission || !IsChoosingAbility || _abilities == null)
        {
            GD.PushWarning($"{Name}: ChooseAbility({id}) вне выбора способности, пропущено.");
            return false;
        }

        bool offered = false;
        foreach (AbilityDef def in _currentChoice)
            offered |= def.Id == id;
        if (!offered || !_abilities.Take(id))
        {
            GD.PushWarning($"{Name}: способности {id} нет среди вариантов текущего выбора, пропущено.");
            return false;
        }

        int wave = CurrentWave;
        if (AdvanceChoice())
            RequestChoiceIfStill(wave);
        else if (State == RunState.Intermission && CurrentWave == wave)
            EmitSignalAbilityChoicesFinished();
        return true;
    }

    /// <summary>
    /// Начинает следующую волну: из Intermission волна CurrentWave + 1. В любом другом состоянии
    /// ничего не делает, поэтому двойное нажатие «дальше» безопасно. Вызывает презентер интерфейса
    /// по кнопке «дальше». Пока идёт выбор способности (IsChoosingAbility), тоже ничего не делает.
    /// </summary>
    public void StartNextWave()
    {
        // Пока идёт выбор способности, волну не начинаем: «дальше» только после выбора.
        // Шаг 14: при потоке комнат волну начинает он (StartRoomWave), внешний вызов ничего не делает.
        if (State != RunState.Intermission || IsChoosingAbility || WavesStartedByRoomFlow)
            return;

        BeginWave(CurrentWave + 1);
    }

    private void BeginWave(int wave)
    {
        // Шаг 14: волна бесконечного режима — состав комнаты на глубине wave. Множители и ступень глубины ставятся
        // до сигналов: обработчик WaveStarted уже видит числа новой комнаты.
        WaveDef? waveDef = null;
        EncounterSpec? encounter = null;
        if (IsEndless)
        {
            encounter = _endlessRules!.EncounterAt(wave, _endlessRandom!);
            Tier = _endlessRules.TierNumberAt(wave);
            EnemyHealthMultiplier = encounter.HealthMultiplier;
            EnemyDamageMultiplier = encounter.DamageMultiplier;
            _spawner.SetDifficulty(EnemyHealthMultiplier, EnemyDamageMultiplier);
        }
        else
        {
            waveDef = _level.Waves[wave - 1];
        }

        State = RunState.WaveInProgress;
        CurrentWave = wave;
        EnemiesTotal = waveDef?.TotalEnemies() ?? CountEnemies(encounter!);
        EnemiesRemaining = EnemiesTotal;
        _alive.Clear();

        EmitSignalWaveStarted(wave, TotalWaves);
        // Обработчик мог изменить заход (например, герой погиб): тогда устаревший сигнал не шлём.
        if (State != RunState.WaveInProgress || CurrentWave != wave)
            return;

        EmitSignalEnemiesRemainingChanged(EnemiesRemaining, EnemiesTotal);

        // Волна без врагов пройдена сразу. Рекурсии нет: дальше только перерыв или победа,
        // следующая волна начнётся, лишь когда кто-то вызовет StartNextWave.
        if (EnemiesRemaining == 0)
        {
            if (State == RunState.WaveInProgress && CurrentWave == wave)
                CompleteWave();
            return;
        }

        // Враги появятся позже, в кадрах физики: спаунер только строит расписание.
        if (State == RunState.WaveInProgress && CurrentWave == wave)
        {
            if (encounter != null)
                _spawner.StartEncounter(encounter, _endlessScenes, _level.SpawnWarningTime);
            else
                _spawner.StartWave(waveDef!, _level.SpawnWarningTime);
        }
    }

    private static int CountEnemies(EncounterSpec encounter)
    {
        int total = 0;
        foreach (EncounterGroup group in encounter.Groups)
            total += group.Count;
        return total;
    }

    private void CompleteWave()
    {
        int wave = CurrentWave;
        // Шаг 14: у бесконечного режима последней волны нет.
        bool last = !IsEndless && wave >= TotalWaves;
        State = last ? RunState.Won : RunState.Intermission;

        EmitSignalWaveCleared(wave, TotalWaves);

        if (last)
        {
            if (State == RunState.Won)
            {
                // Заход окончен: способности по Q/E больше не применяются.
                if (_abilities != null)
                    _abilities.Enabled = false;
                EmitSignalRunWon();
            }
            return;
        }

        // Если обработчик WaveCleared уже начал следующую волну, перерыв устарел.
        if (State == RunState.Intermission && CurrentWave == wave)
        {
            // Шаг 8: восстановление между волнами — до сигнала, обработчик IntermissionStarted видит уже вылеченного героя.
            HealForIntermission();
            // Очередь выборов строится до сигнала: обработчик IntermissionStarted уже видит IsChoosingAbility.
            QueueChoices(wave + 1);
            EmitSignalIntermissionStarted(wave + 1, TotalWaves);
            RequestChoiceIfStill(wave);
        }
    }

    // ---------- Выбор способностей в перерыве ----------

    // Строит очередь выборов перерыва перед волной nextWave и открывает первый непустой.
    // Возвращает, идёт ли выбор. Без способностей очередь пуста.
    private bool QueueChoices(int nextWave)
    {
        ClearChoices();
        if (_abilities == null || !_abilities.IsSetUp)
            return false;

        // Применяемая раньше обычного выбора: усиления новой применяемой могут выпасть в этом же перерыве.
        if (_level.ActiveChoiceBeforeWaves.Contains(nextWave))
            _pendingChoices.Enqueue(AbilityChoiceKind.Active);
        // Обычный выбор — после пройденной волны, перед волной 1 его нет.
        if (nextWave > 1)
            _pendingChoices.Enqueue(AbilityChoiceKind.Regular);

        return AdvanceChoice();
    }

    // Снимает выборы из очереди, пока не найдётся непустое предложение. Предложение строится только сейчас,
    // а не при постройке очереди: после взятия применяемой обычный выбор уже видит её усиления.
    private bool AdvanceChoice()
    {
        while (_pendingChoices.Count > 0)
        {
            AbilityChoiceKind kind = _pendingChoices.Dequeue();
            IReadOnlyList<AbilityDef> offer = kind == AbilityChoiceKind.Active
                ? _abilities!.RollActiveOffer()
                : _abilities!.RollRegularOffer();
            if (offer.Count > 0)
            {
                _currentChoice = offer;
                ChoiceKind = kind;
                return true;
            }
        }

        _currentChoice = System.Array.Empty<AbilityDef>();
        ChoiceKind = AbilityChoiceKind.None;
        return false;
    }

    private void ClearChoices()
    {
        _pendingChoices.Clear();
        _currentChoice = System.Array.Empty<AbilityDef>();
        ChoiceKind = AbilityChoiceKind.None;
    }

    // Сигнал выбора, если перерыв всё ещё тот же: обработчик предыдущего сигнала мог изменить заход.
    private void RequestChoiceIfStill(int wave)
    {
        if (State == RunState.Intermission && CurrentWave == wave && IsChoosingAbility)
            EmitSignalAbilityChoiceRequested((int)ChoiceKind);
    }

    // Выстрел героя — в события боя захода, оттуда его слушают способности («при выстреле»).
    private void OnHeroShotFired(Weapon weapon, Projectile projectile)
    {
        _combatEvents.RaiseShotFired(weapon, projectile);
    }

    private void OnEnemySpawned(Enemy enemy)
    {
        // Спаунер работает только во время волны: StartWave зовётся из BeginWave, Stop — при поражении.
        // Если враг всё же пришёл вне волны, он не входит ни в один счётчик: убираем его, чтобы не висел на арене.
        if (State != RunState.WaveInProgress)
        {
            GD.PushWarning($"{Name}: враг {enemy.Name} появился в состоянии {State}, удалён.");
            enemy.QueueFree();
            return;
        }

        // Шаг 7: призванный (призыв босса) входит в волну сверх расписания: волна не кончится, пока он жив.
        bool summoned = _spawner.IsSummoned(enemy);
        if (summoned)
        {
            EnemiesTotal++;
            EnemiesRemaining++;
        }

        // Лямбда захватывает врага (в C++ — [enemy, summoned]). Отписка не нужна: источник сигнала — сам враг,
        // подписка удаляется вместе с ним, а Died приходит один раз, до удаления.
        enemy.Died += () => OnEnemyDied(enemy, summoned);
        _alive.Add(enemy);

        if (summoned)
            EmitSignalEnemiesRemainingChanged(EnemiesRemaining, EnemiesTotal);
        EmitSignalEnemySpawned(enemy);
    }

    private void OnEnemyDied(Node3D enemy, bool summoned)
    {
        // Удаляем сразу, до анимации смерти: в AliveEnemies не бывает умирающих и удалённых узлов.
        // Remove вернёт false для чужого или повторного вызова — такой счётчики не трогает.
        if (!_alive.Remove(enemy))
            return;

        // Шаг 9: сообщаем о смерти с Id и местом — по ним выпадает добыча. Враг ещё в дереве: Died приходит до удаления.
        // «enemy is Enemy e» — проверка типа с приведением, как dynamic_cast с проверкой на nullptr в C++.
        string enemyId = enemy is Enemy e && e.Def != null ? e.Def.Id : "";
        // Шаг 7: о призванных EnemyDied не шлём — с них нет ни добычи, ни опыта.
        if (!summoned)
            EmitSignalEnemyDied(enemyId, enemy.GlobalPosition);
        // Шаг 8: то же — в события боя захода («при убийстве»), их слушают способности. Призванный — тоже
        // убийство: способности «при убийстве» срабатывают и на нём.
        _combatEvents.RaiseEnemyKilled(enemyId, enemy.GlobalPosition);

        int wave = CurrentWave;
        EnemiesRemaining--;
        EmitSignalEnemiesRemainingChanged(EnemiesRemaining, EnemiesTotal);

        // Обработчик сигнала мог сменить волну: тогда смерть относится к прошлой и ничего не завершает.
        if (CurrentWave == wave)
            TryCompleteWave();
    }

    // Волна кончается, когда все её враги убиты и нет заказанных, но ещё не появившихся призванных (шаг 7).
    // После поражения счётчик ещё уменьшается, но переходов из Lost нет.
    private void TryCompleteWave()
    {
        if (EnemiesRemaining == 0 && _spawner.PendingSummons == 0 && State == RunState.WaveInProgress)
            CompleteWave();
    }

    // Шаг 8: доля максимума здоровья героя в перерыве после пройденной волны. Heal сам не лечит мёртвого и выше максимума.
    private void HealForIntermission()
    {
        if (_level.IntermissionHealFraction > 0f)
            _hero.Health.Heal(_level.IntermissionHealFraction * _hero.Health.MaxHealth);
    }

    private void OnHeroDied()
    {
        if (State is not (RunState.WaveInProgress or RunState.Intermission))
            return;

        State = RunState.Lost;
        // До сигнала: обработчик RunLost уже видит арену без маркеров, и новые враги больше не появятся.
        // Живые остаются, EnemiesRemaining не меняется.
        _spawner.Stop();
        // Незаконченный выбор способности больше не нужен, способности по Q/E не применяются.
        ClearChoices();
        if (_abilities != null)
            _abilities.Enabled = false;
        EmitSignalRunLost();
    }

    private static bool IsValidMultiplier(float value) => value > 0f && float.IsFinite(value);

    private static bool HasSpawnPoint(Node3D spawnPoints)
    {
        foreach (Node child in spawnPoints.GetChildren())
        {
            if (child is Node3D)
                return true;
        }
        return false;
    }

    // Проверка данных и узлов до старта: ошибка в .tres видна сразу, а не на волне 7.
    private bool ValidateSetup()
    {
        var errors = new List<string>();

        if (_hero == null)
            errors.Add("не задан герой (_hero)");
        if (_enemiesRoot == null)
            errors.Add("не задан родитель врагов (_enemiesRoot)");
        if (_spawnPoints == null)
            errors.Add("не задан узел точек появления (_spawnPoints)");
        else if (!HasSpawnPoint(_spawnPoints))
            errors.Add($"у {_spawnPoints.Name} нет дочерних точек появления");

        // Спаунер голого контроллера создаётся в _EnterTree, а враги появляются в кадрах физики:
        // до добавления в дерево заход начинать нельзя.
        if (!IsInsideTree())
            errors.Add("контроллер не в дереве сцены: StartRun вызывается после добавления в дерево");
        if (_spawner == null)
        {
            errors.Add("нет спаунера (_spawner)");
        }
        else
        {
            string? markerError = _spawner.CheckMarkerScene();
            if (markerError != null)
                errors.Add(markerError);
        }

        if (_level == null)
        {
            errors.Add("не задан уровень (_level)");
        }
        else if (IsEndless)
        {
            // Шаг 14: один источник волн. Правила проверены при постройке (BuildEndless).
            if (_level.Waves.Count > 0)
                errors.Add($"у уровня {_level.Id} два источника волн: список Waves и правила Endless");
            if (_endlessDifficulty == null)
                errors.Add($"уровень {_level.Id} бесконечный, а SetupEndless (ступени и зерно) не вызван");
            errors.AddRange(_endlessErrors);
        }
        else if (_level.Waves.Count == 0)
        {
            errors.Add($"в уровне {_level.Id} нет волн");
        }
        else
        {
            // Каждую сцену врага проверяем один раз: создаём копию, смотрим тип корня и сразу удаляем.
            // HashSet — как std::unordered_set.
            var checkedScenes = new HashSet<PackedScene>();

            for (int w = 0; w < _level.Waves.Count; w++)
            {
                WaveDef? wave = _level.Waves[w];
                if (wave == null)
                {
                    errors.Add($"уровень {_level.Id}: волна {w + 1} не задана");
                    continue;
                }

                for (int g = 0; g < wave.Groups.Count; g++)
                {
                    WaveGroupDef? group = wave.Groups[g];
                    if (group == null)
                        continue;

                    string where = $"волна {w + 1} ({wave.Id}), группа {g + 1}";
                    if (group.Count < 0)
                        errors.Add($"{where}: Count = {group.Count}, должно быть не меньше 0");
                    if (group.StartDelay < 0f)
                        errors.Add($"{where}: StartDelay = {group.StartDelay}, должно быть не меньше 0");
                    if (group.SpawnInterval < 0f)
                        errors.Add($"{where}: SpawnInterval = {group.SpawnInterval}, должно быть не меньше 0");

                    if (group.EnemyScene == null)
                    {
                        errors.Add($"{where}: не задана сцена врага (EnemyScene)");
                    }
                    else if (checkedScenes.Add(group.EnemyScene))
                    {
                        Node root = group.EnemyScene.Instantiate();
                        if (root is not Enemy enemy)
                            errors.Add($"{where}: корень сцены {group.EnemyScene.ResourcePath} не Enemy");
                        // Без EnemyDef враг стоит на месте и не шлёт Died: волна не закончилась бы никогда.
                        // Def заполнен уже после Instantiate, до добавления в дерево.
                        else if (enemy.Def == null)
                            errors.Add($"{where}: у сцены {group.EnemyScene.ResourcePath} не задан EnemyDef (_def)");
                        // Копия ни разу не была в дереве: удаляем сразу, без очереди QueueFree (в C++ — delete).
                        root.Free();
                    }
                }
            }
        }

        if (_level != null && _level.SpawnWarningTime < 0f)
            errors.Add($"уровень {_level.Id}: SpawnWarningTime = {_level.SpawnWarningTime}, должно быть не меньше 0");
        if (_level != null && !(_level.IntermissionHealFraction >= 0f))
            errors.Add($"уровень {_level.Id}: IntermissionHealFraction = {_level.IntermissionHealFraction}, должно быть не меньше 0");

        if (errors.Count == 0)
            return true;

        GD.PushError($"{Name}: заход не начат. " + string.Join("; ", errors) + ".");
        return false;
    }
}
