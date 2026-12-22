using Godot;

namespace Game.Abilities;

/// <summary>
/// Вихрь клинков — применяемая способность: тратит ману, уходит на перезарядку и сразу бьёт всех врагов в круге
/// вокруг героя (тип урона Melee, растёт от Силы). Общая: берётся с любым оружием. Числа — здесь,
/// как применять — <see cref="WhirlwindEffect"/>.
/// </summary>
[GlobalClass]
public partial class WhirlwindDef : AbilityDef
{
    /// <summary>Цена в мане.</summary>
    [Export] public float ManaCost { get; set; } = 15f;

    /// <summary>Перезарядка после применения, с.</summary>
    [Export] public float Cooldown { get; set; } = 3.5f;

    /// <summary>Урон удара до усиления характеристикой (Strength), крита и брони.</summary>
    [Export] public float Damage { get; set; } = 25f;

    /// <summary>Радиус круга вокруг героя, м.</summary>
    [Export] public float Radius { get; set; } = 3f;

    /// <summary>Сцена удара, корень — AreaStrike (удар по площади, запускается без задержки).</summary>
    [Export] public PackedScene? StrikeScene { get; set; }

    /// <summary>Эффект на заход: применяемая для слота Q/E.</summary>
    public override AbilityEffect CreateEffect() => new WhirlwindEffect(this);
}
