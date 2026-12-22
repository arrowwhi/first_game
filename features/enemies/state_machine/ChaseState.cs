using Godot;

namespace Game.Enemies;

/// <summary>
/// Погоня: враг бежит к цели по навигационной сетке, обходя соседей.
/// Если задано держание дистанции и цель ближе EnemyDef.PreferredRange — переход в него (стрелок, маг).
/// Иначе, если цель в досягаемости атаки и атака готова, — переход в атаку.
/// </summary>
[GlobalClass]
public partial class ChaseState : EnemyState
{
    /// <summary>Атака из погони. Пусто — враг только бежит.</summary>
    [Export] private EnemyAttackState? _attack;

    /// <summary>Держание дистанции. Пусто или EnemyDef.PreferredRange = 0 — враг идёт вплотную (скелет).</summary>
    [Export] private EnemyState? _keepDistance;

    public override bool YieldsWhenStanding => true;

    protected override void Enter()
    {
        Enemy.PlayAnimation(Enemy.MoveAnimation);
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        float distance = Enemy.HorizontalDistanceToTarget();

        // Сначала дистанция, потом атака: подошедшей вплотную цели стрелок сперва отходит (решает KeepDistance).
        if (_keepDistance != null && Enemy.Def!.PreferredRange > 0f && distance <= Enemy.Def.PreferredRange)
            return _keepDistance;

        if (_attack != null && _attack.CanStart(distance))
            return _attack;

        Enemy.NavigateTo(Enemy.Target!.GlobalPosition);
        return null;
    }
}
