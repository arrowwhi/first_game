using System.Collections.Generic;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Ниже доли здоровья <c>health</c> каждый удар оружием ближнего боя критический («На краю»).
/// </summary>
[GlobalClass]
public partial class LowHealthCritTalentDef : RunTalentEffectDef
{
    /// <summary>Порог, доля запаса здоровья.</summary>
    public const string Health = "health";

    public override IReadOnlyList<string> RequiredValues => [Health];

    public override TalentEffect CreateEffect() => new LowHealthCritTalentEffect();
}
