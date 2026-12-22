using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект «Защитной вспышки» (<see cref="ProtectiveFlashDef"/>): на каждое лечение (<see cref="HealEffect.Healed"/>)
/// даёт герою неуязвимость InvulnerableTime через HealthComponent.InvulnerableFor (уже идущую не укорачивает).
/// </summary>
public sealed class ProtectiveFlashEffect : UpgradeEffect<HealEffect>
{
    private readonly ProtectiveFlashDef _def;

    public ProtectiveFlashEffect(ProtectiveFlashDef def)
        : base(def)
    {
        _def = def;
    }

    protected override void OnTargetAttached(HealEffect target) => target.Healed += OnHealed;

    protected override void OnTargetDetached(HealEffect target) => target.Healed -= OnHealed;

    private void OnHealed(float amount)
    {
        if (GodotObject.IsInstanceValid(Context.Hero))
            Context.Hero.Health.InvulnerableFor(_def.InvulnerableTime);
    }
}
