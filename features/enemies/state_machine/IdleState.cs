using Godot;

namespace Game.Enemies;

/// <summary>
/// Покой: враг стоит в стойке. Сюда машина уводит врага, когда цели нет, она умерла или удалена.
/// Уходит в <see cref="_next"/>, когда цель жива и карта навигации прошла первую синхронизацию
/// (цель ожила через Restore — враг снова идёт).
/// </summary>
[GlobalClass]
public partial class IdleState : EnemyState
{
    /// <summary>Куда идти, когда есть живая цель. Обычно Chase.</summary>
    [Export] private EnemyState _next = null!;

    public override bool RequiresTarget => false;

    protected override void Enter()
    {
        Enemy.PlayAnimation(Enemy.IdleAnimation);
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        return Enemy.HasLiveTarget && Enemy.IsNavigationReady ? _next : null;
    }
}
