using Godot;

namespace Game.Abilities;

/// <summary>
/// Широкий замах — числовая способность ближнего боя (до трёх взятий): зона удара оружия ближнего боя шире
/// (дуга) и глубже (дальность) на долю за каждое взятие. Применяет <see cref="WideSwingEffect"/> через множители
/// MeleeWeapon.ArcScale и MeleeWeapon.RangeScale.
/// </summary>
[GlobalClass]
public partial class WideSwingDef : AbilityDef
{
    /// <summary>На какую долю растёт ширина зоны удара за одно взятие: 0,25 — +25%.</summary>
    [Export] public float ArcPercentPerTake { get; set; } = 0.25f;

    /// <summary>На какую долю растёт глубина зоны удара вперёд за одно взятие.</summary>
    [Export] public float RangePercentPerTake { get; set; } = 0.25f;

    /// <summary>Эффект на заход: множители на оружии ближнего боя героя.</summary>
    public override AbilityEffect CreateEffect() => new WideSwingEffect(this);
}
