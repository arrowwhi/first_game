using Godot;

namespace Game.Abilities;

/// <summary>
/// Лечение — применяемая способность: за ману восстанавливает герою <see cref="Amount"/> здоровья, не выше максимума.
/// При полном здоровье не срабатывает: мана не тратится, перезарядка не идёт. Общая. Числа — здесь,
/// как применять — <see cref="HealEffect"/>.
/// </summary>
[GlobalClass]
public partial class HealDef : AbilityDef
{
    /// <summary>Цена в мане.</summary>
    [Export] public float ManaCost { get; set; } = 25f;

    /// <summary>Перезарядка после применения, с.</summary>
    [Export] public float Cooldown { get; set; } = 8f;

    /// <summary>Сколько здоровья возвращает одно применение, ед.</summary>
    [Export] public float Amount { get; set; } = 35f;

    /// <summary>Вспышка вокруг героя, корень — <see cref="HealFlash"/>. Можно не задавать: тогда лечение без вспышки.</summary>
    [Export] public PackedScene? FlashScene { get; set; }

    /// <summary>Эффект на заход: применяемая для слота Q/E.</summary>
    public override AbilityEffect CreateEffect() => new HealEffect(this);
}
