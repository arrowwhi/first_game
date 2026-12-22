using Godot;

namespace Game.Weapons;

/// <summary>
/// Простейшее стреляющее оружие тестовой сцены снаряда: каждый TryAttack — один снаряд по горизонтали
/// в сторону точки прицела через Weapon.SpawnProjectile. Нужно, чтобы проверить путь «оружие → снаряд →
/// HitLanded оружия» до появления настоящего лука. Задержки и анимации нет. В игру не входит.
/// </summary>
public partial class ProjectileTestWeapon : Weapon
{
    [Export] private PackedScene _projectileScene = null!;

    /// <summary>Скорость снаряда, м/с.</summary>
    [Export] private float _projectileSpeed = 20f;

    /// <summary>Высота вылета над началом координат оружия, м.</summary>
    [Export] private float _muzzleHeight = 1.2f;

    public override bool IsBusy => false;

    public override bool TryAttack(in WeaponAim aim)
    {
        if (!Enabled)
            return false;

        Vector3 start = GlobalPosition + Vector3.Up * _muzzleHeight;
        Vector3 direction = aim.AimPoint - start;
        direction.Y = 0f;
        if (direction.IsZeroApprox())
            direction = -GlobalBasis.Z;

        EmitSignalAttackStarted();
        SpawnProjectile(_projectileScene, start, direction, _projectileSpeed);
        EmitSignalAttackEnded();
        return true;
    }

    public override void Cancel()
    {
    }
}
