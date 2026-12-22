using Godot;

namespace Game.Abilities;

/// <summary>
/// «Двойной оборот» — механическое усиление вихря клинков (предел 1): через <see cref="Delay"/> секунд после вихря
/// второй такой же удар вокруг героя. Применяет <see cref="DoubleSpinEffect"/>.
/// </summary>
[GlobalClass]
public partial class DoubleSpinDef : AbilityDef
{
    /// <summary>Через сколько секунд после первого удара второй.</summary>
    [Export] public float Delay { get; set; } = 0.35f;

    /// <summary>Доля урона второго удара: 1 — как первый (с усилениями).</summary>
    [Export] public float DamageFactor { get; set; } = 1f;

    /// <summary>Эффект на заход: подписка на применения вихря.</summary>
    public override AbilityEffect CreateEffect() => new DoubleSpinEffect(this);
}
