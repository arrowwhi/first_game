using Godot;

namespace Game.Abilities;

/// <summary>
/// Лечение за убийство — пассивная числовая способность: каждое убийство врага захода лечит героя на
/// <see cref="HealPerTake"/> × число взятий, не выше максимума здоровья. Слушает «при убийстве»
/// (<see cref="RunCombatEvents.EnemyKilled"/>). Применяет <see cref="HealOnKillEffect"/>.
/// </summary>
[GlobalClass]
public partial class HealOnKillDef : AbilityDef
{
    /// <summary>Сколько здоровья возвращает одно убийство за одно взятие, ед.</summary>
    [Export] public float HealPerTake { get; set; } = 5f;

    /// <summary>Эффект на заход: подписка на «при убийстве».</summary>
    public override AbilityEffect CreateEffect() => new HealOnKillEffect(this);
}
