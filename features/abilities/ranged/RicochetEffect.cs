using Game.Weapons;

namespace Game.Abilities;

/// <summary>
/// Эффект рикошета (<see cref="RicochetDef"/>): каждой стреле дальнобойного оружия в руках героя (и второй стреле
/// раздвоения) ставит Projectile.SetRicochet(Bounces, Radius) сразу после запуска
/// (<see cref="RunCombatEvents.ProjectileLaunched"/>). Поиск новой цели и поворот делает снаряд.
/// </summary>
public sealed class RicochetEffect : WeaponAbilityEffect
{
    private readonly RicochetDef _def;

    public RicochetEffect(RicochetDef def)
        : base(def)
    {
        _def = def;
    }

    protected override void OnAttached() => Context.Events.ProjectileLaunched += OnProjectileLaunched;

    protected override void OnDetached() => Context.Events.ProjectileLaunched -= OnProjectileLaunched;

    private void OnProjectileLaunched(Weapon weapon, Projectile projectile)
    {
        if (IsWielded(weapon))
            projectile.SetRicochet(_def.Bounces, _def.Radius);
    }
}
