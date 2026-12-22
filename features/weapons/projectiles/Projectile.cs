using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Снаряд: летит прямо (или как велит наследник через ComputeVelocity), бьёт одну цель дочерней зоной атаки
/// и исчезает о стену, по дальности или по времени жизни. Годится и герою, и врагам: кого бить, задаёт маска целей.
/// Запускается методом Launch после добавления в дерево.
/// </summary>
// Корень — Node3D, а не Area3D: снаряд двигается сам, а бьёт обычным HitboxComponent, как меч,
// и зона атаки не дублируется. Двигать узел вручную, а не телом физики, проще: столкновений с миром
// у снаряда нет, есть только луч до стены.
public partial class Projectile : Node3D
{
    /// <summary>Урон нанесён цели. После него снаряд удаляется.</summary>
    [Signal] public delegate void HitEventHandler(HurtboxComponent target, float damage, bool isCritical);

    /// <summary>Снаряд исчез без попадания: о стену, по дальности или по времени жизни.</summary>
    [Signal] public delegate void ExpiredEventHandler();

    /// <summary>
    /// Удар снаряда целиком поглотил щит цели: урона нет, Hit не приходит, Expired тоже. После него снаряд
    /// удаляется в точке попадания, как после Hit. absorbed — сколько поглощено.
    /// </summary>
    [Signal] public delegate void AbsorbedEventHandler(HurtboxComponent target, float absorbed);

    [Export] private HitboxComponent _hitbox = null!;

    /// <summary>Страховка: через столько секунд полёта снаряд исчезает, даже если дальность не пройдена.</summary>
    [Export] private float _maxLifetime = 10f;

    // Зоны целей, к которым снаряд уже подлетал по лучу: луч их больше не видит, снаряд пролетает насквозь
    // (цель мертва и удара не было). Array<Rid> — массив движка, его принимает запрос луча.
    private readonly Godot.Collections.Array<Rid> _passedHurtboxes = new();

    private float _lifetime;
    private bool _launched;
    private bool _finished;

    /// <summary>Направление полёта, длина 1. Наследник может поворачивать его в ComputeVelocity.</summary>
    public Vector3 Direction { get; protected set; } = Vector3.Forward;

    /// <summary>Скорость, м/с.</summary>
    public float Speed { get; set; }

    /// <summary>Наибольший путь, м.</summary>
    public float MaxRange { get; private set; }

    /// <summary>Пройденный путь, м (по траектории, не по прямой от старта).</summary>
    public float Traveled { get; private set; }

    /// <summary>Маска зон получения урона, которые бьёт снаряд.</summary>
    public uint TargetHurtboxMask { get; private set; }

    /// <summary>Снаряд попал или исчез и ждёт удаления.</summary>
    public bool IsFinished => _finished;

    /// <summary>Зона атаки снаряда: наследнику, если нужно поменять её форму или числа.</summary>
    protected HitboxComponent Hitbox => _hitbox;

    public override void _Ready()
    {
        // Один снаряд — одна цель: зона выключается на первом нанесённом ударе.
        _hitbox.MaxTargets = 1;
        // Зона — дочерний узел и живёт столько же: отписка не нужна.
        _hitbox.HitLanded += OnHitLanded;
        _hitbox.HitAbsorbed += OnHitAbsorbed;
        // До Launch снаряд не летит.
        SetPhysicsProcess(false);
    }

    /// <summary>
    /// Запускает снаряд: ставит в начальную точку, поворачивает по направлению, передаёт числа урона в зону атаки
    /// и включает её. Звать после добавления в дерево и один раз.
    /// </summary>
    public virtual void Launch(ProjectileLaunch launch)
    {
        if (!IsInsideTree())
        {
            GD.PushError($"{Name}: Launch до добавления в дерево. Сначала AddChild, потом Launch.");
            return;
        }
        if (_launched)
        {
            GD.PushError($"{Name}: повторный Launch, снаряд уже летит.");
            return;
        }
        if (launch.Direction.IsZeroApprox())
        {
            GD.PushError($"{Name}: нулевое направление запуска, снаряд удалён.");
            Finish(hit: false);
            return;
        }

        _launched = true;
        GlobalPosition = launch.Position;
        Direction = launch.Direction.Normalized();
        Speed = launch.Speed;
        MaxRange = launch.MaxRange;
        TargetHurtboxMask = launch.TargetHurtboxMask;
        FaceDirection();

        _hitbox.Damage = launch.Damage;
        if (launch.WeaponType is { } weaponType)
            _hitbox.WeaponType = weaponType;
        _hitbox.AttackerStats = launch.AttackerStats;
        if (launch.CombatRules != null)
            _hitbox.CombatRules = launch.CombatRules;
        if (launch.CritRandom != null)
            _hitbox.SetCritRandom(launch.CritRandom);
        _hitbox.CollisionMask = launch.TargetHurtboxMask;
        _hitbox.Activate();

        SetPhysicsProcess(true);
    }

    /// <summary>
    /// Скорость на этот кадр, м/с. Базовый снаряд летит прямо: Direction × Speed.
    /// Наводящийся снаряд переопределяет: поворачивает Direction к цели и возвращает новую скорость.
    /// Направление полёта после кадра снаряд берёт из возвращённой скорости.
    /// </summary>
    protected virtual Vector3 ComputeVelocity(float dt) => Direction * Speed;

    // Порядок кадра: время жизни → скорость → шаг, урезанный по дальности → луч по стенам и по зонам целей
    // на отрезке шага → перемещение. Сам удар приходит от зоны атаки в начале следующего физического кадра
    // (сигналы зон движок рассылает до _PhysicsProcess).
    public override void _PhysicsProcess(double delta)
    {
        if (_finished)
            return;

        float dt = (float)delta;
        _lifetime += dt;
        if (_lifetime >= _maxLifetime)
        {
            Finish(hit: false);
            return;
        }

        Vector3 velocity = ComputeVelocity(dt);
        if (!velocity.IsZeroApprox())
            Direction = velocity.Normalized();

        float stepLength = velocity.Length() * dt;
        float rangeLeft = MaxRange - Traveled;
        bool reachesRange = stepLength >= rangeLeft;
        if (reachesRange)
            stepLength = Mathf.Max(rangeLeft, 0f);

        Vector3 from = GlobalPosition;
        Vector3 to = from + Direction * stepLength;

        // Стена ближе цели — снаряд гаснет о стену, цель за ней не задета.
        float wallDistance = CastWorld(from, to, out Vector3 wallPoint);
        float targetDistance = CastTargets(from, to, out Vector3 targetPoint, out Rid targetRid);

        if (wallDistance >= 0f && (targetDistance < 0f || wallDistance <= targetDistance))
        {
            MoveTo(wallPoint, wallDistance);
            Finish(hit: false);
            return;
        }

        if (targetDistance >= 0f)
        {
            // Быстрый снаряд за кадр может пролететь зону цели насквозь, и зона атаки её не заметит.
            // Поэтому снаряд останавливается на краю зоны цели: на следующем шаге физики зоны пересекутся.
            // Если удара не будет (цель мертва), зона в списке исключений и луч её больше не видит.
            _passedHurtboxes.Add(targetRid);
            MoveTo(targetPoint, targetDistance);
            return;
        }

        MoveTo(to, stepLength);
        if (reachesRange)
            Finish(hit: false);
    }

    private void MoveTo(Vector3 point, float distance)
    {
        GlobalPosition = point;
        Traveled += distance;
        FaceDirection();
    }

    // Возвращает расстояние до стены (тело на слое World) на отрезке или −1, если стены нет.
    private float CastWorld(Vector3 from, Vector3 to, out Vector3 point)
    {
        var query = PhysicsRayQueryParameters3D.Create(from, to, Layers.World);
        query.CollideWithBodies = true;
        query.CollideWithAreas = false;
        // Снаряд, родившийся внутри стены (стрелок вплотную к ней), видит её на нулевом расстоянии и гаснет сразу.
        query.HitFromInside = true;
        return Cast(query, from, out point, out _);
    }

    // Возвращает расстояние до первой зоны цели (зона на слоях маски целей) на отрезке или −1.
    private float CastTargets(Vector3 from, Vector3 to, out Vector3 point, out Rid rid)
    {
        var query = PhysicsRayQueryParameters3D.Create(from, to, TargetHurtboxMask, _passedHurtboxes);
        query.CollideWithBodies = false;
        query.CollideWithAreas = true;
        // Снаряд, родившийся внутри зоны цели (выстрел в упор), видит её на нулевом расстоянии и не улетает из неё.
        query.HitFromInside = true;
        return Cast(query, from, out point, out rid);
    }

    // out-параметр — как выходной параметр по ссылке в C++ (T&): метод обязан его записать.
    private float Cast(PhysicsRayQueryParameters3D query, Vector3 from, out Vector3 point, out Rid rid)
    {
        point = Vector3.Zero;
        rid = default;
        if (from.IsEqualApprox(query.To))
            return -1f;

        Godot.Collections.Dictionary result = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (result.Count == 0)
            return -1f;

        point = result["position"].AsVector3();
        rid = result["rid"].AsRid();
        return from.DistanceTo(point);
    }

    // Перед снаряда — локальная −Z, как у всех узлов Godot.
    private void FaceDirection()
    {
        // LookAt не умеет смотреть вдоль «вверх»: для вертикального полёта берём другую опорную ось.
        Vector3 up = Mathf.Abs(Direction.Dot(Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
        GlobalBasis = Basis.LookingAt(Direction, up);
    }

    private void OnHitLanded(HurtboxComponent target, float damage, bool isCritical)
    {
        if (_finished)
            return;

        EmitSignalHit(target, damage, isCritical);
        Finish(hit: true);
    }

    // Щит цели принял снаряд: он гаснет о щит, а не летит сквозь цель дальше.
    private void OnHitAbsorbed(HurtboxComponent target, float absorbed)
    {
        if (_finished)
            return;

        EmitSignalAbsorbed(target, absorbed);
        Finish(hit: true);
    }

    private void Finish(bool hit)
    {
        if (_finished)
            return;

        _finished = true;
        // Выключение сразу: удаление узла наступит только в конце кадра, а зона не должна бить до него.
        _hitbox.Deactivate();
        SetPhysicsProcess(false);
        if (!hit)
            EmitSignalExpired();
        QueueFree();
    }
}
