using Godot;

namespace Game.Abilities;

/// <summary>
/// Рикошет — способность дальнобойного оружия, меняет механику (одно взятие): после попадания (когда пробивание,
/// если оно есть, кончилось) стрела поворачивает к ближайшему другому врагу в радиусе <see cref="Radius"/>,
/// так <see cref="Bounces"/> раз. На уже поражённых не поворачивает. Применяет <see cref="RicochetEffect"/>.
/// </summary>
[GlobalClass]
public partial class RicochetDef : AbilityDef
{
    /// <summary>Сколько раз стрела отскакивает.</summary>
    [Export] public int Bounces { get; set; } = 1;

    /// <summary>В каком радиусе от точки попадания искать новую цель, м.</summary>
    [Export] public float Radius { get; set; } = 6f;

    /// <summary>Эффект на заход: подписка на «снаряд выпущен».</summary>
    public override AbilityEffect CreateEffect() => new RicochetEffect(this);
}
