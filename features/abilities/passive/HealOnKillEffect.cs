using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект лечения за убийство (<see cref="HealOnKillDef"/>): на каждое «при убийстве» лечит героя на
/// HealPerTake × TimesTaken. HealthComponent.Heal сам не лечит выше максимума и не лечит мёртвого.
/// </summary>
public sealed class HealOnKillEffect : AbilityEffect
{
    private readonly HealOnKillDef _def;

    public HealOnKillEffect(HealOnKillDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Сколько лечит одно убийство при нынешнем числе взятий.</summary>
    public float HealPerKill => _def.HealPerTake * TimesTaken;

    protected override void OnAttached() => Context.Events.EnemyKilled += OnEnemyKilled;

    protected override void OnDetached() => Context.Events.EnemyKilled -= OnEnemyKilled;

    private void OnEnemyKilled(string enemyId, Vector3 position)
    {
        if (GodotObject.IsInstanceValid(Context.Hero))
            Context.Hero.Health.Heal(HealPerKill);
    }
}
