using Game.Core.Combat;

namespace Game.Abilities;

/// <summary>
/// Снижение входящего урона (<see cref="DamageReductionTalentDef"/>): множитель
/// <see cref="Game.Shared.HurtboxComponent.DamageTakenFactor"/>, то есть после щита.
/// </summary>
public sealed class DamageReductionTalentEffect : HealthTalentEffect
{
    protected override void OnHealthChanged(float current, float max) =>
        Context.Hero.Hurtbox.DamageTakenFactor = HealthMath.IsBelow(current, max, Value(DamageReductionTalentDef.Health))
            ? 1f - Value(DamageReductionTalentDef.Reduction)
            : 1f;

    protected override void Clear() => Context.Hero.Hurtbox.DamageTakenFactor = 1f;
}
