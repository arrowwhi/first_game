using Godot;

namespace Game.Abilities;

/// <summary>
/// «Заморозка» — механическое усиление ледяной волны (предел 1): первые <see cref="FreezeTime"/> секунд замедление
/// полное (враг стоит), затем обычное. Применяет <see cref="FreezeEffect"/>.
/// </summary>
[GlobalClass]
public partial class FreezeDef : AbilityDef
{
    /// <summary>Сколько секунд после волны враг стоит на месте.</summary>
    [Export] public float FreezeTime { get; set; } = 0.6f;

    /// <summary>Эффект на заход: подписка на замедления ледяной волны.</summary>
    public override AbilityEffect CreateEffect() => new FreezeEffect(this);
}
