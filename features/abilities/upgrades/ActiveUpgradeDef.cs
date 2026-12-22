using Game.Core.Abilities;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Числовое усиление применяемой способности: каждое взятие меняет параметр <see cref="Param"/> применяемой
/// <see cref="AbilityDef.Upgrades"/> на долю <see cref="PercentPerTake"/> (+0,15 — урон +15%, −0,1 — перезарядка −10%).
/// Одна схема на все такие усиления: новое числовое усиление — новый .tres, без кода. Предел взятий (обычно 3) и вес —
/// общие поля <see cref="AbilityDef"/>. Применяет <see cref="ActiveUpgradeEffect"/>.
/// </summary>
[GlobalClass]
public partial class ActiveUpgradeDef : AbilityDef
{
    /// <summary>Какой параметр применяемой меняет. В .tres хранится числом <see cref="ActiveParam"/>.</summary>
    [Export] public ActiveParam Param { get; set; } = ActiveParam.Power;

    /// <summary>Доля за одно взятие: 0,15 — +15%, −0,1 — −10%. Итог — база × (1 + сумма долей), не меньше 0,2 базы.</summary>
    [Export] public float PercentPerTake { get; set; } = 0.15f;

    /// <summary>Эффект на заход: доля в мешок множителей применяемой на каждое взятие.</summary>
    public override AbilityEffect CreateEffect() => new ActiveUpgradeEffect(this);
}
