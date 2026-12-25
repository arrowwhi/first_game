using Godot;

namespace Game.Abilities;

/// <summary>
/// Лишнее лечение — в прочность щита (<see cref="OverhealShieldTalentDef"/>). Пробитый щит так не починить.
/// </summary>
public sealed class OverhealShieldTalentEffect : TalentEffect
{
    protected override void OnEnabled() => Context.Hero.Health.HealOverflowed += OnHealOverflowed;

    protected override void OnDisabled()
    {
        if (GodotObject.IsInstanceValid(Context.Hero))
            Context.Hero.Health.HealOverflowed -= OnHealOverflowed;
    }

    private void OnHealOverflowed(float amount) => Context.Hero.Shield.RestoreDurability(amount);
}
