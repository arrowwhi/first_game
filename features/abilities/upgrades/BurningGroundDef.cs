using Godot;

namespace Game.Abilities;

/// <summary>
/// «Горящая земля» — механическое усиление огненного шара (предел 1): после взрыва в той же точке ещё
/// <see cref="Strikes"/> удара по площади с малым уроном через каждые <see cref="Interval"/> секунд.
/// Применяет <see cref="BurningGroundEffect"/>.
/// </summary>
[GlobalClass]
public partial class BurningGroundDef : AbilityDef
{
    /// <summary>Сколько дополнительных ударов после взрыва.</summary>
    [Export] public int Strikes { get; set; } = 3;

    /// <summary>Промежуток между ударами, с: первый — через Interval после взрыва.</summary>
    [Export] public float Interval { get; set; } = 0.5f;

    /// <summary>Урон одного удара до усиления характеристикой (MagicPower), крита и брони.</summary>
    [Export] public float Damage { get; set; } = 8f;

    /// <summary>Радиус удара как доля радиуса взрыва (с усилениями площади): 1 — такой же.</summary>
    [Export] public float RadiusFactor { get; set; } = 1f;

    /// <summary>Сцена удара, корень — AreaStrike. Пока ждёт, на полу виден круг: это и есть горящая земля.</summary>
    [Export] public PackedScene? StrikeScene { get; set; }

    /// <summary>Эффект на заход: подписка на взрывы огненного шара.</summary>
    public override AbilityEffect CreateEffect() => new BurningGroundEffect(this);
}
