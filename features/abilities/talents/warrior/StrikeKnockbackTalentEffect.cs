using Game.Shared;
using Game.Weapons;

namespace Game.Abilities;

/// <summary>
/// Отброс от кругового удара (<see cref="StrikeKnockbackTalentDef"/>). Босса и врага в рывке не двигает, как и карточка.
/// </summary>
public sealed class StrikeKnockbackTalentEffect : TalentEffect
{
    private readonly StrikeKnockbackTalentDef _def;

    public StrikeKnockbackTalentEffect(StrikeKnockbackTalentDef def)
    {
        _def = def;
    }

    protected override void OnEnabled() => Context.Events.StrikePlaced += OnStrikePlaced;

    protected override void OnDisabled() => Context.Events.StrikePlaced -= OnStrikePlaced;

    private void OnStrikePlaced(Weapon weapon, AreaStrike strike)
    {
        // Удар по площади от оружия ближнего боя бывает только круговым. Подписка уходит вместе с ударом.
        if (weapon is MeleeWeapon)
            strike.Hit += OnStrikeHit;
    }

    private void OnStrikeHit(HurtboxComponent target, float damage, bool isCritical)
    {
        if (!IsActive || _def.Duration <= 0f)
            return;
        // Скорость линейно спадает до нуля, путь — половина speed × duration.
        float speed = 2f * Value(StrikeKnockbackTalentDef.Distance) / _def.Duration;
        KnockbackEffect.TryKnockBack(Context.Hero, target, speed, _def.Duration);
    }
}
