using Godot;

namespace Game.Abilities;

/// <summary>
/// «Защитная вспышка» — механическое усиление лечения (предел 1): после лечения герой неуязвим
/// <see cref="InvulnerableTime"/> секунд (мигает, как после воскрешения). Применяет <see cref="ProtectiveFlashEffect"/>.
/// </summary>
[GlobalClass]
public partial class ProtectiveFlashDef : AbilityDef
{
    /// <summary>Сколько секунд неуязвимости после лечения.</summary>
    [Export] public float InvulnerableTime { get; set; } = 1.5f;

    /// <summary>Эффект на заход: подписка на применения лечения.</summary>
    public override AbilityEffect CreateEffect() => new ProtectiveFlashEffect(this);
}
