using System;
using Game.Core.Abilities;
using Game.Core.Combat;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект огненного шара (<see cref="FireballDef"/>): по Q/E выпускает <see cref="FireballProjectile"/> с оси героя
/// в точку прицела, не дальше MaxRange. Ману и перезарядку ведёт <see cref="RunAbilitiesController"/>.
/// Урон взрыва растёт от усилений силы (<see cref="ActiveParam.Power"/>), радиус — от усилений площади
/// (<see cref="ActiveParam.Area"/>). Каждый взрыв сообщает событием <see cref="Exploded"/>: на нём держится
/// «Горящая земля» (<see cref="BurningGroundEffect"/>).
/// </summary>
public sealed class FireballEffect : ActiveAbilityEffect
{
    private readonly FireballDef _def;

    public FireballEffect(FireballDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>
    /// Шар взорвался: точка на полу и радиус взрыва (с усилениями). Приходит на каждый взрыв, пока шар жив;
    /// подписчик — эффект механического усиления, он отписывается сам в OnDetached.
    /// </summary>
    // event Action<...> — список обработчиков, как std::vector<std::function<...>>; вызвать может только этот класс.
    public event Action<Vector3, float>? Exploded;

    /// <summary>Урон взрыва с усилениями, до характеристик, крита и брони.</summary>
    public float Damage => Scaled(ActiveParam.Power, _def.Damage);

    /// <summary>Радиус взрыва с усилениями, м.</summary>
    public float Radius => Scaled(ActiveParam.Area, _def.Radius);

    protected override float BaseManaCost => _def.ManaCost;

    protected override float BaseCooldown => _def.Cooldown;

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
        float radius = Radius;
        projectile.SetupExplosion(_def.ExplosionScene!, parent, radius, Damage, hero.Stats, feet.Y);
        // Снаряд живёт меньше эффекта, подписка на его сигнал уходит вместе с ним: отписка не нужна.
        projectile.Exploded += (position, _) => Exploded?.Invoke(position, radius);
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
