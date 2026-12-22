using Godot;

namespace Game.Weapons;

/// <summary>
/// Дальнобойное оружие: к общим полям WeaponDef добавляет сцену снаряда, его скорость и время натяжения.
/// Дальность полёта — WeaponDef.Range, темп выстрелов — WeaponDef.AttackSpeed (цикл выстрела 1 / AttackSpeed).
/// Время натяжения задано при скорости атаки владельца 1, как тайминги MeleeWeaponDef: оружие делит его на Weapon.AttackSpeed.
/// </summary>
[GlobalClass]
public partial class RangedWeaponDef : WeaponDef
{
    /// <summary>Сцена снаряда, её корень — Projectile. Обычно общая features/weapons/projectiles/projectile.tscn.</summary>
    [Export] public PackedScene? ProjectileScene { get; set; }

    /// <summary>Скорость снаряда, м/с.</summary>
    [Export] public float ProjectileSpeed { get; set; } = 25f;

    /// <summary>От начала выстрела (AttackStarted) до вылета снаряда, с. Не больше цикла выстрела 1 / AttackSpeed.</summary>
    [Export] public float DrawTime { get; set; } = 0.2f;
}
