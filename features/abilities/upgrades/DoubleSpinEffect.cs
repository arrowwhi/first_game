namespace Game.Abilities;

/// <summary>
/// Эффект «Двойного оборота» (<see cref="DoubleSpinDef"/>): на каждое применение вихря (<see cref="WhirlwindEffect.Spun"/>)
/// просит у вихря второй удар с задержкой Delay (<see cref="WhirlwindEffect.Strike"/>): числа и сцена — вихря,
/// удар идёт вместе с героем. Задержку отсчитывает сам удар по площади.
/// </summary>
public sealed class DoubleSpinEffect : UpgradeEffect<WhirlwindEffect>
{
    private readonly DoubleSpinDef _def;

    public DoubleSpinEffect(DoubleSpinDef def)
        : base(def)
    {
        _def = def;
    }

    protected override void OnTargetAttached(WhirlwindEffect target) => target.Spun += OnSpun;

    protected override void OnTargetDetached(WhirlwindEffect target) => target.Spun -= OnSpun;

    private void OnSpun() => Target?.Strike(_def.Delay, _def.DamageFactor);
}
