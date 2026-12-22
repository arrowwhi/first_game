using Godot;

namespace Game.Abilities;

/// <summary>
/// Отбрасывание — способность ближнего боя, меняет механику (одно взятие): попадание оружием ближнего боя отбрасывает
/// врага от героя. Скорость отброса <see cref="Speed"/> линейно спадает до нуля за <see cref="Duration"/>.
/// Применяет <see cref="KnockbackEffect"/> по событию «при попадании оружием», движение — <see cref="KnockbackStatus"/>.
/// </summary>
[GlobalClass]
public partial class KnockbackDef : AbilityDef
{
    /// <summary>Начальная скорость отброса, м/с. Путь — примерно Speed × Duration / 2.</summary>
    [Export] public float Speed { get; set; } = 12f;

    /// <summary>Сколько длится отброс, с.</summary>
    [Export] public float Duration { get; set; } = 0.3f;

    /// <summary>Эффект на заход: подписка на «при попадании оружием».</summary>
    public override AbilityEffect CreateEffect() => new KnockbackEffect(this);
}
