using System.Collections.Generic;
using Game.Core.Combat;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Вампиризм: удары оружия заданного типа лечат на долю нанесённого урона, число <c>heal</c> («Жажда крови»).
/// Способности Q/E и шипы не лечат: они бьют не оружием.
/// </summary>
[GlobalClass]
public partial class LifestealTalentDef : RunTalentEffectDef
{
    /// <summary>Чьи удары считаются. В .tres хранится числом <see cref="WeaponType"/>.</summary>
    [Export] public WeaponType Weapon { get; set; } = WeaponType.Melee;

    /// <summary>Доля урона, которая лечит.</summary>
    public const string Heal = "heal";

    public override IReadOnlyList<string> RequiredValues => [Heal];

    public override TalentEffect CreateEffect() => new LifestealTalentEffect(this);
}
