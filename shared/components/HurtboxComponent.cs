using Godot;

namespace Game.Shared;

/// <summary>
/// Зона получения урона. Её находят зоны атаки (HitboxComponent) и вызывают TakeHit.
/// Слой выставляет сцена владельца: Layers.HeroHurtbox у героя, Layers.EnemyHurtbox у врагов.
/// </summary>
[GlobalClass]
public partial class HurtboxComponent : Area3D
{
    [Signal] public delegate void HitTakenEventHandler(float damage, Vector3 sourcePosition);

    [Export] private HealthComponent _health = null!;

    public override void _Ready()
    {
        // Зона только «видна» другим и сама никого не ищет, поэтому маска пустая.
        CollisionMask = 0;
        Monitoring = false;
        Monitorable = true;
    }

    /// <summary>Передаёт урон в здоровье и шлёт HitTaken. Если владелец уже мёртв, ничего не делает.</summary>
    public void TakeHit(float damage, Vector3 sourcePosition)
    {
        if (_health.IsDead)
            return;

        _health.TakeDamage(damage);
        EmitSignalHitTaken(damage, sourcePosition);
    }
}
