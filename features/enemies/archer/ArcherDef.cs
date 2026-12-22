using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа скелета-стрелка сверх общих EnemyDef: стрела и пауза между выстрелами.
/// Замах-прицеливание — EnemyDef.AttackWindup, урон стрелы — EnemyDef.AttackDamage, дальность, с которой
/// стрелок начинает выстрел, — EnemyDef.AttackRange, держание дистанции — PreferredRange и MinRange.
/// Экземпляр — data/enemies/skeleton_archer.tres.
/// </summary>
// Наследник ресурса — как наследник класса в C++: Enemy хранит его в поле типа EnemyDef,
// а состояния стрелка получают свой тип приведением (ArcherDef)Enemy.Def.
[GlobalClass]
public partial class ArcherDef : EnemyDef
{
    /// <summary>Сцена снаряда: корень — Projectile (features/weapons/projectiles/projectile.tscn).</summary>
    [ExportGroup("Стрела")]
    [Export] public PackedScene? ProjectileScene { get; set; }

    /// <summary>Скорость стрелы, м/с. Медленнее стрелы героя, чтобы от неё можно было уйти шагом в сторону.</summary>
    [Export] public float ProjectileSpeed { get; set; } = 13f;

    /// <summary>Наибольший путь стрелы, м. Больше AttackRange, чтобы стрела догоняла отходящую цель.</summary>
    [Export] public float ProjectileRange { get; set; } = 20f;

    /// <summary>
    /// Пауза от вылета стрелы до начала следующего замаха, с, при скорости атаки 1. В паузе стрелок не стоит:
    /// после короткого восстановления (EnemyDef.AttackCooldown) он снова держит дистанцию и ищет линию огня.
    /// </summary>
    [Export] public float ShotPause { get; set; } = 1.2f;
}
