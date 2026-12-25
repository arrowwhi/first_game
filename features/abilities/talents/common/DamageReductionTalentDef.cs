using System.Collections.Generic;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Ниже доли здоровья <c>health</c> входящий урон меньше на долю <c>reduction</c> («Толстая кожа»).
/// </summary>
[GlobalClass]
public partial class DamageReductionTalentDef : RunTalentEffectDef
{
    /// <summary>Порог, доля запаса здоровья.</summary>
    public const string Health = "health";

    /// <summary>На сколько меньше урон, доля.</summary>
    public const string Reduction = "reduction";

    public override IReadOnlyList<string> RequiredValues => [Health, Reduction];

    public override TalentEffect CreateEffect() => new DamageReductionTalentEffect();
}
