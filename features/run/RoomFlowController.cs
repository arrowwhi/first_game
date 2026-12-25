using System.Collections.Generic;
using Game.Arenas;
using Game.Core.Rooms;
using Game.Player;
using Game.Weapons;
using Godot;

namespace Game.Run;

/// <summary>
/// Поток комнат (PLAN.md, шаг 14): ставит комнаты под узел Stage, открывает выходы после зачистки и выбора
/// способности, по входу героя в открытую дверь меняет комнату и начинает следующую волну захода. Состоянием захода
/// владеет <see cref="RunController"/>; поток только решает, когда и где начинается волна (<see cref="RunController.StartRoomWave"/>).
/// Узел стоит в run.tscn; на арене его не настраивают, и он ничего не делает.
/// </summary>
/// <remarks>
/// <para>
/// Какая комната следующая и какие у неё выходы, решает планировщик Core (<see cref="RoomPlanner"/>) из набора уровня
/// (<see cref="RoomPoolDef"/>) и весов числа выходов из правил бесконечного режима (<see cref="EndlessRulesDef.ExitCountWeights"/>).
/// Вид комнаты (босса или обычная) — по <see cref="Core.Progression.EndlessRules.IsBossRoom"/>.
/// </para>
/// <para>
/// Смена комнаты идёт строго по «Правилам смены комнаты» PLAN.md:
/// 1) в одном кадре физики из <see cref="_PhysicsProcess"/>, а не из обработчика сигнала двери: старая комната
///    вынимается и удаляется, новая добавляется, герой переносится на точку входа — кадра без пола нет;
/// 2) номер итерации навигационной карты запоминается до смены, волна начинается только после его роста:
///    проверка врага «итерация больше 0» после первой комнаты истинна всегда и новую сетку не ждёт;
/// 3) двери меняют форму и <c>monitoring</c> только отложенно (<see cref="RoomDoor"/>);
/// 4) на время перехода ввод героя заблокирован (<see cref="Hero.SetInputLocked"/>), снимается в кадре начала волны,
///    до её сигналов;
///    камеру ставит на героя без доезда сборщик захода по <see cref="RoomEntered"/> (он приходит в том же кадре, сразу после
///    переноса героя), он же подбирает оставшуюся добычу по <see cref="RoomLeaving"/>;
/// 5) всё, что зовут сценарии, — типы Godot и свои имена без перегрузок.
/// </para>
/// <para>
/// Один переход идёт этапами, каждый в своём кадре физики (<see cref="TransitionPhase"/>):
/// <c>FadeRequested(true, _fadeOutSeconds)</c> и блокировка ввода → ждём <c>_fadeOutSeconds</c> → смена комнаты в одном
/// кадре (<see cref="RoomLeaving"/>, очистка мира, новая комната, <see cref="RoomEntered"/>) → ждём роста итерации карты →
/// <c>FadeRequested(false, _fadeInSeconds)</c>, снятие блокировки, волна. Конца затемнения из черноты поток не ждёт,
/// ответа от интерфейса тоже: без HUD переход идёт так же. После каждого сигнала и каждого ожидания поток проверяет,
/// что заход ещё идёт (<see cref="RunState.Intermission"/>): если герой погиб в обработчике или между кадрами, переход
/// обрывается, блокировка ввода остаётся, волна не начинается.
/// </para>
/// <para>
/// Очистка мира при смене: все комнаты стоят в одном начале координат, поэтому хвосты прошлой комнаты убираются —
/// дети корня врагов захода (трупы с анимацией смерти, призванные), дети корней из <see cref="SetCleanupRoots"/>
/// (снаряды и удары по площади героя, подборы) и снаряды и удары по площади врагов (<see cref="Projectile"/>,
/// <see cref="AreaStrike"/>), которые враги кладут прямо в текущую сцену. Сами корни остаются.
/// </para>
/// </remarks>
public partial class RoomFlowController : Node
{
    /// <summary>
    /// Выходы текущей комнаты открылись (после зачистки и выбора способности). В обработчике <see cref="OpenExits"/>
    /// уже содержит их двери.
    /// </summary>
    [Signal] public delegate void ExitsOpenedEventHandler();

    /// <summary>
    /// Герой вошёл в открытый выход <paramref name="exitSide"/> (число <see cref="DoorSide"/>), начинается смена комнаты.
    /// Приходит в кадре физики смены, до неё: старая комната ещё стоит, <see cref="IsTransitioning"/> уже true,
    /// ввод героя уже заблокирован. Здесь подбирается оставшаяся добыча.
    /// </summary>
    [Signal] public delegate void RoomLeavingEventHandler(int exitSide);

    /// <summary>
    /// Новая комната стоит, герой на её точке входа <paramref name="entrySide"/>; <paramref name="depth"/> — номер комнаты
    /// с 1 (уже равен <see cref="Depth"/>). Приходит в том же кадре физики, что и <see cref="RoomLeaving"/>. Волна этой
    /// комнаты начнётся позже, когда навигационная карта примет новую сетку.
    /// </summary>
    [Signal] public delegate void RoomEnteredEventHandler(int depth, int entrySide);

    /// <summary>
    /// Просьба к интерфейсу: затемнить экран (<paramref name="toBlack"/> == true) или снять затемнение за
    /// <paramref name="seconds"/> с. В черноту — когда герой вошёл в дверь (<c>_fadeOutSeconds</c>; смена комнаты — через
    /// столько же секунд), из черноты — когда новая комната готова, перед началом волны (<c>_fadeInSeconds</c>), и когда
    /// заход кончился посреди перехода. Поток ответа не ждёт.
    /// </summary>
    [Signal] public delegate void FadeRequestedEventHandler(bool toBlack, float seconds);

    /// <summary>За сколько секунд экран уходит в черноту перед сменой комнаты; столько же поток ждёт до смены. 0 — смена в том же кадре.</summary>
    [Export] private float _fadeOutSeconds = 0.35f;

    /// <summary>За сколько секунд снимается затемнение, когда новая комната готова. Волна начинается сразу, не дожидаясь конца.</summary>
    [Export] private float _fadeInSeconds = 0.35f;

    /// <summary>
    /// Страховка: если навигационная карта за столько секунд после смены не приняла новую сетку, волна начинается всё равно
    /// (с ошибкой в журнал), чтобы игра не осталась под чёрным экраном. На заглушке рост приходит за один-два кадра.
    /// </summary>
    [Export] private float _navigationWaitLimit = 2f;

    // Допуск на сумму шагов кадра, как у таймеров оружия (CLAUDE.md, «Проверено на шаге 5»).
    private const float TimeEpsilon = 1e-4f;

    /// <summary>Этап перехода между комнатами. Числа — для сценариев GDScript (<see cref="TransitionPhaseId"/>).</summary>
    public enum TransitionPhase
    {
        /// <summary>Перехода нет.</summary>
        None = 0,
        /// <summary>Экран уходит в черноту, старая комната ещё стоит.</summary>
        FadingOut = 1,
        /// <summary>Новая комната стоит, ждём, когда навигационная карта примет её сетку.</summary>
        WaitingNavigation = 2,
    }

    private RunController? _run;
    private Hero? _hero;
    private Node3D? _stage;
    // Набор держит сцены комнат загруженными на весь заход.
    private RoomPoolDef? _pool;
    private RoomPlanner? _planner;
    private RoomPlan? _plan;
    private Room? _room;

    // Выход, в который вошёл герой; переход начинается в ближайшем кадре физики. 0 — нет.
    private int _pendingExit;
    // Выход идущего перехода: смена комнаты после затемнения.
    private int _transitionExit;
    // Волна 1 после выбора способности перед ней: начинается в ближайшем кадре физики.
    private bool _firstWavePending;
    // Сколько секунд идёт текущий этап перехода.
    private double _phaseTime;
    private long _navigationIterationBefore;

    // Корни, чьи дети убираются при смене комнаты (снаряды героя, подборы), и корень, где враги оставляют свои снаряды
    // и удары по площади (текущая сцена). Задаёт сборщик захода (SetCleanupRoots); корень врагов берётся у захода.
    private readonly List<Node> _cleanupRoots = new();
    private Node? _strayRoot;

    /// <summary>Поток настроен (<see cref="Setup"/> прошёл): заход идёт цепочкой комнат.</summary>
    public bool IsSetUp => _planner != null;

    /// <summary>Номер текущей комнаты с 1. 0 — поток не настроен.</summary>
    public int Depth { get; private set; }

    /// <summary>Сколько комнат зачищено в этом заходе (счёт бесконечного режима).</summary>
    public int RoomsCleared { get; private set; }

    /// <summary>Идёт смена комнаты: от входа героя в дверь до начала волны новой комнаты.</summary>
    public bool IsTransitioning { get; private set; }

    /// <summary>Этап идущего перехода; <see cref="TransitionPhase.None"/> — перехода нет.</summary>
    public TransitionPhase Phase { get; private set; } = TransitionPhase.None;

    /// <summary>То же, что <see cref="Phase"/>, числом: для сценариев GDScript.</summary>
    public int TransitionPhaseId => (int)Phase;

    /// <summary>Длительность ухода в черноту перед сменой комнаты, с (<c>_fadeOutSeconds</c>).</summary>
    public float FadeOutSeconds => _fadeOutSeconds;

    /// <summary>Длительность снятия затемнения после смены, с (<c>_fadeInSeconds</c>).</summary>
    public float FadeInSeconds => _fadeInSeconds;

    /// <summary>Текущая комната; null — поток не настроен.</summary>
    public Room? CurrentRoom => _room;

    /// <summary>Двери открытых выходов текущей комнаты (для стрелок интерфейса). Пусто, пока выходы закрыты. Копия.</summary>
    public Godot.Collections.Array<Node3D> OpenExits => _room?.GetOpenExits() ?? new Godot.Collections.Array<Node3D>();

    /// <summary>
    /// Настраивает поток и ставит первую комнату (вход с юга) под <paramref name="stage"/>: герой — на точку входа,
    /// заходу — точки появления комнаты и признак «волну начинает поток» (<see cref="RunController.SetupRoomFlow"/>).
    /// Звать до <see cref="RunController.StartRun"/>, после <see cref="RunController.SetupLevel"/> и
    /// <see cref="RunController.SetupEndless"/>. Нужны правила бесконечного режима у уровня захода (веса числа выходов).
    /// Зерно 0 — случайное. Ошибка данных — текст в журнал и false, поток не настроен.
    /// </summary>
    public bool Setup(RunController run, Hero hero, Node3D stage, RoomPoolDef pool, int seed)
    {
        if (IsSetUp)
        {
            GD.PushError($"{Name}: Setup повторно, пропущено.");
            return false;
        }

        if (run.Level?.Endless is not { } endless)
        {
            GD.PushError($"{Name}: у уровня {run.Level?.Id} нет правил бесконечного режима (Endless), комнат нет.");
            return false;
        }

        Godot.Collections.Array<string> errors = pool.Validate(endless.ExitCountWeights);
        if (errors.Count > 0)
        {
            GD.PushError($"{Name}: набор комнат {pool.Id} неверен: " + string.Join("; ", errors) + ".");
            return false;
        }

        _run = run;
        _hero = hero;
        _stage = stage;
        _pool = pool;
        var random = new System.Random(seed != 0 ? seed : System.Random.Shared.Next(1, int.MaxValue));
        _planner = new RoomPlanner(pool.ToSpecs(), new List<float>(endless.ExitCountWeights), random);

        _plan = _planner.First(KindAt(2));
        Room? room = CreateRoom(_plan);
        if (room == null)
        {
            _planner = null;
            return false;
        }

        _stage.AddChild(room);
        _room = room;
        Depth = 1;
        RoomsCleared = 0;
        PlaceHero(_plan.Entry);

        _run.SetupRoomFlow();
        _run.SetSpawnPoints(room.SpawnPoints);
        _run.WaveCleared += OnWaveCleared;
        _run.IntermissionStarted += OnIntermissionStarted;
        _run.AbilityChoicesFinished += OnAbilityChoicesFinished;
        _run.RunLost += OnRunLost;
        return true;
    }

    /// <summary>
    /// Что убирать при смене комнаты, кроме детей корня врагов захода: все дети каждого узла из <paramref name="roots"/>
    /// (в главной сцене — Projectiles и Pickups) и снаряды и удары по площади (<see cref="Projectile"/>,
    /// <see cref="AreaStrike"/>) среди детей <paramref name="strayRoot"/> — туда их кладут враги
    /// (<c>Enemy.AddToWorld</c>: текущая сцена). Сами корни не трогаются. Можно звать в любой момент, повторный вызов
    /// заменяет прежние корни; без вызова убираются только враги. <paramref name="strayRoot"/> — null, если такого нет.
    /// </summary>
    public void SetCleanupRoots(Godot.Collections.Array<Node> roots, Node? strayRoot)
    {
        _cleanupRoots.Clear();
        foreach (Node? root in roots)
        {
            if (root != null)
                _cleanupRoots.Add(root);
        }
        _strayRoot = strayRoot;
    }

    public override void _ExitTree()
    {
        if (_run != null && IsInstanceValid(_run))
        {
            _run.WaveCleared -= OnWaveCleared;
            _run.IntermissionStarted -= OnIntermissionStarted;
            _run.AbilityChoicesFinished -= OnAbilityChoicesFinished;
            _run.RunLost -= OnRunLost;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsSetUp)
            return;

        switch (Phase)
        {
            case TransitionPhase.FadingOut:
                _phaseTime += delta;
                if (_phaseTime >= _fadeOutSeconds - TimeEpsilon)
                    ChangeRoom(_transitionExit);
                return;
            case TransitionPhase.WaitingNavigation:
                _phaseTime += delta;
                bool ready = NavigationServer3D.MapGetIterationId(NavigationMap()) > _navigationIterationBefore;
                if (!ready && _phaseTime < _navigationWaitLimit)
                    return;
                if (!ready)
                    GD.PushError($"{Name}: навигационная карта не приняла сетку комнаты {Depth} за {_navigationWaitLimit} с, "
                        + "волна начинается без ожидания.");
                FinishTransition();
                return;
        }

        if (_pendingExit != 0)
        {
            int side = _pendingExit;
            _pendingExit = 0;
            BeginTransition(side);
            return;
        }

        if (_firstWavePending)
        {
            _firstWavePending = false;
            StartWaveInCurrentRoom();
        }
    }

    // ---------- Сигналы захода ----------

    private void OnWaveCleared(int wave, int totalWaves)
    {
        // Волна N — комната N: зачищено столько комнат, каков номер пройденной волны.
        RoomsCleared = wave;
    }

    // Перерыв: перед волной 1 (выбор первой применяемой) волна начнётся в этой же комнате, после зачистки — открываются
    // выходы. Пока идёт выбор способности, ждём AbilityChoicesFinished.
    private void OnIntermissionStarted(int nextWave, int totalWaves)
    {
        if (!_run!.IsChoosingAbility)
            AfterChoices();
    }

    private void OnAbilityChoicesFinished()
    {
        AfterChoices();
    }

    private void AfterChoices()
    {
        if (_run!.State != RunState.Intermission)
            return;

        if (_run.CurrentWave == 0)
        {
            // Сигнал пришёл из ChooseAbility: волну начинаем в своём кадре физики, а не внутри чужого вызова.
            _firstWavePending = true;
            return;
        }

        // Двери меняют физику отложенно (RoomDoor): открывать можно и из обработчика физики (смерть последнего врага).
        _room!.OpenExits();
        EmitSignalExitsOpened();
    }

    // Смерть кончает и переход на любом этапе: волна новой комнаты не начинается (StartRoomWave из Lost отказал бы
    // с ошибкой). Блокировку ввода смерть не меняет: мёртвому герою управление не нужно, заход конечен, новый —
    // перезагрузка сцены. Затемнение снимается сразу (0 с), чтобы панель исхода не осталась под чёрным экраном.
    private void OnRunLost()
    {
        _pendingExit = 0;
        _firstWavePending = false;
        AbortTransition();
    }

    // Переход оборван: заход кончился посреди него. Этап сбрасывается, затемнение снимается сразу, блокировка ввода
    // остаётся. Каждый ранний выход после FadeRequested(true) сюда и приходит (через RunLost), поэтому снятие
    // затемнения за переход одно на любом пути.
    private void AbortTransition()
    {
        bool wasTransitioning = IsTransitioning;
        ResetTransition();
        if (wasTransitioning)
            EmitSignalFadeRequested(false, 0f);
    }

    // Состояние перехода — в исходное: этапа нет, выход забыт, время этапа с нуля.
    private void ResetTransition()
    {
        Phase = TransitionPhase.None;
        IsTransitioning = false;
        _run?.SetTalentSpendingBlocked(false);
        _transitionExit = 0;
        _phaseTime = 0;
    }

    // Заход ещё идёт и переход не оборван: проверка после каждого сигнала и каждого ожидания перехода. Обработчик
    // сигнала мог убить героя (RunLost уже сбросил переход), а Won и Lost конечны.
    private bool TransitionAlive() => IsTransitioning && _run!.State == RunState.Intermission;

    private void OnExitEntered(int side)
    {
        // Смена — в своём кадре физики (правило 1): сигнал двери пришёл из её _PhysicsProcess.
        if (!IsTransitioning && _run!.State == RunState.Intermission && _room!.ExitsOpen)
            _pendingExit = side;
    }

    // ---------- Переход между комнатами ----------

    // Этап 1, кадр входа в дверь: затемнение и блокировка ввода. Смена — через _fadeOutSeconds (сразу, если 0).
    private void BeginTransition(int exitSide)
    {
        IsTransitioning = true;
        _run!.SetTalentSpendingBlocked(true);
        Phase = TransitionPhase.FadingOut;
        _transitionExit = exitSide;
        _phaseTime = 0;
        EmitSignalFadeRequested(true, _fadeOutSeconds);
        if (!TransitionAlive())
        {
            // Обычно переход уже оборвал RunLost; если нет — оборвать здесь, затемнение снимется ровно раз.
            AbortTransition();
            return;
        }

        _hero!.SetInputLocked(true);
        if (_fadeOutSeconds <= TimeEpsilon)
            ChangeRoom(exitSide);
    }

    // Этап 2, один кадр физики: уход, очистка мира, новая комната, перенос героя.
    private void ChangeRoom(int exitSide)
    {
        // Заход кончился за время затемнения (OnRunLost уже сбросил переход): менять нечего.
        if (!TransitionAlive())
        {
            // Обычно переход уже оборвал RunLost; если нет — оборвать здесь, затемнение снимется ровно раз.
            AbortTransition();
            return;
        }

        EmitSignalRoomLeaving(exitSide);
        // Обработчик ухода мог кончить заход: старая комната остаётся, новой нет.
        if (!TransitionAlive())
        {
            // Обычно переход уже оборвал RunLost; если нет — оборвать здесь, затемнение снимется ровно раз.
            AbortTransition();
            return;
        }

        int depth = Depth + 1;
        RoomPlan next = _planner!.Next(_plan!, (DoorSide)exitSide, depth, KindAt(depth), KindAt(depth + 1));
        Room? room = CreateRoom(next);
        if (room == null)
        {
            // Данные проверены в Setup, сюда не доходят; без новой комнаты остаёмся в старой с открытыми выходами.
            // Переход сброшен до сигнала: RunLost из обработчика не пришлёт второго снятия затемнения.
            ResetTransition();
            EmitSignalFadeRequested(false, 0f);
            if (_run!.State == RunState.Intermission)
                _hero!.SetInputLocked(false);
            return;
        }

        // До смены: волна начнётся только после того, как карта примет сетку новой комнаты.
        _navigationIterationBefore = NavigationServer3D.MapGetIterationId(NavigationMap());

        // Одна последовательность без кадра между шагами: пол старой комнаты уходит и пол новой приходит в одном кадре.
        ClearWorld();
        Room old = _room!;
        _stage!.RemoveChild(old);
        old.QueueFree();
        _stage.AddChild(room);
        _room = room;
        _plan = next;
        Depth = depth;
        PlaceHero(next.Entry);

        Phase = TransitionPhase.WaitingNavigation;
        _phaseTime = 0;
        EmitSignalRoomEntered(depth, (int)next.Entry);
    }

    // Этап 3, кадр роста итерации карты: затемнение снимается, ввод возвращается, волна начинается. Обработчик
    // WaveStarted уже видит героя с управлением и конец перехода.
    private void FinishTransition()
    {
        if (!TransitionAlive())
        {
            // Обычно переход уже оборвал RunLost; если нет — оборвать здесь, затемнение снимется ровно раз.
            AbortTransition();
            return;
        }

        // Переход кончен до сигнала: если обработчик убьёт героя, AbortTransition из RunLost увидит
        // IsTransitioning == false и второго FadeRequested(false) не пошлёт.
        ResetTransition();
        EmitSignalFadeRequested(false, _fadeInSeconds);
        // Обработчик снятия затемнения мог кончить заход: блокировку не снимаем, волну не начинаем.
        if (_run!.State != RunState.Intermission)
            return;

        _hero!.SetInputLocked(false);
        StartWaveInCurrentRoom();
    }

    private void StartWaveInCurrentRoom()
    {
        // Заход кончился (герой погиб в обработчике прошлого сигнала): волны нет, и это не ошибка.
        if (_run!.State != RunState.Intermission)
            return;
        if (!_run.StartRoomWave(_room!.SpawnPoints))
            GD.PushError($"{Name}: волна комнаты {Depth} не началась (состояние захода {_run.State}).");
    }

    // Хвосты прошлой комнаты: трупы и призванные, снаряды и удары по площади героя и врагов, подборы. Узел вынимается
    // из дерева сразу (RemoveChild) и удаляется в конце кадра (QueueFree): в новой комнате, которая стоит в том же начале
    // координат, он уже никого не заденет и сигналов не пришлёт. Подписки на него снимаются сами: враг отписывается от
    // героя в _ExitTree, добыча забывает подбор по TreeExiting, связи оружия со снарядом (Connect) движок рвёт при
    // удалении снаряда, а подписки += на сигналы самого узла уходят вместе с ним (в C++ — как список слушателей внутри
    // удаляемого объекта).
    private void ClearWorld()
    {
        if (_run!.EnemiesRoot is { } enemies)
            ClearChildren(enemies, strayOnly: false);
        foreach (Node root in _cleanupRoots)
            ClearChildren(root, strayOnly: false);
        if (_strayRoot != null)
            ClearChildren(_strayRoot, strayOnly: true);
    }

    private static void ClearChildren(Node root, bool strayOnly)
    {
        if (!IsInstanceValid(root))
            return;

        // GetChildren — копия списка детей: удаление внутри обхода её не портит.
        foreach (Node child in root.GetChildren())
        {
            if (strayOnly && child is not (Projectile or AreaStrike))
                continue;
            root.RemoveChild(child);
            child.QueueFree();
        }
    }

    // Новая комната по плану: копия сцены из набора, двери по входу и выходам. Подписка на её выходы — до добавления
    // в дерево; комната живёт меньше потока, но источник сигнала — она сама, подписка уходит вместе с ней.
    private Room? CreateRoom(RoomPlan plan)
    {
        RoomDef? def = _pool!.FindRoom(plan.RoomId);
        Node? node = def?.Scene?.Instantiate();
        if (node is not Room room)
        {
            node?.Free();
            GD.PushError($"{Name}: комнату {plan.RoomId} не создать (нет в наборе {_pool.Id} или корень сцены не Room).");
            return null;
        }

        var exits = new Godot.Collections.Array<int>();
        foreach (RoomExit exit in plan.Exits)
            exits.Add((int)exit.Side);
        room.Configure((int)plan.Entry, exits);
        room.ExitEntered += OnExitEntered;
        return room;
    }

    private void PlaceHero(DoorSide entry)
    {
        Node3D point = _room!.GetEntryPoint((int)entry)!;
        _hero!.GlobalPosition = point.GlobalPosition;
        _hero.Velocity = Vector3.Zero;
    }

    private RoomKind KindAt(int depth) =>
        _run?.EndlessRules?.IsBossRoom(depth) == true ? RoomKind.Boss : RoomKind.Combat;

    private Rid NavigationMap() => _stage!.GetWorld3D().NavigationMap;
}
