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

    /// <summary>
    /// Характеристики владельца: зона атаки берёт из них броню цели. Если не заданы, цель считается без брони.
    /// </summary>
    [Export] public StatsComponent? Stats { get; set; }

    public override void _Ready()
    {
        // Зона только «видна» другим и сама никого не ищет, поэтому маска пустая.
        CollisionMask = 0;
        // Флаги через SetDeferred: узел может появиться из обработчика сигнала физики, а там прямая запись запрещена.
        SetDeferred(Area3D.PropertyName.Monitoring, false);
        SetDeferred(Area3D.PropertyName.Monitorable, true);
    }

    /// <summary>
    /// Передаёт урон в здоровье и шлёт HitTaken. Возвращает true, если урон нанесён;
    /// false — если владелец уже мёртв или урон не положительный (тогда HitTaken не шлётся).
    /// </summary>
    public bool TakeHit(float damage, Vector3 sourcePosition)
    {
        if (damage <= 0f || _health.IsDead)
            return false;

        _health.TakeDamage(damage);
        EmitSignalHitTaken(damage, sourcePosition);
        return true;
    }
}
