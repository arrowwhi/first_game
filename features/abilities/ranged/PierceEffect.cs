using Game.Weapons;

namespace Game.Abilities;

/// <summary>
/// Эффект пробивания (<see cref="PierceDef"/>): каждой стреле дальнобойного оружия в руках героя — и обычной,
/// и второй стреле раздвоения — ставит Projectile.SetPierce(ExtraTargets) сразу после запуска
/// (<see cref="RunCombatEvents.ProjectileLaunched"/>). Сам полёт сквозь врагов делает снаряд.
/// </summary>
public sealed class PierceEffect : WeaponAbilityEffect
{
    private readonly PierceDef _def;

    public PierceEffect(PierceDef def)
        : base(def)
    {
        _def = def;
    }

    protected override void OnAttached() => Context.Events.ProjectileLaunched += OnProjectileLaunched;

    protected override void OnDetached() => Context.Events.ProjectileLaunched -= OnProjectileLaunched;

    private void OnProjectileLaunched(Weapon weapon, Projectile projectile)
    {
        if (IsWielded(weapon))
            projectile.SetPierce(_def.ExtraTargets);
    }
}
