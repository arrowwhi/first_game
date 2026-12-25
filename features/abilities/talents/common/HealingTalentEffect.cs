using Godot;

namespace Game.Abilities;

/// <summary>
/// Прибавка к лечению (<see cref="HealingTalentDef"/>): множитель <see cref="Game.Shared.HealthComponent.HealingFactor"/>.
/// </summary>
public sealed class HealingTalentEffect : TalentEffect
{
    protected override void OnEnabled() => Apply();

    protected override void OnNumbersChanged() => Apply();

    protected override void OnDisabled()
    {
        if (GodotObject.IsInstanceValid(Context.Hero))
            Context.Hero.Health.HealingFactor = 1f;
    }

    private void Apply() => Context.Hero.Health.HealingFactor = 1f + Value(HealingTalentDef.Healing);
}
