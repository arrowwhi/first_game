using Godot;

namespace Game.Enemies;

/// <summary>
/// Удар по площади босса — серия кругов: общий <see cref="AreaAttackState"/> (каст, круг в точку цели) ставит
/// первый круг в начале активной фазы, а это состояние — ещё несколько через <see cref="BossDef.AreaSeriesInterval"/>,
/// каждый в точку, где цель стоит в этот момент. Стоящего героя накрывают все круги, бегущего — догоняют.
/// Число кругов — <see cref="BossDef.AreaSeriesCount"/>, во второй фазе <see cref="BossDef.AreaSeriesCountEnraged"/>;
/// решается в начале каста. Активная фаза удлиняется на время серии.
/// </summary>
/// <remarks>
/// Код круга не копируется: каждый следующий круг ставит тот же base.OnActiveStarted. Прерывание в активной
/// фазе (смерть босса, пропажа цели) обрывает серию: оставшиеся круги не ставятся, поставленные срабатывают.
/// </remarks>
// Наследник общего AreaAttackState: base.OnActiveStarted() — как вызов Base::OnActiveStarted() в C++,
// его можно звать и из другого метода наследника, не только из переопределения.
[GlobalClass]
public partial class BossAreaAttackState : AreaAttackState
{
    private BossDef? _def;
    private int _seriesCount = 1;
    private int _placed;

    /// <summary>Сколько кругов в текущем (или последнем) касте. Для проверок.</summary>
    public int SeriesCount => _seriesCount;

    private float Interval => _def?.AreaSeriesInterval ?? 0f;

    // Активная фаза покрывает всю серию: (n − 1) пауз после первого круга.
    protected override float ActiveTime => base.ActiveTime + (_seriesCount - 1) * Interval;

    protected override void OnSetup()
    {
        base.OnSetup();
        _def = Enemy.Def as BossDef;
        if (_def == null)
            GD.PushError($"{Enemy.Name}: ресурс врага не BossDef, серии кругов не будет (один круг за каст).");
    }

    protected override void OnWindupStarted()
    {
        base.OnWindupStarted();
        _placed = 0;
        _seriesCount = 1;
        if (_def != null)
        {
            bool enraged = _def.IsEnraged(Enemy.Health.Current, Enemy.Health.MaxHealth);
            _seriesCount = Mathf.Max(1, enraged ? _def.AreaSeriesCountEnraged : _def.AreaSeriesCount);
        }
    }

    protected override void OnActiveStarted()
    {
        base.OnActiveStarted();
        _placed = 1;
    }

    protected override void OnActiveUpdate(float dt)
    {
        // Корпус следит за целью, пока идёт серия: видно, куда босс бьёт.
        Enemy.FaceTarget(dt);
        // Время фазы — при скорости атаки врага, как и сама фаза (EnemyAttackState делит её на AttackSpeed).
        while (_placed < _seriesCount && PhaseTime >= _placed * Interval / Enemy.AttackSpeed)
        {
            base.OnActiveStarted();
            _placed++;
        }
    }
}
