using Game.Core.Combat;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект огненного шара (<see cref="FireballDef"/>): по Q/E выпускает <see cref="FireballProjectile"/> с оси героя
/// в точку прицела, не дальше MaxRange. Ману и перезарядку ведёт <see cref="RunAbilitiesController"/>.
/// </summary>
public sealed class FireballEffect : ActiveAbilityEffect
{
    private readonly FireballDef _def;

    public FireballEffect(FireballDef def)
        : base(def)
    {
        _def = def;
    }

    public override float ManaCost => _def.ManaCost;

    public override float Cooldown => _def.Cooldown;

    public override bool CanActivate()
    {
        if (_def.ProjectileScene != null && _def.ExplosionScene != null)
            return true;
        GD.PushError($"{nameof(FireballEffect)}: в {_def.Id} не задана сцена снаряда или взрыва, шар не вылетит.");
        return false;
    }

    public override void Activate()
    {
        Hero hero = Context.Hero;

        // Шар вылетает с оси героя на высоте прицела и летит по горизонтали в точку прицела, но не дальше MaxRange.
        // Без прицела (курсор у ног) — вперёд по взгляду на всю дальность.
        Vector3 feet = hero.GlobalPosition;
        Vector3 origin = feet + Vector3.Up * hero.AimPlaneHeight;
        Vector3 forward = -hero.GlobalBasis.Z;
        forward.Y = 0f;
        forward = forward.IsZeroApprox() ? Vector3.Forward : forward.Normalized();

        Vector3 toTarget = hero.HasAim ? hero.AimPoint - origin : forward * _def.MaxRange;
        toTarget.Y = 0f;
        float distance = toTarget.Length();
        Vector3 direction = distance > 0.001f ? toTarget / distance : forward;
        float range = Mathf.Min(distance, _def.MaxRange);

        // Сцены проверил CanActivate; ! снимает предупреждение компилятора о null.
        Node parent = Context.ProjectileParent;
        var projectile = _def.ProjectileScene!.Instantiate<FireballProjectile>();
        projectile.SetupExplosion(_def.ExplosionScene!, parent, _def.Radius, _def.Damage, hero.Stats, feet.Y);
        parent.AddChild(projectile);
        projectile.Launch(new ProjectileLaunch
        {
            Position = origin,
            Direction = direction,
            Speed = _def.Speed,
            MaxRange = range,
            // Сам снаряд не бьёт: урон один раз, от взрыва (см. FireballProjectile).
            Damage = 0f,
            WeaponType = WeaponType.Magic,
            AttackerStats = hero.Stats,
            TargetHurtboxMask = Layers.EnemyHurtbox,
        });
    }
}
