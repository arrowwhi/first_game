using System.Collections.Generic;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Каждый <c>every_swing</c>-й взмах подряд бьёт ещё и по кругу радиусом <c>radius</c> м на долю <c>damage</c> урона
/// оружия; счёт сбрасывается через <c>reset_time</c> с без атаки («Круговой удар»).
/// </summary>
[GlobalClass]
public partial class CircularStrikeTalentDef : RunTalentEffectDef
{
    public const string EverySwing = "every_swing";
    public const string Radius = "radius";
    public const string Damage = "damage";
    public const string ResetTime = "reset_time";

    /// <summary>Сцена удара (<see cref="AreaStrike"/>) со своей вспышкой.</summary>
    [Export] public PackedScene? StrikeScene { get; set; }

    public override IReadOnlyList<string> RequiredValues => [EverySwing, Radius, Damage, ResetTime];

    public override TalentEffect CreateEffect() => new CircularStrikeTalentEffect(this);
}
