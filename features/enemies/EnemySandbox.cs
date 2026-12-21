using Game.Shared;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Тестовая сцена врагов: запекает навигационную сетку, ставит врагов в точки появления и натравливает на мишень.
/// По ЛКМ (действие attack) бьёт врага под курсором от имени мишени. В игру не входит.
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

    private int _nextSpawn;
    private Vector2? _pendingClick;

    public override void _Ready()
    {
        // Запекание в главном потоке (onThread: false): сетка готова сразу, в том числе без окна.
        // Враги ждут первой синхронизации карты сами (см. Enemy.IsNavigationReady).
        _navigationRegion.BakeNavigationMesh(onThread: false);

        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is Node3D point)
                Spawn(point.GlobalPosition);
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
