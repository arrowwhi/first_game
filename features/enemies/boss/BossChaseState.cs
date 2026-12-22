using Godot;

namespace Game.Enemies;

/// <summary>
/// Выбор приёма босса на месте погони. Каждый кадр, по порядку:
/// 1. призыв (<see cref="_summon"/>), если его отсчёт прошёл;
/// 2. рывок (<see cref="_dash"/>), если цель в окне DashMinRange…DashMaxRange, между ними нет стены и рывок готов;
/// 3. обычный удар (<see cref="ChaseState"/>, поле _attack), если цель в AttackRange и удар готов;
/// 4. удар по площади (<see cref="_areaAttack"/>), если цель в AreaRange, он готов и с начала прошлого каста
///    прошло <see cref="BossDef.AreaRecastDelay"/>;
/// 5. иначе погоня: бег к цели и обычный удар, когда она подойдёт.
/// Между приёмами (пункты 1, 2, 4) держится пауза <see cref="BossDef.SpecialGap"/> от конца прошлого приёма:
/// так приёмы не идут вплотную друг за другом. Обычный удар паузу не ждёт.
/// Перезарядки живут в самих состояниях приёмов (отсчёт по Enemy.Clock), поэтому переживают смену состояния.
/// </summary>
// Наследник общего ChaseState, как DashChaseState у элиты: base.PhysicsUpdate — погоня и обычный удар.
[GlobalClass]
public partial class BossChaseState : ChaseState
{
    [Export] private BossSummonState? _summon;
    [Export] private DashState? _dash;
    [Export] private AreaAttackState? _areaAttack;

    private BossDef? _def;
    private float _specialAllowedAt;
    private float _areaAllowedAt;
    // Последний переход отсюда — в приём: при следующем входе начать паузу между приёмами.
    private bool _specialPending;

    /// <summary>С какого времени врага (Enemy.Clock) снова можно начать приём. Для проверок.</summary>
    public float SpecialAllowedAt => _specialAllowedAt;

    /// <summary>С какого времени врага снова можно начать удар по площади (BossDef.AreaRecastDelay). Для проверок.</summary>
    public float AreaAllowedAt => _areaAllowedAt;

    protected override void OnSetup()
    {
        base.OnSetup();
        _def = Enemy.Def as BossDef;
        if (_def == null)
            GD.PushError($"{Enemy.Name}: ресурс врага не BossDef, пауза между приёмами не держится.");
    }

    protected override void Enter()
    {
        base.Enter();
        if (_specialPending)
        {
            _specialPending = false;
            _specialAllowedAt = Enemy.Clock + (_def?.SpecialGap ?? 0f);
        }
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        float distance = Enemy.HorizontalDistanceToTarget();

        if (Enemy.Clock >= _specialAllowedAt)
        {
            if (_summon != null && _summon.CanStart(distance))
                return Special(_summon);
            if (_dash != null && _dash.CanStart(distance))
                return Special(_dash);
        }

        // Вплотную сначала обычный удар: он быстрее и не ждёт паузы между приёмами.
        if (distance > Enemy.Def!.AttackRange && CanStartArea(distance))
            return StartArea();

        EnemyState? next = base.PhysicsUpdate(delta);
        if (next != null)
            return next;

        // Вплотную, а удар ещё не готов — удар по площади, чтобы босс не стоял без дела.
        if (CanStartArea(distance))
            return StartArea();

        return null;
    }

    private bool CanStartArea(float distance)
        => _areaAttack != null && Enemy.Clock >= _specialAllowedAt && Enemy.Clock >= _areaAllowedAt
            && _areaAttack.CanStart(distance);

    private EnemyState StartArea()
    {
        _areaAllowedAt = Enemy.Clock + (_def?.AreaRecastDelay ?? 0f);
        return Special(_areaAttack!);
    }

    private EnemyState Special(EnemyState state)
    {
        _specialPending = true;
        return state;
    }
}
