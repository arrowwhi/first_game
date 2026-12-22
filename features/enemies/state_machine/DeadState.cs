using Godot;

namespace Game.Enemies;

/// <summary>
/// Смерть: играет клип смерти. Переходов отсюда нет, кадры машина больше не зовёт.
/// Остальное (флаги физики, выход из группы, сигнал Died, удаление узла после клипа) делает Enemy.
/// </summary>
[GlobalClass]
public partial class DeadState : EnemyState
{
    public override bool RequiresTarget => false;

    public override bool CanBeInterruptedByHit => false;

    protected override void Enter()
    {
        Enemy.PlayAnimation(Enemy.DeathAnimation, restart: true);
    }

    protected override EnemyState? PhysicsUpdate(double delta) => null;
}
