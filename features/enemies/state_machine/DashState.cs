using Game.Shared;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Рывок на цель в три фазы.
/// Подготовка: враг стоит, доворачивается к цели, на полу видна полоса от врага к цели длиной будущего броска.
/// Бросок: по прямой в точку, где цель была в конце подготовки; направление в полёте не меняется, поэтому
/// от рывка уходят шагом в сторону. Зона удара броска включена один раз на весь бросок и бьёт каждую цель
/// не больше одного раза. Бросок кончается у запомненной точки (но не дальше DashMaxRange), о стену или когда
/// враг упёрся (в тело цели, в соседа).
/// Пауза: враг стоит, это окно для ответного удара. Потом <see cref="_next"/>.
/// Числа — из Enemy.Def через <see cref="IDashDef"/>. Попадание рывок не сбивает ни в одной фазе.
/// </summary>
[GlobalClass]
public partial class DashState : EnemyState
{
    public enum DashPhase { Windup, Dash, Recovery }

    /// <summary>
    /// Шаг 12: начался бросок (подготовка кончилась); <paramref name="position"/> — где стоит враг. Для звука рывка:
    /// слушатель захода (RunSounds) находит состояние у появившегося врага и подписывается.
    /// </summary>
    [Signal] public delegate void DashStartedEventHandler(Vector3 position);

    /// <summary>Куда после паузы. Обычно своё состояние погони (DashChase).</summary>
    [Export] private EnemyState _next = null!;

    /// <summary>Зона удара броска: свой HitboxComponent врага, не зона обычного удара. Урон пишется из DashDamage.</summary>
    [Export] private HitboxComponent _hitbox = null!;

    /// <summary>
    /// Подсказка на полу: узел с top_level (не движется вместе с врагом), сетка длиной 1 м по локальной Z.
    /// Состояние ставит его от врага к цели и растягивает по Z на длину броска. Пусто — без подсказки.
    /// </summary>
    [Export] private Node3D? _telegraph;

    [ExportGroup("Анимации")]
    [Export] private StringName _windupAnimation = "Block";
    [Export] private StringName _dashAnimation = "Running_A";
    [Export] private float _dashAnimationSpeed = 1.8f;

    /// <summary>Клип паузы. Пусто — стойка врага (Enemy.IdleAnimation).</summary>
    [Export] private StringName _recoveryAnimation = new();

    /// <summary>Высота подсказки над полом, м: чуть выше нуля, чтобы не мерцала вместе с полом.</summary>
    [ExportGroup("Подсказка")]
    [Export] private float _telegraphHeight = 0.03f;

    /// <summary>Высота луча проверки прямой видимости над ногами врага и цели, м.</summary>
    [ExportGroup("Остановка")]
    [Export] private float _lineOfSightHeight = 1f;

    /// <summary>
    /// Бросок считается упёршимся, если за кадр враг продвинулся вдоль броска меньше этой доли
    /// от DashSpeed × кадр (тело цели, сосед).
    /// </summary>
    [Export] private float _stallFraction = 0.3f;

    /// <summary>
    /// Столкновение со стеной останавливает бросок, если нормаль стены смотрит навстречу броску
    /// сильнее этого (косинус угла). Касание стены вскользь бросок не останавливает.
    /// </summary>
    [Export] private float _wallFacingDot = 0.1f;

    /// <summary>Запас сверх расчётного времени броска, после которого он кончается в любом случае, с.</summary>
    [Export] private float _timeMargin = 0.5f;

    // До запомненной точки считается достигнутой с таким запасом, м.
    private const float ArriveEpsilon = 0.05f;

    // Нормаль с такой вертикальной частью — пол, а не стена.
    private const float FloorNormalY = 0.7f;

    private IDashDef? _def;
    private float _readyAt;
    private float _phaseTime;
    private Vector3 _start;
    private Vector3 _direction;
    private float _distance;
    private float _lastProgress;
    private int _dashFrames;

    /// <summary>Текущая фаза. Имеет смысл, пока враг в этом состоянии.</summary>
    public DashPhase Phase { get; private set; }

    /// <summary>Отсчёт после прошлого рывка прошёл.</summary>
    public bool IsReady => Enemy.Clock >= _readyAt;

    /// <summary>Точка, куда идёт бросок: задана с начала броска.</summary>
    public Vector3 DashPoint => _start + _direction * _distance;

    /// <summary>Как кончился последний бросок: «arrived», «wall», «stalled» или «timeout». Для проверок.</summary>
    public string LastStopReason { get; private set; } = "";

    public override bool CanBeInterruptedByHit => false;

    /// <summary>
    /// Можно ли начать рывок с этого расстояния до цели: отсчёт прошёл, расстояние в окне
    /// DashMinRange…DashMaxRange, между врагом и целью нет стены.
    /// </summary>
    public bool CanStart(float distanceToTarget)
    {
        if (_def == null || !IsReady)
            return false;
        if (distanceToTarget < _def.DashMinRange || distanceToTarget > _def.DashMaxRange)
            return false;
        return HasClearLine();
    }

    protected override void OnSetup()
    {
        // `is IDashDef def` — проверка типа с объявлением переменной, как dynamic_cast к интерфейсу в C++.
        if (Enemy.Def is IDashDef def)
            _def = def;
        else
            GD.PushError($"{Enemy.Name}: EnemyDef {Enemy.Def?.Id} не реализует IDashDef, рывка не будет.");

        if (_def != null)
            _hitbox.Damage = _def.DashDamage;
        HideTelegraph();
    }

    protected override void Enter()
    {
        Phase = DashPhase.Windup;
        _phaseTime = 0f;
        LastStopReason = "";
        // Отсчёт от начала подготовки: рывок, оборванный пропажей цели, тоже тратит его.
        _readyAt = Enemy.Clock + _def!.DashCooldown;
        Enemy.PlayAnimation(_windupAnimation, restart: true);
        if (_telegraph != null)
            _telegraph.Visible = true;
        UpdateTelegraph();
    }

    protected override void Exit()
    {
        // Выход по любой причине (конец, смерть, пропажа цели): зона выключена, подсказка скрыта.
        _hitbox.Deactivate();
        HideTelegraph();
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        float dt = (float)delta;
        _phaseTime += dt;

        switch (Phase)
        {
            case DashPhase.Windup:
                Enemy.FaceTarget(dt);
                if (_phaseTime < _def!.DashWindup)
                {
                    UpdateTelegraph();
                    break;
                }
                StartDash();
                // Бросок начинается в этом же кадре.
                if (StepDash(dt))
                    EndDash();
                break;

            case DashPhase.Dash:
                if (StepDash(dt))
                    EndDash();
                break;

            case DashPhase.Recovery:
                if (_phaseTime >= _def!.DashRecovery)
                    return _next;
                break;
        }

        return null;
    }

    private void StartDash()
    {
        // Цель жива: без живой цели машина уводит врага в покой раньше кадра состояния.
        Vector3 toPoint = Enemy.Target!.GlobalPosition - Enemy.GlobalPosition;
        toPoint.Y = 0f;
        float length = toPoint.Length();
        // Цель ровно в центре врага: бросок вперёд (перед — локальная −Z).
        _direction = length > 1e-3f ? toPoint / length : -Enemy.GlobalBasis.Z;
        _distance = Mathf.Min(length, _def!.DashMaxRange);
        _start = Enemy.GlobalPosition;
        _lastProgress = 0f;
        _dashFrames = 0;

        Phase = DashPhase.Dash;
        _phaseTime = 0f;
        HideTelegraph();
        _hitbox.Activate();
        Enemy.PlayAnimation(_dashAnimation, restart: true, speed: _dashAnimationSpeed);
        EmitSignalDashStarted(Enemy.GlobalPosition);
    }

    // Кадр броска: задаёт скорость или возвращает true, если бросок кончился.
    private bool StepDash(float dt)
    {
        _dashFrames++;
        float progress = (Enemy.GlobalPosition - _start).Dot(_direction);
        float speed = _def!.DashSpeed;

        // Позиция и столкновения — итог движения прошлого кадра; в первом кадре броска его ещё не было.
        string reason = "";
        if (progress >= _distance - ArriveEpsilon)
            reason = "arrived";
        else if (_dashFrames > 1 && HitWall())
            reason = "wall";
        else if (_dashFrames > 1 && progress - _lastProgress < _stallFraction * speed * dt)
            reason = "stalled";
        else if (_phaseTime > _distance / speed + _timeMargin)
            reason = "timeout";
        _lastProgress = progress;

        if (reason != "")
        {
            LastStopReason = reason;
            return true;
        }

        // В последнем кадре скорость меньше, чтобы встать точно в точке, а не проскочить её.
        float step = Mathf.Min(speed, (_distance - progress) / dt);
        Enemy.SetPlanarVelocity(_direction * step);
        // Корпус доворачивается по ходу броска для вида; сам путь не меняется.
        Enemy.TurnTowards(_direction, dt);
        return false;
    }

    private void EndDash()
    {
        _hitbox.Deactivate();
        Phase = DashPhase.Recovery;
        _phaseTime = 0f;
        StringName clip = _recoveryAnimation.IsEmpty ? Enemy.IdleAnimation : _recoveryAnimation;
        Enemy.PlayAnimation(clip, restart: true);
    }

    // Столкновения последнего MoveAndSlide: стена слоя world, нормаль которой смотрит навстречу броску.
    private bool HitWall()
    {
        for (int i = 0; i < Enemy.GetSlideCollisionCount(); i++)
        {
            KinematicCollision3D collision = Enemy.GetSlideCollision(i);
            Vector3 normal = collision.GetNormal();
            if (normal.Y > FloorNormalY || normal.Dot(_direction) > -_wallFacingDot)
                continue;
            if (collision.GetCollider() is CollisionObject3D body && (body.CollisionLayer & Layers.World) != 0)
                return true;
        }
        return false;
    }

    // Луч по слою world от врага к цели: стена между ними — рывок не начинается.
    private bool HasClearLine()
    {
        Vector3 up = Vector3.Up * _lineOfSightHeight;
        var query = PhysicsRayQueryParameters3D.Create(
            Enemy.GlobalPosition + up, Enemy.Target!.GlobalPosition + up, Layers.World);
        return Enemy.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    // Полоса от врага к цели длиной будущего броска (не дальше DashMaxRange).
    private void UpdateTelegraph()
    {
        if (_telegraph == null || !Enemy.HasLiveTarget)
            return;

        Vector3 toTarget = Enemy.Target!.GlobalPosition - Enemy.GlobalPosition;
        toTarget.Y = 0f;
        float length = Mathf.Min(toTarget.Length(), _def!.DashMaxRange);
        if (length < 1e-3f)
            return;

        Vector3 direction = toTarget.Normalized();
        // LookingAt направляет −Z вдоль направления; столбец Z растягивается на длину полосы.
        Basis basis = Basis.LookingAt(direction, Vector3.Up);
        basis.Z *= length;
        Vector3 center = Enemy.GlobalPosition + direction * (length * 0.5f);
        center.Y = Enemy.GlobalPosition.Y + _telegraphHeight;
        _telegraph.GlobalTransform = new Transform3D(basis, center);
    }

    private void HideTelegraph()
    {
        if (_telegraph != null)
            _telegraph.Visible = false;
    }
}
