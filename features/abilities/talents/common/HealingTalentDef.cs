using System.Collections.Generic;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Всё получаемое лечение больше на долю <c>healing</c> («Густая кровь»): зелья, перерыв, способности, вампиризм.
/// </summary>
[GlobalClass]
public partial class HealingTalentDef : RunTalentEffectDef
{
    /// <summary>Прибавка к лечению, доля.</summary>
    public const string Healing = "healing";

    public override IReadOnlyList<string> RequiredValues => [Healing];

    public override TalentEffect CreateEffect() => new HealingTalentEffect();
}
