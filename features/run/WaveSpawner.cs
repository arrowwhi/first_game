using System.Collections.Generic;
using System.Linq;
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

    private Node3D? _target;
    private Node3D? _enemiesRoot;
    private Node3D? _spawnPoints;
    private double _elapsed;
    private float _warningTime;

    /// <summary>Сцена маркера, которой спаунер будет пользоваться (заданная или запасная). Пусто, если её нет.</summary>
    public PackedScene? MarkerScene => _markerScene;

    /// <summary>Сколько врагов ещё не появилось: ждут показа маркера или самого появления.</summary>
    public int PendingCount => _pending.Count + _waiting.Count;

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
    /// Отменяет все ждущие показы и появления, удаляет маркеры. Уже появившихся врагов не трогает.
    /// После Stop ничего не появляется, пока не вызван StartWave.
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
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_pending.Count == 0 && _waiting.Count == 0)
            return;

        _elapsed += delta;

        ShowDueMarkers();
        SpawnDueEnemies();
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
        // Position — координата относительно родителя, а точка дана в мировых: переводим в систему enemiesRoot.
        enemy.Position = _enemiesRoot!.ToLocal(point.GlobalPosition);
        enemy.Setup(_target!);
        // forceReadableName: имена SkeletonMinion2, SkeletonMinion3 вместо служебных @CharacterBody3D@N.
        _enemiesRoot.AddChild(enemy, forceReadableName: true);

        EmitSignalEnemySpawned(enemy);
    }

    // Свободная точка: нет ждущего маркера и враг появлялся в ней не позже чем _pointCooldown назад.
    // Сначала среди дальних от цели, потом среди ближних. null — свободных нет.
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

        List<Node3D> pool = _farFree.Count > 0 ? _farFree : _nearFree;
        if (pool.Count == 0)
            return null;

        return pool[_rng.RandiRange(0, pool.Count - 1)];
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
