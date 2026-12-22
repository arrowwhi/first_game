using Game.Core.Combat;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект раздвоения стрелы (<see cref="SplitArrowDef"/>): на каждый обычный выстрел дальнобойного оружия героя
/// выпускает вторую стрелу под углом SpreadDegrees с долей урона DamageFactor. Слушает «при выстреле»
/// (<see cref="RunCombatEvents.ShotFired"/>), пока подключён.
/// </summary>
public sealed class SplitArrowEffect : AbilityEffect
{
    private readonly SplitArrowDef _def;

    public SplitArrowEffect(SplitArrowDef def)
        : base(def)
    {
        _def = def;
    }

    // События захода держит RunController, а он может пережить эффект: без отписки событие позвало бы снятый эффект.
    protected override void OnAttached() => Context.Events.ShotFired += OnShotFired;

    protected override void OnDetached() => Context.Events.ShotFired -= OnShotFired;

    private void OnShotFired(Weapon weapon, Projectile projectile)
    {
        // Только обычный выстрел дальнобойного оружия: вторая стрела ProjectileFired не шлёт и сюда не приходит.
        // Тип оружия смотрим на каждом выстреле, поэтому смена на меч и обратно на лук ничего не ломает.
        if (weapon is not RangedWeapon ranged || weapon.Def?.Type != WeaponType.Ranged)
            return;

        float angle = Mathf.DegToRad(_def.SpreadDegrees);
        Vector3 direction = projectile.Direction.Rotated(Vector3.Up, angle);
        ranged.FireExtraProjectile(projectile.GlobalPosition, direction, _def.DamageFactor);
    }
}
