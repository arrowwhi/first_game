using Godot;

namespace Game.Enemies;

/// <summary>
/// Шаблон атаки с тремя фазами: замах → активная фаза → восстановление, потом <see cref="_next"/>.
/// Наследник решает, что происходит в фазах: ближний удар включает зону атаки, выстрел выпускает снаряд,
/// удар по площади показывает подсветку в замахе и бьёт в активной фазе.
/// </summary>
/// <remarks>
/// Времена фаз — при скорости атаки 1, делятся на характеристику AttackSpeed врага. По умолчанию берутся
/// из EnemyDef (AttackWindup, AttackActiveTime, AttackCooldown) и дальность — AttackRange; у врага с несколькими
/// атаками наследник переопределяет их числами своего наследника EnemyDef.
/// Отсчёт до следующей атаки идёт от начала активной фазы и не сбрасывается прерыванием: прерванная
/// в замахе атака не тратит отсчёт, прерванная после — не даёт ударить раньше.
/// </remarks>
public abstract partial class EnemyAttackState : EnemyState
{
    public enum AttackPhase { Windup, Active, Recovery }

    /// <summary>Куда после восстановления. Обычно Chase: если цель рядом, сразу новая атака.</summary>
    [Export] private EnemyState _next = null!;

    /// <summary>Клип атаки. Пусто — клип атаки врага (Enemy.AttackAnimation).</summary>
    [Export] private StringName _animation = new();

    private float _phaseTime;
    // Время врага (Enemy.Clock), с которого атака снова доступна.
    private float _readyAt;

    /// <summary>Текущая фаза. Имеет смысл, пока враг в этом состоянии.</summary>
    public AttackPhase Phase { get; private set; }

    /// <summary>Сколько секунд идёт текущая фаза.</summary>
    protected float PhaseTime => _phaseTime;

    /// <summary>Дальность, с которой атаку можно начать, м (по горизонтали между центрами).</summary>
    public virtual float Range => Enemy.Def!.AttackRange;

    /// <summary>Замах при скорости атаки 1, с.</summary>
    protected virtual float WindupTime => Enemy.Def!.AttackWindup;

    /// <summary>Активная фаза при скорости атаки 1, с.</summary>
    protected virtual float ActiveTime => Enemy.Def!.AttackActiveTime;

    /// <summary>Пауза после активной фазы до следующей атаки при скорости атаки 1, с.</summary>
    protected virtual float CooldownTime => Enemy.Def!.AttackCooldown;

    /// <summary>Отсчёт после прошлой атаки прошёл.</summary>
    public bool IsReady => Enemy.Clock >= _readyAt;

    /// <summary>
    /// Можно ли начать атаку с этого расстояния до цели. Наследник может добавить условия (линия видимости).
    /// </summary>
    public virtual bool CanStart(float distanceToTarget) => IsReady && distanceToTarget <= Range;

    protected override void Enter()
    {
        Phase = AttackPhase.Windup;
        _phaseTime = 0f;
        OnWindupStarted();
    }

    // sealed override — наследник не может переопределить Exit дальше (как final в C++):
    // уборка гарантирована, своё он делает в OnActiveEnded и OnAttackExited.
    protected sealed override void Exit()
    {
        // Прервали в активной фазе: зоны и эффекты выключаются так же, как при обычном окончании.
        if (Phase == AttackPhase.Active)
        {
            Phase = AttackPhase.Recovery;
            OnActiveEnded();
        }
        OnAttackExited();
    }

    protected sealed override EnemyState? PhysicsUpdate(double delta)
    {
        float dt = (float)delta;
        _phaseTime += dt;
        // Тайминги заданы для скорости атаки 1: быстрее атака — короче замах, окно и пауза.
        float attackSpeed = Enemy.AttackSpeed;

        switch (Phase)
        {
            case AttackPhase.Windup:
                OnWindupUpdate(dt);
                if (_phaseTime >= WindupTime / attackSpeed)
                {
                    Phase = AttackPhase.Active;
                    _phaseTime = 0f;
                    _readyAt = Enemy.Clock + (ActiveTime + CooldownTime) / attackSpeed;
                    OnActiveStarted();
                }
                break;

            case AttackPhase.Active:
                OnActiveUpdate(dt);
                if (_phaseTime >= ActiveTime / attackSpeed)
                {
                    Phase = AttackPhase.Recovery;
                    _phaseTime = 0f;
                    OnActiveEnded();
                }
                break;

            case AttackPhase.Recovery:
                OnRecoveryUpdate(dt);
                if (IsReady)
                    return _next;
                break;
        }

        return null;
    }

    /// <summary>Начало замаха. По умолчанию — клип атаки со скоростью атаки врага, с начала.</summary>
    protected virtual void OnWindupStarted()
    {
        StringName clip = _animation.IsEmpty ? Enemy.AttackAnimation : _animation;
        Enemy.PlayAnimation(clip, restart: true, speed: Enemy.AttackSpeed);
    }

    /// <summary>Кадр замаха. По умолчанию враг доворачивается к цели; дальше атака идёт туда, куда начата.</summary>
    protected virtual void OnWindupUpdate(float dt) => Enemy.FaceTarget(dt);

    /// <summary>Начало активной фазы: включить зону, выпустить снаряд, нанести удар по площади.</summary>
    protected abstract void OnActiveStarted();

    /// <summary>Кадр активной фазы.</summary>
    protected virtual void OnActiveUpdate(float dt) { }

    /// <summary>Конец активной фазы, в том числе прерванной: выключить то, что включил OnActiveStarted.</summary>
    protected virtual void OnActiveEnded() { }

    /// <summary>Кадр восстановления.</summary>
    protected virtual void OnRecoveryUpdate(float dt) { }

    /// <summary>Выход из атаки по любой причине (конец, попадание, смерть, пропажа цели): убрать подсветку и прочее.</summary>
    protected virtual void OnAttackExited() { }
}
