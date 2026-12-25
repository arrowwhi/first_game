using System.Collections.Generic;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Падение здоровья ниже доли <c>health</c> ускоряет атаку на долю <c>attack_speed</c> на <c>duration</c> с,
/// не чаще раза в <c>cooldown</c> с («Второе дыхание»).
/// </summary>
[GlobalClass]
public partial class SecondWindTalentDef : RunTalentEffectDef
{
    public const string Health = "health";
    public const string AttackSpeed = "attack_speed";
    public const string Duration = "duration";
    public const string Cooldown = "cooldown";

    public override IReadOnlyList<string> RequiredValues => [Health, AttackSpeed, Duration, Cooldown];

    public override TalentEffect CreateEffect() => new SecondWindTalentEffect();
}
