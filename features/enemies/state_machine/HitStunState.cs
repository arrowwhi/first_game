using Godot;

namespace Game.Enemies;

/// <summary>
/// Оглушение после попадания: враг отлетает от атакующего со скоростью EnemyDef.KnockbackSpeed,
/// которая линейно спадает до нуля за EnemyDef.HitStunDuration, и ничего не делает. Потом — <see cref="_next"/>.
/// Входит сюда машина (HandleHit); повторное попадание начинает оглушение заново.
/// </summary>
[GlobalClass]
public partial class HitStunState : EnemyState
{
    /// <summary>Куда после оглушения. Обычно Chase: если цели нет, машина сразу уведёт в покой.</summary>
    [Export] private EnemyState _next = null!;

    private Vector3 _knockbackVelocity;

    public override bool RequiresTarget => false;

    protected override void Enter()
    {
        Vector3 away = Enemy.GlobalPosition - Enemy.LastHitSource;
        away.Y = 0f;
        // Источник ровно в центре врага: отлетаем назад относительно взгляда (перед — локальная −Z).
        Vector3 direction = away.LengthSquared() > 1e-4f ? away.Normalized() : Enemy.GlobalBasis.Z;
        _knockbackVelocity = direction * Enemy.Def!.KnockbackSpeed;

        Enemy.PlayAnimation(Enemy.HitAnimation, restart: true);
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        float duration = Enemy.Def!.HitStunDuration;
        if (TimeInState >= duration)
            return _next;

        // Скорость отброса линейно спадает к концу оглушения.
        Enemy.SetPlanarVelocity(_knockbackVelocity * (1f - TimeInState / duration));
        return null;
    }
}
