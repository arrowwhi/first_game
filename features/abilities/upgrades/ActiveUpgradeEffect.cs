using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект числового усиления (<see cref="ActiveUpgradeDef"/>): по доле в «мешок множителей» своей применяемой
/// (<see cref="ActiveAbilityEffect.Upgrades"/>) на каждое взятие, источник — сам эффект. При отключении снимает
/// все свои доли разом. Что значит параметр (урон, радиус, перезарядка), решает эффект применяемой, а не усиление.
/// </summary>
public sealed class ActiveUpgradeEffect : UpgradeEffect<ActiveAbilityEffect>
{
    private readonly ActiveUpgradeDef _def;

    public ActiveUpgradeEffect(ActiveUpgradeDef def)
        : base(def)
    {
        _def = def;
    }

    protected override void OnTargetAttached(ActiveAbilityEffect target)
    {
        if (!CheckData())
            return;
        for (int i = 0; i < TimesTaken; i++)
            target.Upgrades.Add(_def.Param, _def.PercentPerTake, this);
    }

    protected override void OnTargetDetached(ActiveAbilityEffect target) => target.Upgrades.RemoveBySource(this);

    protected override void OnTargetTaken(ActiveAbilityEffect target, int timesTaken)
    {
        if (CheckData())
            target.Upgrades.Add(_def.Param, _def.PercentPerTake, this);
    }

    /// <summary>
    /// Испорченные данные (число <see cref="ActiveUpgradeDef.Param"/> вне перечисления) — ошибка в журнале, усиление
    /// не действует, но взятие проходит: иначе исключение Core из <c>Attach</c> оборвало бы выбор способности.
    /// </summary>
    private bool CheckData()
    {
        if (_def.IsValid)
            return true;
        GD.PushError($"{nameof(ActiveUpgradeEffect)}: {_def.Id} не действует: {_def.DataError}.");
        return false;
    }
}
