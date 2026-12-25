using System.Collections.Generic;
using Game.Core.Combat;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Убийство ударом оружия заданного типа лечит долю запаса здоровья, число <c>heal</c> («Пир»).
/// </summary>
[GlobalClass]
public partial class KillHealTalentDef : RunTalentEffectDef
{
    /// <summary>Чьи удары считаются. В .tres хранится числом <see cref="WeaponType"/>.</summary>
    [Export] public WeaponType Weapon { get; set; } = WeaponType.Melee;

    /// <summary>Доля запаса здоровья.</summary>
    public const string Heal = "heal";

    public override IReadOnlyList<string> RequiredValues => [Heal];

    public override TalentEffect CreateEffect() => new KillHealTalentEffect(this);
}
