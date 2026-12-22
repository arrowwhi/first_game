using Godot;

namespace Game.Weapons;

/// <summary>
/// Магическое оружие (посох): к общим полям WeaponDef добавляет форму атаки и её числа.
/// Урон усиливает Интеллект владельца: в .tres Type = Magic (3), формулу считает зона атаки.
/// Поля, не относящиеся к выбранной форме, не используются. Все времена — при скорости атаки владельца 1,
/// кроме задержки удара по площади: её владелец не ускоряет.
/// </summary>
[GlobalClass]
public partial class MagicWeaponDef : WeaponDef
{
    /// <summary>Форма атаки. В .tres хранится числом.</summary>
    [Export] public MagicForm Form { get; set; } = MagicForm.Homing;

    /// <summary>
    /// От начала атаки до выпуска снаряда или установки удара, с. Пока идёт, оружие занято (IsBusy):
    /// владелец не поворачивается и бежит медленнее. Не больше задержки между атаками (1 / AttackSpeed).
    /// </summary>
    [Export] public float CastTime { get; set; } = 0.2f;

    // ExportGroup — заголовок группы полей в инспекторе редактора, на код не влияет.
    [ExportGroup("Наводящийся снаряд")]

    /// <summary>Сцена снаряда, её корень — Projectile (обычно HomingProjectile).</summary>
    [Export] public PackedScene? ProjectileScene { get; set; }

    /// <summary>Скорость снаряда, м/с.</summary>
    [Export] public float ProjectileSpeed { get; set; } = 12f;

    /// <summary>Наибольшая скорость поворота снаряда к цели, рад/с.</summary>
    [Export] public float TurnSpeed { get; set; } = 4f;

    /// <summary>Радиус поиска цели вокруг снаряда, м.</summary>
    [Export] public float SeekRadius { get; set; } = 10f;

    /// <summary>Половина угла конуса поиска перед снарядом, градусы: цели за спиной снаряд не выбирает.</summary>
    // PropertyHint.Range — подсказка редактору (ползунок 0…180); значение в коде она не ограничивает.
    [Export(PropertyHint.Range, "0,180,1")] public float SeekAngle { get; set; } = 60f;

    [ExportGroup("Удар по площади")]

    /// <summary>Сцена удара, её корень — AreaStrike.</summary>
    [Export] public PackedScene? AreaScene { get; set; }

    /// <summary>Радиус удара, м.</summary>
    [Export] public float AreaRadius { get; set; } = 2.5f;

    /// <summary>От установки удара (появления предупреждения) до урона, с. Скорость атаки владельца её не меняет.</summary>
    [Export] public float AreaDelay { get; set; } = 0.6f;
}
