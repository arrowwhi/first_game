using System;
using Game.Core.Abilities;
using Game.Core.Combat;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект ледяной волны (<see cref="IceWaveDef"/>): по Q/E — удар по площади (<see cref="AreaStrike"/> без задержки)
/// по кругу, чей центр стоит на Distance м перед героем в сторону прицела, и замедление каждого задетого врага
/// (<see cref="SlowStatus"/>, ключ — сам эффект: повторная волна обновляет замедление, а не складывает).
/// Урон растёт от усилений силы, радиус — от площади, длительность замедления — от длительности
/// (<see cref="ActiveParam.Duration"/>). О каждом замедленном враге сообщает событием <see cref="EnemyChilled"/>:
/// на нём держится «Заморозка» (<see cref="FreezeEffect"/>).
/// </summary>
/// <remarks>
/// Круг впереди, а не конус: конус потребовал бы своей зоны атаки с отбором по углу, а готовый удар по площади
/// (тот же, что у посоха и огненного шара) уже считает урон по формуле и рисует круг.
/// </remarks>
public sealed class IceWaveEffect : ActiveAbilityEffect
{
    private readonly IceWaveDef _def;

    public IceWaveEffect(IceWaveDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Враг задет волной и замедлен: его характеристики. Приходит на каждого задетого.</summary>
    public event Action<StatsComponent>? EnemyChilled;

    /// <summary>Урон с усилениями, до характеристик, крита и брони.</summary>
    public float Damage => Scaled(ActiveParam.Power, _def.Damage);

    /// <summary>Радиус круга с усилениями, м.</summary>
    public float Radius => Scaled(ActiveParam.Area, _def.Radius);

    /// <summary>Длительность замедления с усилениями, с.</summary>
    public float SlowDuration => Scaled(ActiveParam.Duration, _def.SlowDuration);

    /// <summary>Доля замедления из данных: 0,5 — скорость вдвое ниже.</summary>
    public float SlowPercent => _def.SlowPercent;

    protected override float BaseManaCost => _def.ManaCost;

    protected override float BaseCooldown => _def.Cooldown;

    public override bool CanActivate()
    {
        if (_def.StrikeScene != null)
            return true;
        GD.PushError($"{nameof(IceWaveEffect)}: в {_def.Id} не задана сцена удара (StrikeScene), волна не сработает.");
        return false;
    }

    public override void Activate()
    {
        Hero hero = Context.Hero;

        // Направление — по горизонтали к точке прицела; без прицела — вперёд по взгляду, как у огненного шара.
        Vector3 feet = hero.GlobalPosition;
        Vector3 forward = -hero.GlobalBasis.Z;
        forward.Y = 0f;
        forward = forward.IsZeroApprox() ? Vector3.Forward : forward.Normalized();
        Vector3 toAim = hero.HasAim ? hero.AimPoint - feet : forward;
        toAim.Y = 0f;
        Vector3 direction = toAim.LengthSquared() > 1e-6f ? toAim.Normalized() : forward;

        // Сцену проверил CanActivate; ! снимает предупреждение компилятора о null.
        var strike = _def.StrikeScene!.Instantiate<AreaStrike>();
        Context.ProjectileParent.AddChild(strike);
        // Удар живёт меньше эффекта, подписка уходит вместе с ним: отписка не нужна.
        strike.Hit += (target, _, _) => Chill(target);
        strike.Launch(new AreaStrikeLaunch
        {
            Position = feet + direction * _def.Distance,
            Radius = Radius,
            Delay = 0f,
            Damage = Damage,
            WeaponType = WeaponType.Magic,
            TargetHurtboxMask = Layers.EnemyHurtbox,
            AttackerStats = hero.Stats,
        });
    }

    // Замедлить задетого: характеристики цели берём из её зоны получения урона.
    private void Chill(HurtboxComponent target)
    {
        if (!GodotObject.IsInstanceValid(target) || target.Stats is not StatsComponent stats)
            return;
        if (SlowStatus.Apply(stats, this, -_def.SlowPercent, SlowDuration) != null)
            EnemyChilled?.Invoke(stats);
    }
}
