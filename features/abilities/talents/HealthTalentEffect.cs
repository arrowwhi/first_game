using Game.Shared;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Общая часть эффектов, которые зависят от здоровья героя: пересчёт на каждое изменение здоровья или его запаса,
/// при включении и при новых числах узла.
/// </summary>
public abstract class HealthTalentEffect : TalentEffect
{
    protected override void OnEnabled()
    {
        HealthComponent health = Context.Hero.Health;
        health.HealthChanged += OnHealthChanged;
        OnHealthChanged(health.Current, health.MaxHealth);
    }

    protected override void OnDisabled()
    {
        if (!GodotObject.IsInstanceValid(Context.Hero))
            return;
        Context.Hero.Health.HealthChanged -= OnHealthChanged;
        Clear();
    }

    protected override void OnNumbersChanged() => OnHealthChanged(Context.Hero.Health.Current, Context.Hero.Health.MaxHealth);

    /// <summary>Здоровье или числа изменились: применить эффект заново.</summary>
    protected abstract void OnHealthChanged(float current, float max);

    /// <summary>Снять то, что эффект повесил на героя.</summary>
    protected abstract void Clear();
}
