using Game.Core.Combat;
using Game.Core.Stats;

namespace Game.Abilities;

/// <summary>
/// Прибавка к характеристике от узла (<see cref="StatTalentDef"/>): один модификатор на герое, источник — сам эффект.
/// </summary>
public sealed class StatTalentEffect : HealthTalentEffect
{
    private readonly StatTalentDef _def;

    // Что висит на герое сейчас: здоровье меняется часто, а прибавка — редко.
    private float _applied;

    public StatTalentEffect(StatTalentDef def)
    {
        _def = def;
    }

    protected override void OnHealthChanged(float current, float max)
    {
        float amount = Value(_def.ValueName);
        if (_def.HealthStepName != "")
            amount *= HealthMath.MissingSteps(current, max, Value(_def.HealthStepName));
        if (amount == _applied)
            return;

        Clear();
        if (amount == 0f)
            return;
        // Запоминаем до добавления: модификатор MaxHealth сразу позовёт этот же метод.
        _applied = amount;
        Context.Hero.Stats.Block.AddModifier(new Modifier(_def.Stat, _def.ModifierKind, amount, this));
    }

    protected override void Clear()
    {
        if (_applied == 0f)
            return;
        _applied = 0f;
        Context.Hero.Stats.Block.RemoveBySource(this);
    }
}
