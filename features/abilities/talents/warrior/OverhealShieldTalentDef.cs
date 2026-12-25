using Godot;

namespace Game.Abilities;

/// <summary>
/// Лечение сверх полного здоровья чинит щит, единица за единицу («Кровавый щит»). Чисел у узла нет.
/// </summary>
[GlobalClass]
public partial class OverhealShieldTalentDef : RunTalentEffectDef
{
    public override TalentEffect CreateEffect() => new OverhealShieldTalentEffect();
}
