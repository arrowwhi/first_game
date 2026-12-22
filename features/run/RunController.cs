using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Enemies;
using Game.Player;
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
    /// Не рассчитывайте, что перед ним всегда был WaveCleared: на шаге 8 StartRun сможет открыть перерыв
    /// перед волной 1 (IntermissionStarted(1, total)) для выбора первой способности.
    /// </summary>
    [Signal] public delegate void IntermissionStartedEventHandler(int nextWave, int totalWaves);

    /// <summary>Заход выигран: пройдена последняя волна. Приходит после WaveCleared. State == Won.</summary>
    [Signal] public delegate void RunWonEventHandler();

    /// <summary>
    /// Заход проигран: герой погиб. State == Lost. Новые враги после этого не появляются, живые остаются.
    /// Когда появятся дополнительные жизни (DESIGN.md, раздел 4), сигнал будет приходить, когда жизни кончились;
    /// контракт не изменится.
    /// </summary>
    [Signal] public delegate void RunLostEventHandler();

    /// <summary>
    /// Умер враг захода: <paramref name="enemyId"/> — его EnemyDef.Id (пусто, если Def не задан), <paramref name="position"/> —
    /// его GlobalPosition в момент смерти. Приходит из обработки Enemy.Died, один раз на врага, до EnemiesRemainingChanged
    /// (и, если враг последний, до WaveCleared и RunWon). Приходит и после поражения. По нему выпадает добыча (шаг 9).
    /// </summary>
    [Signal] public delegate void EnemyDiedEventHandler(string enemyId, Vector3 position);

    // Зависимости. В открытый контракт не входят: менеджер волн может их поменять.

    [Export] private LevelDef _level = null!;

    /// <summary>Цель врагов и источник поражения (Hero.Died).</summary>
    [Export] private Hero _hero = null!;

    /// <summary>Родитель созданных врагов.</summary>
    [Export] private Node3D _enemiesRoot = null!;

    /// <summary>Узел, чьи дочерние Node3D — точки появления врагов (в arena_01.tscn это SpawnPoints).</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>
    /// Менеджер волн. В run.tscn это дочерний узел WaveSpawner. Если не задан, контроллер создаёт его сам
    /// дочерним узлом с маркером по умолчанию: голый RunController в тестовой сцене тоже работает.
    /// </summary>
    [Export] private WaveSpawner _spawner = null!;

    // List<T> — динамический массив, как std::vector в C++.
    private readonly List<Node3D> _alive = new();
    // Обёртка только для чтения над тем же списком, без копии: как отдать наружу const std::vector<Node3D*>&.
    // Вызывающий видит каждое изменение _alive, но сам ни добавить, ни убрать элемент не может.
    private readonly ReadOnlyCollection<Node3D> _aliveView;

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

    /// <summary>Сколько волн в уровне: Level.Waves.Count. До проверки данных 0, если уровень не задан.</summary>
    public int TotalWaves => _level == null ? 0 : _level.Waves.Count;

    /// <summary>
    /// Враги текущей волны, ещё не убитые, включая ещё не появившихся. В перерыве и после победы 0.
    /// </summary>
    public int EnemiesRemaining { get; private set; }

    /// <summary>Всего врагов в текущей волне (WaveDef.TotalEnemies()). До первой волны 0.</summary>
    public int EnemiesTotal { get; private set; }

    /// <summary>Уровень захода.</summary>
    public LevelDef Level => _level;

    /// <summary>
    /// Враги текущей волны, которые уже появились и ещё не прислали Enemy.Died. Нужны интерфейсу для стрелок.
    /// Враг уходит из списка в том же вызове, где пришёл его Died (до анимации смерти и до QueueFree),
    /// поэтому удалённых узлов в списке не бывает. Тех, кто ещё не появился (место только подсвечено), в списке нет.
    /// Читать можно каждый кадр в _Process; ссылки на элементы между кадрами не хранить.
    /// Тип элементов Node3D: интерфейсу нужна только позиция.
    /// </summary>
    public IReadOnlyList<Node3D> AliveEnemies => _aliveView;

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

        // Герой не дочерний узел: он может уйти из дерева раньше контроллера или позже.
        // Пустое поле не роняет игру здесь: о нём сообщит проверка в StartRun.
        if (_hero != null)
            _hero.Died += OnHeroDied;
    }

    public override void _ExitTree()
    {
        if (_spawner != null && IsInstanceValid(_spawner))
            _spawner.EnemySpawned -= OnEnemySpawned;

        if (_hero != null && IsInstanceValid(_hero))
            _hero.Died -= OnHeroDied;
    }

    /// <summary>
    /// Начинает заход: из NotStarted сразу волна 1 (WaveInProgress, CurrentWave == 1), сигналы
    /// WaveStarted(1, total) и EnemiesRemainingChanged(n, n). В любом другом состоянии ничего не делает.
    /// Подписчиков подключать до вызова. Перед стартом проверяет данные уровня и узлы; при ошибке
    /// пишет её в журнал (GD.PushError), и заход не начинается (State остаётся NotStarted).
    /// На шаге 8 может сначала открыть перерыв перед волной 1 (IntermissionStarted(1, total)).
    /// </summary>
    public void StartRun()
    {
        if (State != RunState.NotStarted)
            return;

        if (!ValidateSetup())
            return;

        _spawner.Setup(_hero, _enemiesRoot, _spawnPoints);
        BeginWave(1);
    }

    /// <summary>
    /// Начинает следующую волну: из Intermission волна CurrentWave + 1. В любом другом состоянии
    /// ничего не делает, поэтому двойное нажатие «дальше» безопасно. Вызывает презентер интерфейса
    /// по кнопке «дальше» (на шаге 8 — после выбора способности).
    /// </summary>
    public void StartNextWave()
    {
        if (State != RunState.Intermission)
            return;

        BeginWave(CurrentWave + 1);
    }

    private void BeginWave(int wave)
    {
        WaveDef waveDef = _level.Waves[wave - 1];

        State = RunState.WaveInProgress;
        CurrentWave = wave;
        EnemiesTotal = waveDef.TotalEnemies();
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
            _spawner.StartWave(waveDef, _level.SpawnWarningTime);
    }

    private void CompleteWave()
    {
        int wave = CurrentWave;
        bool last = wave >= TotalWaves;
        State = last ? RunState.Won : RunState.Intermission;

        EmitSignalWaveCleared(wave, TotalWaves);

        if (last)
        {
            if (State == RunState.Won)
                EmitSignalRunWon();
            return;
        }

        // Если обработчик WaveCleared уже начал следующую волну, перерыв устарел.
        if (State == RunState.Intermission && CurrentWave == wave)
            EmitSignalIntermissionStarted(wave + 1, TotalWaves);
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

        // Лямбда захватывает врага (в C++ — [enemy]). Отписка не нужна: источник сигнала — сам враг,
        // подписка удаляется вместе с ним, а Died приходит один раз, до удаления.
        enemy.Died += () => OnEnemyDied(enemy);
        _alive.Add(enemy);
    }

    private void OnEnemyDied(Node3D enemy)
    {
        // Удаляем сразу, до анимации смерти: в AliveEnemies не бывает умирающих и удалённых узлов.
        // Remove вернёт false для чужого или повторного вызова — такой счётчики не трогает.
        if (!_alive.Remove(enemy))
            return;

        // Шаг 9: сообщаем о смерти с Id и местом — по ним выпадает добыча. Враг ещё в дереве: Died приходит до удаления.
        // «enemy is Enemy e» — проверка типа с приведением, как dynamic_cast с проверкой на nullptr в C++.
        EmitSignalEnemyDied(enemy is Enemy e && e.Def != null ? e.Def.Id : "", enemy.GlobalPosition);

        int wave = CurrentWave;
        EnemiesRemaining--;
        EmitSignalEnemiesRemainingChanged(EnemiesRemaining, EnemiesTotal);

        // После поражения счётчик ещё уменьшается, но переходов из Lost нет.
        if (EnemiesRemaining == 0 && State == RunState.WaveInProgress && CurrentWave == wave)
            CompleteWave();
    }

    private void OnHeroDied()
    {
        if (State is not (RunState.WaveInProgress or RunState.Intermission))
            return;

        State = RunState.Lost;
        // До сигнала: обработчик RunLost уже видит арену без маркеров, и новые враги больше не появятся.
        // Живые остаются, EnemiesRemaining не меняется.
        _spawner.Stop();
        EmitSignalRunLost();
    }

    private List<Node3D> CollectSpawnPoints()
    {
        var points = new List<Node3D>();
        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is Node3D point)
                points.Add(point);
        }
        return points;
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
        else if (CollectSpawnPoints().Count == 0)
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

        if (errors.Count == 0)
            return true;

        GD.PushError($"{Name}: заход не начат. " + string.Join("; ", errors) + ".");
        return false;
    }
}
