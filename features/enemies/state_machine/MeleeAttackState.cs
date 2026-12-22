using Game.Shared;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Ближний удар: в активной фазе включена зона атаки врага (Enemy.Hitbox), урон — EnemyDef.AttackDamage.
/// Прерывание (попадание, смерть, пропажа цели) выключает зону.
/// </summary>
[GlobalClass]
public partial class MeleeAttackState : EnemyAttackState
{
    /// <summary>Зона удара. По умолчанию зона врага; наследник с другой зоной (удар босса) переопределяет.</summary>
    protected virtual HitboxComponent Hitbox => Enemy.Hitbox;

    protected override void OnActiveStarted() => Hitbox.Activate();

    protected override void OnActiveEnded() => Hitbox.Deactivate();
}
