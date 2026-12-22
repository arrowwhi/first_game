using Godot;

namespace Game.Enemies;

/// <summary>
/// Призыв мелких скелетов в три фазы.
/// Подготовка: босс стоит с жестом призыва, доворачивается к цели, на полу вокруг него растёт круг
/// до кольца, на котором появятся призванные (<see cref="BossDef.SummonRadius"/>).
/// Призыв: в конце подготовки босс просит создать <see cref="BossDef.SummonCount"/> врагов из
/// <see cref="BossDef.SummonScene"/> вокруг себя (Enemy.RequestSummon → сигнал SummonRequested). Создаёт их
/// тот, кто создал босса (заход, тестовая сцена); он же держит лимит одновременно живых — сам босс их не считает.
/// Пауза: босс стоит, потом <see cref="_next"/>.
/// </summary>
[GlobalClass]
public partial class BossSummonState : EnemyState
{
    public enum SummonPhase { Windup, Recovery }

    /// <summary>Куда после паузы. Обычно выбор приёма (BossChase).</summary>
    [Export] private EnemyState _next = null!;

    /// <summary>
    /// Подсказка на полу: узел с top_level (не поворачивается вместе с боссом), сетка радиусом 1 м в плоскости XZ.
    /// Состояние ставит его под босса и растягивает до радиуса кольца. Пусто — без подсказки.
    /// </summary>
    [Export] private Node3D? _telegraph;

    [ExportGroup("Анимации")]
    [Export] private StringName _windupAnimation = "Spellcast_Summon";

    /// <summary>Скорость клипа подготовки: длинный клип призыва ускорен, чтобы жест успел за подготовку.</summary>
    [Export] private float _windupAnimationSpeed = 2f;

    /// <summary>Клип паузы. Пусто — стойка врага (Enemy.IdleAnimation).</summary>
    [Export] private StringName _recoveryAnimation = new();

    /// <summary>С какой доли радиуса растёт круг подсказки к концу подготовки.</summary>
    [ExportGroup("Подсказка")]
    [Export] private float _telegraphStartFraction = 0.2f;

    /// <summary>Высота подсказки над полом, м.</summary>
    [Export] private float _telegraphHeight = 0.04f;

    private BossDef? _def;
    private float _readyAt;
    private float _phaseTime;

    /// <summary>Текущая фаза. Имеет смысл, пока враг в этом состоянии.</summary>
    public SummonPhase Phase { get; private set; }

    /// <summary>Отсчёт после прошлого призыва (или после появления босса) прошёл.</summary>
    public bool IsReady => Enemy.Clock >= _readyAt;

    /// <summary>Сколько раз босс попросил призыв. Для проверок.</summary>
    public int SummonsRequested { get; private set; }

    /// <summary>Можно ли начать призыв: числа есть и отсчёт прошёл. От расстояния до цели не зависит.</summary>
    public bool CanStart(float distanceToTarget)
        => _def?.SummonScene != null && _def.SummonCount > 0 && IsReady;

    protected override void OnSetup()
    {
        _def = Enemy.Def as BossDef;
        if (_def == null)
            GD.PushError($"{Enemy.Name}: ресурс врага не BossDef, призыва не будет.");
        else if (_def.SummonScene == null)
            GD.PushError($"{Enemy.Name}: у ресурса {_def.Id} не задана SummonScene, призыва не будет.");

        // Первый призыв — не сразу после появления босса.
        _readyAt = Enemy.Clock + (_def?.SummonFirstDelay ?? 0f);
        HideTelegraph();
    }

    protected override void Enter()
    {
        Phase = SummonPhase.Windup;
        _phaseTime = 0f;
        // Отсчёт от начала подготовки: призыв, оборванный пропажей цели, тоже тратит его.
        bool enraged = _def!.IsEnraged(Enemy.Health.Current, Enemy.Health.MaxHealth);
        _readyAt = Enemy.Clock + (enraged ? _def.SummonCooldownEnraged : _def.SummonCooldown);
        Enemy.PlayAnimation(_windupAnimation, restart: true, speed: _windupAnimationSpeed);
        if (_telegraph != null)
            _telegraph.Visible = true;
        UpdateTelegraph(0f);
    }

    protected override void Exit()
    {
        // Выход по любой причине (конец, смерть, пропажа цели): подсказка скрыта.
        HideTelegraph();
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        float dt = (float)delta;
        _phaseTime += dt;

        switch (Phase)
        {
            case SummonPhase.Windup:
                Enemy.FaceTarget(dt);
                if (_phaseTime < _def!.SummonWindup)
                {
                    UpdateTelegraph(_phaseTime / _def.SummonWindup);
                    break;
                }
                Summon();
                break;

            case SummonPhase.Recovery:
                if (_phaseTime >= _def!.SummonRecovery)
                    return _next;
                break;
        }

        return null;
    }

    private void Summon()
    {
        HideTelegraph();
        Vector3 center = Enemy.GlobalPosition;
        center.Y = 0f; // кольцо лежит на полу (пол на высоте 0)
        Enemy.RequestSummon(_def!.SummonScene!, _def.SummonCount, center, _def.SummonRadius);
        SummonsRequested++;

        Phase = SummonPhase.Recovery;
        _phaseTime = 0f;
        StringName clip = _recoveryAnimation.IsEmpty ? Enemy.IdleAnimation : _recoveryAnimation;
        Enemy.PlayAnimation(clip, restart: true);
    }

    // Круг под боссом: от _telegraphStartFraction радиуса кольца до полного к концу подготовки.
    private void UpdateTelegraph(float progress)
    {
        if (_telegraph == null)
            return;

        float radius = _def!.SummonRadius * Mathf.Lerp(_telegraphStartFraction, 1f, Mathf.Clamp(progress, 0f, 1f));
        Vector3 position = Enemy.GlobalPosition;
        position.Y += _telegraphHeight;
        _telegraph.GlobalTransform = new Transform3D(Basis.Identity.Scaled(new Vector3(radius, 1f, radius)), position);
    }

    private void HideTelegraph()
    {
        if (_telegraph != null)
            _telegraph.Visible = false;
    }
}
