using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Наводящийся снаряд: летит по горизонтали на высоте выпуска и доворачивает к ближайшей живой цели
/// не быстрее TurnSpeed. Цель — зона получения урона на слоях маски целей (TargetHurtboxMask) в радиусе
/// поиска и в конусе перед снарядом; классов врагов снаряд не знает. Без цели летит прямо.
/// Стены, дальность по траектории, одна цель и время жизни — из базового Projectile.
/// Числа наведения задаёт оружие вызовом SetHoming после запуска.
/// </summary>
public partial class HomingProjectile : Projectile
{
    // Сколько зон получения урона берёт запрос поиска за кадр. Больше — дороже, а целей рядом десятки.
    [Export] private int _maxSeekResults = 32;

    private float _turnSpeed;
    private float _seekRadius;
    private float _seekCos = -1f;

    // Цель, к которой снаряд поворачивает. Может быть удалена движком в любой момент (враг умер и исчез):
    // поэтому каждый кадр проверяется IsInstanceValid, а не просто на null.
    private HurtboxComponent? _target;

    // Форма запроса поиска: одна на снаряд, радиус меняет SetHoming.
    private readonly SphereShape3D _seekShape = new();
    private readonly PhysicsShapeQueryParameters3D _seekQuery = new();

    /// <summary>Цель наведения сейчас; null — летит прямо. Для проверок.</summary>
    public HurtboxComponent? Target => _target != null && IsInstanceValid(_target) ? _target : null;

    /// <summary>
    /// Задаёт наведение: скорость поворота (рад/с), радиус поиска (м) и половину угла конуса поиска (градусы).
    /// Звать после Launch, до ближайшего физического кадра. Без вызова снаряд летит прямо.
    /// </summary>
    public void SetHoming(float turnSpeed, float seekRadius, float seekAngleDegrees)
    {
        _turnSpeed = Mathf.Max(turnSpeed, 0f);
        _seekRadius = Mathf.Max(seekRadius, 0f);
        _seekCos = Mathf.Cos(Mathf.DegToRad(Mathf.Clamp(seekAngleDegrees, 0f, 180f)));
        _seekShape.Radius = Mathf.Max(_seekRadius, 0.01f);
    }

    public override void Launch(ProjectileLaunch launch)
    {
        // Полёт горизонтальный: наклонное направление запуска выравнивается по плоскости XZ.
        Vector3 flat = new(launch.Direction.X, 0f, launch.Direction.Z);
        // with — копия неизменяемой записи с заменой поля, как конструктор копирования с одной правкой в C++.
        base.Launch(flat.IsZeroApprox() ? launch : launch with { Direction = flat });
    }

    protected override Vector3 ComputeVelocity(float dt)
    {
        if (_turnSpeed <= 0f || _seekRadius <= 0f)
            return Direction * Speed;

        if (!IsAlive(_target))
            _target = FindTarget();

        if (_target == null)
            return Direction * Speed;

        Vector3 toTarget = _target.GlobalPosition - GlobalPosition;
        toTarget.Y = 0f;
        if (toTarget.IsZeroApprox())
            return Direction * Speed;

        // Поворот только вокруг вертикали и не больше TurnSpeed × dt за кадр.
        Vector3 flat = new Vector3(Direction.X, 0f, Direction.Z).Normalized();
        float angle = flat.SignedAngleTo(toTarget.Normalized(), Vector3.Up);
        float maxStep = _turnSpeed * dt;
        float step = Mathf.Clamp(angle, -maxStep, maxStep);
        return flat.Rotated(Vector3.Up, step) * Speed;
    }

    // Живая цель: узел не удалён и зона видна зонам атаки. Враг на смерти выключает Monitorable у своей зоны,
    // и зоны атаки его тоже больше не видят.
    private static bool IsAlive(HurtboxComponent? hurtbox)
    {
        return hurtbox != null && IsInstanceValid(hurtbox) && hurtbox.IsInsideTree() && hurtbox.Monitorable;
    }

    // Ближайшая живая зона цели в радиусе поиска и в конусе перед снарядом; расстояние — по горизонтали.
    private HurtboxComponent? FindTarget()
    {
        _seekQuery.Shape = _seekShape;
        _seekQuery.Transform = new Transform3D(Basis.Identity, GlobalPosition);
        _seekQuery.CollisionMask = TargetHurtboxMask;
        _seekQuery.CollideWithAreas = true;
        _seekQuery.CollideWithBodies = false;

        // Godot.Collections.Array<Dictionary> — массив движка; каждый словарь описывает одно пересечение.
        var hits = GetWorld3D().DirectSpaceState.IntersectShape(_seekQuery, _maxSeekResults);

        Vector3 forward = new Vector3(Direction.X, 0f, Direction.Z).Normalized();
        HurtboxComponent? best = null;
        float bestDistance = float.MaxValue;
        foreach (Godot.Collections.Dictionary hit in hits)
        {
            if (hit["collider"].AsGodotObject() is not HurtboxComponent hurtbox || !IsAlive(hurtbox))
                continue;

            Vector3 toTarget = hurtbox.GlobalPosition - GlobalPosition;
            toTarget.Y = 0f;
            float distance = toTarget.Length();
            if (distance > _seekRadius || distance >= bestDistance)
                continue;
            // Цель прямо в точке снаряда годится при любом конусе; иначе — только перед ним.
            if (distance > 0.001f && forward.Dot(toTarget / distance) < _seekCos)
                continue;

            best = hurtbox;
            bestDistance = distance;
        }
        return best;
    }
}
