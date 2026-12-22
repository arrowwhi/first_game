using Game.Shared;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Тестовая сцена врагов: запекает навигационную сетку, ставит врагов в точки появления и натравливает на мишень.
/// По ЛКМ (действие attack) бьёт врага под курсором от имени мишени. Исполняет просьбы о призыве
/// (Enemy.SummonRequested) так же, как это будет делать заход. В игру не входит.
/// </summary>
public partial class EnemySandbox : Node3D
{
    [Export] private PackedScene _enemyScene = null!;
    [Export] private Node3D _target = null!;
    [Export] private NavigationRegion3D _navigationRegion = null!;

    /// <summary>Узел, чьи дочерние Node3D — точки появления.</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>Создавать нового врага из обработчика Died: проверка создания узлов изнутри сигналов физики.</summary>
    [Export] private bool _respawnOnDeath = true;

    /// <summary>Урон по врагу за щелчок мышью.</summary>
    [Export] private float _clickDamage = 10f;

    /// <summary>
    /// Сколько врагов создать при старте. 0 — по одному в каждой точке появления. Больше — по кругу точек,
    /// со сдвигом, чтобы не стояли друг в друге: например, 20 для проверки толпы.
    /// </summary>
    [Export] private int _startCount;

    /// <summary>Шаг сдвига врагов, поставленных в одну точку при _startCount больше числа точек, м.</summary>
    [Export] private float _crowdSpacing = 1.2f;

    private int _nextSpawn;
    private Vector2? _pendingClick;

    public override void _Ready()
    {
        // Запекание в главном потоке (onThread: false): сетка готова сразу, в том числе без окна.
        // Враги ждут первой синхронизации карты сами (см. Enemy.IsNavigationReady).
        _navigationRegion.BakeNavigationMesh(onThread: false);

        var points = new System.Collections.Generic.List<Node3D>();
        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is Node3D point)
                points.Add(point);
        }
        if (points.Count == 0)
            return;

        int count = _startCount > 0 ? _startCount : points.Count;
        for (int i = 0; i < count; i++)
        {
            // i-й враг — в точку i по кругу. Круги после первого сдвигаются по Z попеременно назад и вперёд:
            // 0, −1, +1, −2, +2… шагов _crowdSpacing.
            int round = i / points.Count;
            int step = (round + 1) / 2;
            float sign = round % 2 == 1 ? -1f : 1f;
            Vector3 offset = new Vector3(0f, 0f, sign * step * _crowdSpacing);
            Spawn(points[i % points.Count].GlobalPosition + offset);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(InputActions.Attack) && @event is InputEventMouseButton click)
            _pendingClick = click.Position;
    }

    public override void _PhysicsProcess(double delta)
    {
        // Луч в физический мир пускаем на шаге физики: там состояние пространства согласовано.
        if (_pendingClick is Vector2 screenPoint)
        {
            _pendingClick = null;
            HitUnderCursor(screenPoint);
        }
    }

    private void Spawn(Vector3 position)
    {
        // Instantiate<T> создаёт копию сцены и приводит корень к типу, как static_cast после new в C++.
        var enemy = _enemyScene.Instantiate<Enemy>();
        enemy.Position = position;
        enemy.Setup(_target);
        // Враг живёт меньше сцены-песочницы, поэтому отписка не нужна: связь пропадёт вместе с ним.
        enemy.Died += OnEnemyDied;
        enemy.SummonRequested += OnSummonRequested;
        // forceReadableName: копии получают имена SkeletonMinion2, SkeletonMinion3 вместо служебных @CharacterBody3D@N.
        AddChild(enemy, forceReadableName: true);
    }

    private void OnEnemyDied()
    {
        if (!_respawnOnDeath)
            return;

        // Новый враг появляется по кругу в следующей точке.
        Godot.Collections.Array<Node> points = _spawnPoints.GetChildren();
        if (points.Count == 0)
            return;

        var point = (Node3D)points[_nextSpawn % points.Count];
        _nextSpawn++;
        Spawn(point.GlobalPosition);
    }

    // Тот же контракт, что должен исполнять заход: count врагов из scene по кругу радиуса radius вокруг center,
    // с той же целью, точки приведены к сетке. Отложенно: просьба может прийти из обработчика сигнала физики.
    private void OnSummonRequested(PackedScene scene, int count, Vector3 center, float radius)
    {
        if (scene == null)
        {
            GD.PushWarning($"{Name}: просьба о призыве без сцены, пропущена.");
            return;
        }

        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * i / count;
            Vector3 position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            Callable.From(() => SpawnSummoned(scene, position)).CallDeferred();
        }
    }

    private void SpawnSummoned(PackedScene scene, Vector3 position)
    {
        Node node = scene.Instantiate();
        if (node is not Enemy enemy)
        {
            GD.PushError($"{Name}: корень сцены призыва {scene.ResourcePath} не Enemy.");
            // Узел не попал в дерево, его никто не удалит: освобождаем сразу, как delete в C++.
            node.Free();
            return;
        }

        // Точка на кольце может оказаться в стене или за краем: ставим в ближайшую точку сетки.
        Vector3 onMesh = NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap, position);
        enemy.Position = ToLocal(onMesh);
        enemy.Setup(_target);
        // На Died призванного не подписываемся: при _respawnOnDeath его смерть не должна порождать нового врага,
        // иначе каждый призыв навсегда увеличивал бы толпу.
        enemy.SummonRequested += OnSummonRequested;
        AddChild(enemy, forceReadableName: true);
    }

    private void HitUnderCursor(Vector2 screenPoint)
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera == null)
            return;

        Vector3 from = camera.ProjectRayOrigin(screenPoint);
        Vector3 to = from + camera.ProjectRayNormal(screenPoint) * 100f;
        var query = PhysicsRayQueryParameters3D.Create(from, to, Layers.EnemyHurtbox);
        query.CollideWithAreas = true;
        query.CollideWithBodies = false;

        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0)
            return;

        if (hit["collider"].As<GodotObject>() is HurtboxComponent hurtbox)
            hurtbox.TakeHit(_clickDamage, _target.GlobalPosition);
    }
}
