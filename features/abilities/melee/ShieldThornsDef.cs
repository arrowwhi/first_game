using Godot;

namespace Game.Abilities;

/// <summary>
/// Шипы на щите — числовая способность ближнего боя (до трёх взятий): часть урона, принятого щитом, возвращается
/// атакующему, <see cref="ReturnPercentPerTake"/> за каждое взятие. Применяет <see cref="ShieldThornsEffect"/>
/// по событию «при блоке».
/// </summary>
[GlobalClass]
public partial class ShieldThornsDef : AbilityDef
{
    /// <summary>Какая доля заблокированного урона возвращается за одно взятие: 0,3 — 30%.</summary>
    [Export] public float ReturnPercentPerTake { get; set; } = 0.3f;

    /// <summary>Эффект на заход: подписка на «при блоке».</summary>
    public override AbilityEffect CreateEffect() => new ShieldThornsEffect(this);
}
