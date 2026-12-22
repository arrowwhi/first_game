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
        for (int i = 0; i < TimesTaken; i++)
            target.Upgrades.Add(_def.Param, _def.PercentPerTake, this);
    }

    protected override void OnTargetDetached(ActiveAbilityEffect target) => target.Upgrades.RemoveBySource(this);

    protected override void OnTargetTaken(ActiveAbilityEffect target, int timesTaken) =>
        target.Upgrades.Add(_def.Param, _def.PercentPerTake, this);
}
