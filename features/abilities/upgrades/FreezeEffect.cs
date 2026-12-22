using Game.Shared;

namespace Game.Abilities;

/// <summary>
/// Эффект «Заморозки» (<see cref="FreezeDef"/>): на каждого замедленного волной врага (<see cref="IceWaveEffect.EnemyChilled"/>)
/// вешает второе замедление на FreezeTime секунд со своим ключом (сам эффект). Его доля — то, чего не хватает
/// обычному замедлению волны до −100%: вместе ровно стоп, без отрицательной скорости. Своё снимается по своему таймеру,
/// обычное остаётся (<see cref="SlowStatus"/>).
/// </summary>
public sealed class FreezeEffect : UpgradeEffect<IceWaveEffect>
{
    private readonly FreezeDef _def;

    public FreezeEffect(FreezeDef def)
        : base(def)
    {
        _def = def;
    }

    protected override void OnTargetAttached(IceWaveEffect target) => target.EnemyChilled += OnEnemyChilled;

    protected override void OnTargetDetached(IceWaveEffect target) => target.EnemyChilled -= OnEnemyChilled;

    private void OnEnemyChilled(StatsComponent stats)
    {
        if (Target == null)
            return;
        // Обычное −SlowPercent плюс это −(1 − SlowPercent) = −100%.
        SlowStatus.Apply(stats, this, -(1f - Target.SlowPercent), _def.FreezeTime);
    }
}
