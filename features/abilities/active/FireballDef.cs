using Godot;

namespace Game.Abilities;

/// <summary>
/// Огненный шар — применяемая способность: тратит ману, уходит на перезарядку и выпускает снаряд в точку прицела,
/// который взрывается о врага, о стену или в точке прицела и бьёт всех врагов в радиусе (тип урона Magic,
/// растёт от Интеллекта). Числа эффекта — здесь, как применять — <see cref="FireballEffect"/>.
/// </summary>
[GlobalClass]
public partial class FireballDef : AbilityDef
{
    /// <summary>Цена в мане.</summary>
    [Export] public float ManaCost { get; set; } = 20f;

    /// <summary>Перезарядка после применения, с.</summary>
    [Export] public float Cooldown { get; set; } = 4f;

    /// <summary>Урон взрыва до усиления характеристикой (MagicPower), крита и брони.</summary>
    [Export] public float Damage { get; set; } = 40f;

    /// <summary>Скорость снаряда, м/с.</summary>
    [Export] public float Speed { get; set; } = 14f;

    /// <summary>Наибольшая дальность, м: дальше точка прицела не уводит.</summary>
    [Export] public float MaxRange { get; set; } = 16f;

    /// <summary>Радиус взрыва, м.</summary>
    [Export] public float Radius { get; set; } = 2.5f;

    /// <summary>Сцена снаряда, корень — <see cref="FireballProjectile"/>.</summary>
    [Export] public PackedScene? ProjectileScene { get; set; }

    /// <summary>Сцена взрыва, корень — AreaStrike (удар по площади посоха, запускается без задержки).</summary>
    [Export] public PackedScene? ExplosionScene { get; set; }

    /// <summary>Эффект на заход: применяемая для слота Q/E.</summary>
    // override — как override в C++: реализация виртуального метода базового класса.
    public override AbilityEffect CreateEffect() => new FireballEffect(this);
}
