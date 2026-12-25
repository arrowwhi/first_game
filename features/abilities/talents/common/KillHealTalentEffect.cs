using Game.Shared;
using Game.Weapons;

namespace Game.Abilities;

/// <summary>
/// Лечение за убийство ударом (<see cref="KillHealTalentDef"/>). Слушает попадания, а не «при убийстве»: то событие
/// приходит и от вихря, шипов и горящей земли и не говорит, кто убил.
/// </summary>
public sealed class KillHealTalentEffect : TalentEffect
{
    private readonly KillHealTalentDef _def;

    public KillHealTalentEffect(KillHealTalentDef def)
    {
        _def = def;
    }

    protected override void OnEnabled() => Context.Events.WeaponHit += OnWeaponHit;

    protected override void OnDisabled() => Context.Events.WeaponHit -= OnWeaponHit;

    private void OnWeaponHit(Weapon weapon, HurtboxComponent target, float damage, bool isCritical)
    {
        HealthComponent health = Context.Hero.Health;
        if (weapon.Def?.Type == _def.Weapon && target.IsOwnerDead)
            health.Heal(health.MaxHealth * Value(KillHealTalentDef.Heal));
    }
}
