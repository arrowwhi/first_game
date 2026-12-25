using System.Collections.Generic;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Круговой удар отбрасывает задетых врагов на <c>distance</c> м («Сбить с ног»), тем же отбросом, что карточка
/// <see cref="KnockbackDef"/>.
/// </summary>
[GlobalClass]
public partial class StrikeKnockbackTalentDef : RunTalentEffectDef
{
    /// <summary>Путь отброса, м.</summary>
    public const string Distance = "distance";

    /// <summary>Сколько длится отброс, с: как у карточки «отбрасывание».</summary>
    [Export] public float Duration { get; set; } = 0.3f;

    public override IReadOnlyList<string> RequiredValues => [Distance];

    public override TalentEffect CreateEffect() => new StrikeKnockbackTalentEffect(this);
}
