using System.Collections.Generic;
using System.Linq;
using Game.Core.Progression;
using Game.Enemies;
using Godot;

namespace Game.Run;

/// <summary>
/// Менеджер волн: создаёт врагов волны по расписанию групп (StartDelay, SpawnInterval) в точках у краёв арены.
/// Место каждого появления заранее подсвечивается маркером (spawn_marker.tscn) на warningTime секунд.
/// Счётчиков и состояния захода не ведёт: о каждом появлении сообщает сигналом EnemySpawned,
/// считает врагов RunController.
/// </summary>
/// <remarks>
/// <para>
/// Время считается в _PhysicsProcess накоплением delta от начала волны, поэтому с --fixed-fps расписание
/// детерминировано. Внутри StartWave никто синхронно не появляется.
/// </para>
/// <para>
/// Правило точек: в одной точке одновременно не больше одного ждущего маркера, и после появления врага
/// точка ещё _pointCooldown секунд считается занятой (враг успевает отойти). Если свободной точки нет,
/// показ маркера откладывается до первого кадра, где она освободилась; враг появляется через warningTime
/// после фактического показа маркера.
/// </para>
/// <para>
/// Призыв (шаг 7). Спаунер подписан на <see cref="Enemy.SummonRequested"/> каждого своего врага и исполняет просьбу:
/// точки на кольце приводятся к навигационной сетке, в каждой на warningTime показывается такой же маркер, как у врага
/// волны, затем появляется призванный враг и приходит EnemySpawned. Место ставится отложенно (CallDeferred): просьба
/// приходит из кадра физики самого врага. Одновременно живых призванных (вместе с ещё не появившимися) не больше
/// <see cref="MaxAliveSummoned"/>, лишние из просьбы не создаются. Призванного отличает <see cref="IsSummoned"/>.
/// </para>
/// <para>
/// Шаг 14: волна бесконечного режима приходит не ресурсом WaveDef, а составом Core (<see cref="StartEncounter"/>):
/// группы с Id врага, числом, задержкой и шагом. Расписание то же, что у <see cref="StartWave"/>.
/// </para>
/// <para>
/// Ступень сложности (шаг 11). Каждому созданному врагу — по расписанию и призванному — до добавления в дерево
/// передаются множители ступени (<see cref="SetDifficulty"/>, <see cref="Enemy.SetDifficulty"/>). По умолчанию 1.
/// </para>
/// </remarks>
public partial class WaveSpawner : Node3D
{
    /// <summary>Запасная сцена маркера, если _markerScene не задан (голый RunController в тестовой сцене).</summary>
    public const string DefaultMarkerScenePath = "res://features/run/spawn_marker.tscn";

    /// <summary>
    /// Место будущего появления подсвечено: маркер показан в мировой позиции position.
    /// Враг появится здесь через warningTime секунд.
    /// </summary>
    [Signal] public delegate void SpawnWarnedEventHandler(Vector3 position);

    /// <summary>
    /// Враг появился: уже в дереве под enemiesRoot, цель задана. Маркер этой точки к этому моменту удалён.
    /// Подписчик обязан сам подписаться на enemy.Died, если ему нужна смерть.
    /// </summary>
    [Signal] public delegate void EnemySpawnedEventHandler(Enemy enemy);

    /// <summary>
    /// Заказанных призывов больше нет (PendingSummons стал 0): последний ждущий появился или отменён.
    /// Заход по нему проверяет, не кончилась ли волна: пока призыв ждёт, она не кончается.
    /// </summary>
    [Signal] public delegate void SummonsSettledEventHandler();

    /// <summary>Сцена маркера подсветки. Корень — Node3D (обычно SpawnMarker).</summary>
    [Export] private PackedScene? _markerScene;

    /// <summary>
    /// Точки ближе этого к цели (по горизонтали) берутся, только если дальних свободных нет, м.
    /// Враг не должен появляться вплотную к герою.
    /// </summary>
    [Export] private float _minDistanceToTarget = 8f;

    /// <summary>Сколько секунд после появления врага точка ещё занята: враг успевает с неё уйти.</summary>
    [Export] private float _pointCooldown = 1f;

    /// <summary>Зерно выбора точек. 0 — случайное при каждом запуске.</summary>
    [Export] private ulong _seed;

    /// <summary>Сколько призванных может быть живо одновременно. Заход ставит число из LevelDef.MaxAliveSummoned.</summary>
    [Export] private int _maxAliveSummoned = 6;

    // Запланированный показ маркера: когда (секунды от начала волны) и какого врага.
    // record struct — значимый тип с готовыми конструктором и сравнением, как простая struct в C++.
    private readonly record struct PendingWarning(double WarnAt, PackedScene EnemyScene);

    // Показанный маркер, который ждёт своего врага. class, а не struct: элементы списка не копируются.
    private sealed class WaitingSpawn
    {
        public required Node3D Point { get; init; }
        public required Node3D Marker { get; init; }
        public required double SpawnAt { get; init; }
        public required PackedScene EnemyScene { get; init; }
    }

    private readonly RandomNumberGenerator _rng = new();
    // Очередь показов, отсортирована по времени. Показ снимается с головы, когда подошло время и нашлась точка.
    private readonly List<PendingWarning> _pending = new();
    private readonly List<WaitingSpawn> _waiting = new();
    // Когда в точке последний раз появился враг (секунды от начала волны). Dictionary — как std::unordered_map.
    private readonly Dictionary<Node3D, double> _lastSpawnAt = new();
    // Кандидаты на выбор точки: заводятся один раз, чтобы не создавать списки каждый кадр.
    private readonly List<Node3D> _farFree = new();
    private readonly List<Node3D> _nearFree = new();

    // Призыв: место показано, призванный ещё не появился. Точки появления здесь нет, только позиция.
    private sealed class WaitingSummon
    {
        public required Node3D Marker { get; init; }
        public required double SpawnAt { get; init; }
        public required PackedScene EnemyScene { get; init; }
        public required Vector3 Position { get; init; }
    }

    private readonly List<WaitingSummon> _waitingSummons = new();
    // Появившиеся призванные. Мёртвые и удалённые вычищаются перед подсчётом. HashSet — как std::unordered_set.
    private readonly HashSet<Enemy> _summoned = new();
    // Враги, на чей SummonRequested спаунер подписан. Отписка — в _ExitTree.
    private readonly List<Enemy> _summonSources = new();
    // Места призыва, отложенные до конца кадра (CallDeferred), но ещё не показанные.
    private int _summonsDeferred;
    // Меняется в Stop: отложенное до Stop место призыва после него не показывается.
    private int _summonGeneration;

    private Node3D? _target;
    private Node3D? _enemiesRoot;
    private Node3D? _spawnPoints;
    private double _elapsed;
    private float _warningTime;

    /// <summary>Множитель здоровья врагов ступени сложности. Задаёт заход через <see cref="SetDifficulty"/>.</summary>
    public float EnemyHealthMultiplier { get; private set; } = 1f;

    /// <summary>Множитель урона врагов ступени сложности. Задаёт заход через <see cref="SetDifficulty"/>.</summary>
    public float EnemyDamageMultiplier { get; private set; } = 1f;

    /// <summary>Сцена маркера, которой спаунер будет пользоваться (заданная или запасная). Пусто, если её нет.</summary>
    public PackedScene? MarkerScene => _markerScene;

    /// <summary>Сколько врагов ещё не появилось: ждут показа маркера или самого появления.</summary>
    public int PendingCount => _pending.Count + _waiting.Count;

    /// <summary>Сколько призванных может быть живо одновременно (вместе с ещё не появившимися). Не меньше 0.</summary>
    public int MaxAliveSummoned
    {
        get => _maxAliveSummoned;
        set => _maxAliveSummoned = Mathf.Max(value, 0);
    }

    /// <summary>Сколько призванных занимает лимит сейчас: живые, ждущие у маркера и отложенные до конца кадра.</summary>
    public int SummonedReserved
    {
        get
        {
            PruneSummoned();
            return _summoned.Count + _waitingSummons.Count + _summonsDeferred;
        }
    }

    /// <summary>
    /// Сколько призванных заказано, но ещё не появилось: ждут у маркера или отложены до конца кадра.
    /// Пока их больше 0, волна не кончается: иначе победа наступила бы раньше, чем появятся уже заказанные.
    /// </summary>
    public int PendingSummons => _waitingSummons.Count + _summonsDeferred;

    /// <summary>
    /// Враг появился по призыву, а не по расписанию волны. Верно, пока он жив: так заход в обработчике
    /// EnemySpawned отличает призванного.
    /// </summary>
    public bool IsSummoned(Enemy enemy) => _summoned.Contains(enemy);

    public override void _Ready()
    {
        if (_markerScene == null && ResourceLoader.Exists(DefaultMarkerScenePath))
            _markerScene = GD.Load<PackedScene>(DefaultMarkerScenePath);

        if (_seed == 0)
            _rng.Randomize();
        else
            _rng.Seed = _seed;
    }

    /// <summary>
    /// Задаёт зависимости: цель врагов, родителя созданных врагов и узел, чьи дочерние Node3D — точки появления.
    /// Вызывать до StartWave.
    /// </summary>
    public void Setup(Node3D target, Node3D enemiesRoot, Node3D spawnPoints)
    {
        _target = target;
        _enemiesRoot = enemiesRoot;
        _spawnPoints = spawnPoints;
    }

    /// <summary>
    /// Множители ступени сложности для врагов, которые появятся дальше (и по расписанию, и по призыву).
    /// Уже появившихся не трогает. Проверку чисел делает заход (RunController.SetupTier).
    /// </summary>
    public void SetDifficulty(float enemyHealthMultiplier, float enemyDamageMultiplier)
    {
        EnemyHealthMultiplier = enemyHealthMultiplier;
        EnemyDamageMultiplier = enemyDamageMultiplier;
    }

    /// <summary>
    /// Проверяет сцену маркера: задана и её корень — Node3D. Возвращает текст ошибки или null.
    /// </summary>
    public string? CheckMarkerScene()
    {
        if (_markerScene == null)
            return $"у {Name} не задана сцена маркера (_markerScene), запасной {DefaultMarkerScenePath} нет";

        Node root = _markerScene.Instantiate();
        bool ok = root is Node3D;
        // Копия ни разу не была в дереве: удаляем сразу, без очереди QueueFree (в C++ — delete).
        root.Free();
        return ok ? null : $"корень сцены маркера {_markerScene.ResourcePath} не Node3D";
    }

    /// <summary>
    /// Начинает волну: строит расписание и возвращает управление, никого не создавая.
    /// Маркер i-го врага группы показывается через StartDelay + i * SpawnInterval от начала волны,
    /// враг появляется через warningTime после своего маркера. Группы идут одновременно,
    /// пустые ячейки Groups и группы с Count = 0 пропускаются. Прежнее расписание отменяется.
    /// </summary>
    public void StartWave(WaveDef wave, float warningTime)
    {
        Stop();
        _elapsed = 0;
        _warningTime = warningTime;
        _lastSpawnAt.Clear();

        foreach (WaveGroupDef? group in wave.Groups)
        {
            if (group == null || group.EnemyScene == null)
                continue;

            for (int i = 0; i < group.Count; i++)
                _pending.Add(new PendingWarning(group.StartDelay + (double)i * group.SpawnInterval, group.EnemyScene));
        }

        // OrderBy из LINQ — устойчивая сортировка, как std::stable_sort: при равном времени раньше идёт группа,
        // стоящая в списке раньше. List.Sort в .NET неустойчив, поэтому здесь не он.
        var sorted = _pending.OrderBy(p => p.WarnAt).ToList();
        _pending.Clear();
        _pending.AddRange(sorted);
    }

    /// <summary>
    /// Шаг 14: начинает волну по составу Core (бесконечный режим) вместо <see cref="WaveDef"/>. Правила те же, что
    /// у <see cref="StartWave"/>: маркер i-го врага группы — через StartDelay + i * SpawnInterval, враг — через
    /// <paramref name="warningTime"/> после маркера, прежнее расписание отменяется, никто не появляется синхронно.
    /// Сцену группы ищет по Id врага в <paramref name="enemyScenes"/>; Id, которого там нет, — ошибка в журнал,
    /// группа пропускается. Множители врагов не трогает: их ставит заход (<see cref="SetDifficulty"/>).
    /// </summary>
    // Своё имя, а не перегрузка StartWave: Godot регистрирует для вызова по имени только одну перегрузку.
    public void StartEncounter(EncounterSpec encounter, IReadOnlyDictionary<string, PackedScene> enemyScenes, float warningTime)
    {
        Stop();
        _elapsed = 0;
        _warningTime = warningTime;
        _lastSpawnAt.Clear();

        foreach (EncounterGroup group in encounter.Groups)
        {
            if (!enemyScenes.TryGetValue(group.EnemyId, out PackedScene? scene) || scene == null)
            {
                GD.PushError($"{Name}: нет сцены врага {group.EnemyId}, группа из {group.Count} пропущена.");
                continue;
            }

            for (int i = 0; i < group.Count; i++)
                _pending.Add(new PendingWarning(group.StartDelay + (double)i * group.SpawnInterval, scene));
        }

        var sorted = _pending.OrderBy(p => p.WarnAt).ToList();
        _pending.Clear();
        _pending.AddRange(sorted);
    }

    /// <summary>
    /// Отменяет все ждущие показы и появления (и призыв), удаляет маркеры. Уже появившихся врагов не трогает.
    /// После Stop ничего не появляется, пока не вызван StartWave или не пришла новая просьба о призыве.
    /// </summary>
    public void Stop()
    {
        foreach (WaitingSpawn waiting in _waiting)
        {
            if (IsInstanceValid(waiting.Marker))
                waiting.Marker.QueueFree();
        }
        _waiting.Clear();
        _pending.Clear();

        foreach (WaitingSummon summon in _waitingSummons)
        {
            if (IsInstanceValid(summon.Marker))
                summon.Marker.QueueFree();
        }
        _waitingSummons.Clear();
        _summonGeneration++;
    }

    public override void _ExitTree()
    {
        // Враги живут меньше спаунера, но подписка += хранится в них: снимаем её сами, чтобы просьба
        // врага, пережившего спаунер, не позвала удалённый объект.
        foreach (Enemy source in _summonSources)
        {
            if (IsInstanceValid(source))
                source.SummonRequested -= OnSummonRequested;
        }
        _summonSources.Clear();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_pending.Count == 0 && _waiting.Count == 0 && _waitingSummons.Count == 0)
            return;

        _elapsed += delta;

        ShowDueMarkers();
        SpawnDueEnemies();
        SpawnDueSummons();
    }

    private void ShowDueMarkers()
    {
        // Показы идут строго по очереди: если для головы очереди нет свободной точки, следующие тоже ждут,
        // иначе поздний враг обогнал бы ранний.
        while (_pending.Count > 0 && _pending[0].WarnAt <= _elapsed)
        {
            Node3D? point = PickFreePoint();
            if (point == null)
                return;

            PendingWarning next = _pending[0];
            _pending.RemoveAt(0);
            ShowMarker(point, next.EnemyScene);
        }
    }

    private void ShowMarker(Node3D point, PackedScene enemyScene)
    {
        var marker = _markerScene!.Instantiate<Node3D>();
        // Позиция в системе спаунера: до AddChild GlobalPosition у маркера не задать, он ещё не в дереве.
        marker.Position = ToLocal(point.GlobalPosition);
        AddChild(marker, forceReadableName: true);

        _waiting.Add(new WaitingSpawn
        {
            Point = point,
            Marker = marker,
            SpawnAt = _elapsed + _warningTime,
            EnemyScene = enemyScene,
        });

        EmitSignalSpawnWarned(point.GlobalPosition);
    }

    private void SpawnDueEnemies()
    {
        // Готовых копируем в отдельный список в порядке показа маркеров: обработчик EnemySpawned
        // может вызвать Stop и очистить _waiting посреди обхода. FindAll — как std::copy_if в новый вектор.
        List<WaitingSpawn> due = _waiting.FindAll(w => w.SpawnAt <= _elapsed);

        foreach (WaitingSpawn waiting in due)
        {
            // Stop из обработчика прошлого появления уже убрал этого из очереди: он не появляется.
            if (!_waiting.Remove(waiting))
                continue;

            if (IsInstanceValid(waiting.Marker))
                waiting.Marker.QueueFree();

            _lastSpawnAt[waiting.Point] = _elapsed;
            SpawnEnemy(waiting.Point, waiting.EnemyScene);
        }
    }

    private void SpawnEnemy(Node3D point, PackedScene enemyScene)
    {
        // Instantiate<T> создаёт копию сцены и приводит корень к типу, как static_cast после new в C++.
        // Тип корня проверил RunController перед стартом захода.
        var enemy = enemyScene.Instantiate<Enemy>();
        AddEnemy(enemy, point.GlobalPosition);
    }

    // Общий конец появления: позиция, цель, ступень, подписка на призыв, в дерево, сигнал.
    private void AddEnemy(Enemy enemy, Vector3 globalPosition)
    {
        // Position — координата относительно родителя, а точка дана в мировых: переводим в систему enemiesRoot.
        enemy.Position = _enemiesRoot!.ToLocal(globalPosition);
        enemy.Setup(_target!);
        // До AddChild: враг войдёт в дерево уже с умноженным полным здоровьем, HealthChanged не покажет старое число.
        enemy.SetDifficulty(EnemyHealthMultiplier, EnemyDamageMultiplier);
        // Просить призыв может любой враг (в игре — босс). Удалённых из списка вычищаем, чтобы он не рос.
        _summonSources.RemoveAll(source => !IsInstanceValid(source));
        enemy.SummonRequested += OnSummonRequested;
        _summonSources.Add(enemy);
        // forceReadableName: имена SkeletonMinion2, SkeletonMinion3 вместо служебных @CharacterBody3D@N.
        _enemiesRoot.AddChild(enemy, forceReadableName: true);

        EmitSignalEnemySpawned(enemy);
    }

    // ---------- Призыв ----------

    // Просьба врага о призыве (Enemy.SummonRequested): count врагов из scene по кругу радиуса radius вокруг center.
    private void OnSummonRequested(PackedScene scene, int count, Vector3 center, float radius)
    {
        if (scene == null)
        {
            GD.PushWarning($"{Name}: просьба о призыве без сцены, пропущена.");
            return;
        }

        int allowed = Mathf.Min(count, _maxAliveSummoned - SummonedReserved);
        for (int i = 0; i < allowed; i++)
        {
            float angle = Mathf.Tau * i / allowed;
            Vector3 position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            // Считаем сразу, а не при показе: две просьбы в одном кадре не обойдут лимит.
            _summonsDeferred++;
            // Отложенный вызов метода этого узла, а не лямбды: если спаунер удалят до конца кадра,
            // движок просто не позовёт метод удалённого узла. С лямбдой в боях ботов бывало «Handle is not initialized».
            CallDeferred(MethodName.ShowSummonMarker, scene, position, _summonGeneration);
        }
    }

    private void ShowSummonMarker(PackedScene scene, Vector3 position, int generation)
    {
        _summonsDeferred--;
        // Между просьбой и концом кадра был Stop (поражение): место не показываем.
        if (generation != _summonGeneration || _markerScene == null)
        {
            if (PendingSummons == 0)
                EmitSignalSummonsSettled();
            return;
        }

        // Точка на кольце может оказаться в стене или за краем: ставим в ближайшую точку сетки. Сетка лежит выше пола,
        // поэтому высоту оставляем от просьбы (кольцо на полу).
        Vector3 onMesh = NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap, position);
        onMesh.Y = position.Y;

        var marker = _markerScene.Instantiate<Node3D>();
        marker.Position = ToLocal(onMesh);
        AddChild(marker, forceReadableName: true);

        _waitingSummons.Add(new WaitingSummon
        {
            Marker = marker,
            SpawnAt = _elapsed + _warningTime,
            EnemyScene = scene,
            Position = onMesh,
        });

        EmitSignalSpawnWarned(onMesh);
    }

    private void SpawnDueSummons()
    {
        // Копия, как в SpawnDueEnemies: обработчик EnemySpawned может вызвать Stop посреди обхода.
        List<WaitingSummon> due = _waitingSummons.FindAll(w => w.SpawnAt <= _elapsed);

        foreach (WaitingSummon summon in due)
        {
            if (!_waitingSummons.Remove(summon))
                continue;

            if (IsInstanceValid(summon.Marker))
                summon.Marker.QueueFree();

            Node node = summon.EnemyScene.Instantiate();
            if (node is not Enemy enemy)
            {
                GD.PushError($"{Name}: корень сцены призыва {summon.EnemyScene.ResourcePath} не Enemy.");
                // Узел не попал в дерево, его никто не удалит: освобождаем сразу, как delete в C++.
                node.Free();
                continue;
            }

            // В список до сигнала: обработчик EnemySpawned уже видит IsSummoned.
            _summoned.Add(enemy);
            AddEnemy(enemy, summon.Position);
        }

        // Сигнал после появления: если призванный уже в волне, волна не кончится; если создать не удалось — кончится.
        if (due.Count > 0 && PendingSummons == 0)
            EmitSignalSummonsSettled();
    }

    // Мёртвые и удалённые призванные лимит не занимают.
    private void PruneSummoned()
    {
        // RemoveWhere — удалить из множества всё, что подходит под условие, как std::erase_if в C++20.
        _summoned.RemoveWhere(enemy => !IsInstanceValid(enemy) || enemy.IsDead);
    }

    // Свободная точка: нет ждущего маркера и враг появлялся в ней не позже чем _pointCooldown назад.
    // Сначала случайная среди дальних от цели. Дальних свободных нет — запасной выбор: самая дальняя от цели
    // из ближних (шаг 14, «Правила комнат»), а не случайная: в тесной комнате враг не появится у героя под ногами.
    // null — свободных нет.
    private Node3D? PickFreePoint()
    {
        if (_spawnPoints == null)
            return null;

        _farFree.Clear();
        _nearFree.Clear();

        bool hasTarget = _target != null && IsInstanceValid(_target);
        Vector3 targetPosition = hasTarget ? _target!.GlobalPosition : Vector3.Zero;
        float minDistanceSquared = _minDistanceToTarget * _minDistanceToTarget;

        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is not Node3D point || !IsPointFree(point))
                continue;

            Vector3 offset = point.GlobalPosition - targetPosition;
            offset.Y = 0f;
            if (!hasTarget || offset.LengthSquared() >= minDistanceSquared)
                _farFree.Add(point);
            else
                _nearFree.Add(point);
        }

        if (_farFree.Count > 0)
            return _farFree[_rng.RandiRange(0, _farFree.Count - 1)];
        if (_nearFree.Count == 0)
            return null;

        Node3D farthest = _nearFree[0];
        float farthestSquared = -1f;
        foreach (Node3D point in _nearFree)
        {
            Vector3 offset = point.GlobalPosition - targetPosition;
            offset.Y = 0f;
            if (offset.LengthSquared() > farthestSquared)
            {
                farthestSquared = offset.LengthSquared();
                farthest = point;
            }
        }
        return farthest;
    }

    private bool IsPointFree(Node3D point)
    {
        foreach (WaitingSpawn waiting in _waiting)
        {
            if (waiting.Point == point)
                return false;
        }

        // TryGetValue — поиск в словаре с выходным параметром, как find() в std::unordered_map.
        return !_lastSpawnAt.TryGetValue(point, out double spawnedAt) || _elapsed - spawnedAt >= _pointCooldown;
    }
}
