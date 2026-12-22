using System;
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

    /// <summary>Правильны ли данные: <see cref="Param"/> — известное значение, доля — конечное число.</summary>
    // Enum.IsDefined нужен потому, что в .tres перечисление хранится числом, и туда может попасть любое число
    // (в C++ static_cast<ActiveParam>(6) тоже не проверяется).
    public bool IsValid => Enum.IsDefined(Param) && float.IsFinite(PercentPerTake);

    /// <inheritdoc/>
    public override string? DataError =>
        IsValid ? null : $"Param = {(int)Param}, PercentPerTake = {PercentPerTake}: неизвестный параметр или не число";

    /// <summary>Эффект на заход: доля в мешок множителей применяемой на каждое взятие.</summary>
    public override AbilityEffect CreateEffect() => new ActiveUpgradeEffect(this);
}
