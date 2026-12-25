using Game.Core.Combat;
using Game.Core.Stats;
using Game.Shared;

namespace Game.Abilities;

/// <summary>
/// Рывок скорости атаки на низком здоровье (<see cref="SecondWindTalentDef"/>): когда срабатывает, решает
/// <see cref="LowHealthTrigger"/> из Core, здесь — модификатор на герое.
/// </summary>
public sealed class SecondWindTalentEffect : HealthTalentEffect
{
    private readonly LowHealthTrigger _trigger = new();

    /// <summary>Действует ли ускорение сейчас.</summary>
    public bool IsBoosting => _trigger.IsActive;

    /// <summary>Сколько секунд до готовности; 0 — готово.</summary>
    public float CooldownLeft => _trigger.CooldownLeft;

    protected override void OnEnabled()
    {
        HealthComponent health = Context.Hero.Health;
        _trigger.Reset(health.Current, health.MaxHealth, Value(SecondWindTalentDef.Health));
        base.OnEnabled();
    }

    protected override void OnHealthChanged(float current, float max)
    {
        if (!_trigger.HealthChanged(current, max, Value(SecondWindTalentDef.Health), Value(SecondWindTalentDef.Duration),
                Value(SecondWindTalentDef.Cooldown)))
            return;
        Clear();
        Context.Hero.Stats.Block.AddModifier(
            new Modifier(StatId.AttackSpeed, ModifierKind.Percent, Value(SecondWindTalentDef.AttackSpeed), this));
    }

    protected override void OnTick(float dt)
    {
        if (_trigger.Tick(dt))
            Clear();
    }

    protected override void Clear() => Context.Hero.Stats.Block.RemoveBySource(this);
}
