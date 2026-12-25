using System.Collections.Generic;
using Game.Arenas;
using Game.Core.Rooms;
using Game.Player;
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
/// Затемнения пока нет: <see cref="FadeRequested"/> приходит с длительностью 0 (в черноту — при уходе, из черноты — при
/// начале волны), чтобы интерфейс мог подключиться заранее.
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
    /// <paramref name="seconds"/> с. Пока всегда 0 с: переход без затемнения.
    /// </summary>
    [Signal] public delegate void FadeRequestedEventHandler(bool toBlack, float seconds);

    private RunController? _run;
    private Hero? _hero;
    private Node3D? _stage;
    // Набор держит сцены комнат загруженными на весь заход.
    private RoomPoolDef? _pool;
    private RoomPlanner? _planner;
    private RoomPlan? _plan;
    private Room? _room;

    // Выход, в который вошёл герой; смена — в ближайшем кадре физики. 0 — нет.
    private int _pendingExit;
    // Волна 1 после выбора способности перед ней: начинается в ближайшем кадре физики.
    private bool _firstWavePending;
    // Ждём роста итерации навигационной карты после смены комнаты.
    private bool _waitingNavigation;
    private long _navigationIterationBefore;

    /// <summary>Поток настроен (<see cref="Setup"/> прошёл): заход идёт цепочкой комнат.</summary>
    public bool IsSetUp => _planner != null;

    /// <summary>Номер текущей комнаты с 1. 0 — поток не настроен.</summary>
    public int Depth { get; private set; }

    /// <summary>Сколько комнат зачищено в этом заходе (счёт бесконечного режима).</summary>
    public int RoomsCleared { get; private set; }

    /// <summary>Идёт смена комнаты: от входа героя в дверь до начала волны новой комнаты.</summary>
    public bool IsTransitioning { get; private set; }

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

        if (_pendingExit != 0)
        {
            int side = _pendingExit;
            _pendingExit = 0;
            ChangeRoom(side);
            return;
        }

        if (_waitingNavigation && NavigationServer3D.MapGetIterationId(NavigationMap()) > _navigationIterationBefore)
        {
            // Переход кончился до начала волны: обработчик WaveStarted уже видит героя с управлением.
            _waitingNavigation = false;
            IsTransitioning = false;
            _hero!.SetInputLocked(false);
            EmitSignalFadeRequested(false, 0f);
            StartWaveInCurrentRoom();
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

    // Смерть кончает и переход: если герой погиб между сменой комнаты и ростом итерации карты, волна новой комнаты
    // не начинается (StartRoomWave из Lost отказал бы с ошибкой). Блокировку ввода смерть не меняет: мёртвому герою
    // управление не нужно, заход конечен, новый — перезагрузка сцены. Затемнение снимается, чтобы панель исхода
    // не осталась под чёрным экраном.
    private void OnRunLost()
    {
        _pendingExit = 0;
        _firstWavePending = false;
        _waitingNavigation = false;
        if (IsTransitioning)
        {
            IsTransitioning = false;
            EmitSignalFadeRequested(false, 0f);
        }
    }

    private void OnExitEntered(int side)
    {
        // Смена — в своём кадре физики (правило 1): сигнал двери пришёл из её _PhysicsProcess.
        if (!IsTransitioning && _run!.State == RunState.Intermission && _room!.ExitsOpen)
            _pendingExit = side;
    }

    // ---------- Смена комнаты ----------

    private void ChangeRoom(int exitSide)
    {
        IsTransitioning = true;
        _hero!.SetInputLocked(true);
        EmitSignalFadeRequested(true, 0f);
        EmitSignalRoomLeaving(exitSide);

        // До смены: волна начнётся только после того, как карта примет сетку новой комнаты.
        _navigationIterationBefore = NavigationServer3D.MapGetIterationId(NavigationMap());

        int depth = Depth + 1;
        RoomPlan next = _planner!.Next(_plan!, (DoorSide)exitSide, depth, KindAt(depth), KindAt(depth + 1));
        Room? room = CreateRoom(next);
        if (room == null)
        {
            // Данные проверены в Setup, сюда не доходят; без новой комнаты остаёмся в старой с открытыми выходами.
            IsTransitioning = false;
            _hero.SetInputLocked(false);
            return;
        }

        // Одна последовательность без кадра между шагами: пол старой комнаты уходит и пол новой приходит в одном кадре.
        Room old = _room!;
        _stage!.RemoveChild(old);
        old.QueueFree();
        _stage.AddChild(room);
        _room = room;
        _plan = next;
        Depth = depth;
        PlaceHero(next.Entry);

        _waitingNavigation = true;
        EmitSignalRoomEntered(depth, (int)next.Entry);
    }

    private void StartWaveInCurrentRoom()
    {
        if (!_run!.StartRoomWave(_room!.SpawnPoints))
            GD.PushError($"{Name}: волна комнаты {Depth} не началась (состояние захода {_run.State}).");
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
