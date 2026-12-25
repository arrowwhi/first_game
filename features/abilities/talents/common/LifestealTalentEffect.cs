using Game.Shared;
using Game.Weapons;

namespace Game.Abilities;

/// <summary>
/// Вампиризм (<see cref="LifestealTalentDef"/>): лечит на долю здоровья, которое удар снял на деле, — после брони
/// и не больше остатка здоровья цели.
/// </summary>
public sealed class LifestealTalentEffect : TalentEffect
{
    private readonly LifestealTalentDef _def;

    public LifestealTalentEffect(LifestealTalentDef def)
    {
        _def = def;
    }

    protected override void OnEnabled() => Context.Events.WeaponHit += OnWeaponHit;

    protected override void OnDisabled() => Context.Events.WeaponHit -= OnWeaponHit;

    private void OnWeaponHit(Weapon weapon, HurtboxComponent target, float damage, bool isCritical)
    {
        if (weapon.Def?.Type == _def.Weapon)
            Context.Hero.Health.Heal(target.LastHealthLoss * Value(LifestealTalentDef.Heal));
    }
}
