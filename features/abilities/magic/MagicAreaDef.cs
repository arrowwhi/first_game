using Godot;

namespace Game.Abilities;

/// <summary>
/// Увеличенная площадь — числовая способность магического оружия (до трёх взятий). Действует по форме посоха:
/// удар по площади — радиус больше на <see cref="AreaPercentPerTake"/> за взятие; наводящийся снаряд — при попадании
/// небольшой взрыв по площади радиусом <see cref="BurstRadiusPerTake"/> × взятия с долей урона снаряда
/// <see cref="BurstDamageFactor"/>. Применяет <see cref="MagicAreaEffect"/>.
/// </summary>
[GlobalClass]
public partial class MagicAreaDef : AbilityDef
{
    /// <summary>На какую долю растёт радиус удара по площади за одно взятие: 0,2 — +20%.</summary>
    [Export] public float AreaPercentPerTake { get; set; } = 0.2f;

    /// <summary>Радиус взрыва наводящегося снаряда за одно взятие, м.</summary>
    [Export] public float BurstRadiusPerTake { get; set; } = 1f;

    /// <summary>Урон взрыва как доля урона снаряда (урон оружия до характеристик): 0,5 — половина.</summary>
    [Export] public float BurstDamageFactor { get; set; } = 0.5f;

    /// <summary>Сцена взрыва: удар по площади (<c>AreaStrike</c>), ставится без задержки.</summary>
    [Export] public PackedScene? BurstScene { get; set; }

    /// <summary>Эффект на заход: множитель площади на посохах героя и взрыв снаряда.</summary>
    public override AbilityEffect CreateEffect() => new MagicAreaEffect(this);
}
