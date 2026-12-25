using Game.Core.Combat;
using Game.Player;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Верный крит на низком здоровье (<see cref="LowHealthCritTalentDef"/>): флаг на оружии ближнего боя героя, а не
/// шанс крита в характеристиках — тот усилил бы и огненный шар с мечом в руках.
/// </summary>
public sealed class LowHealthCritTalentEffect : HealthTalentEffect
{
    protected override void OnEnabled()
    {
        base.OnEnabled();
        Context.Hero.WeaponsChanged += OnNumbersChanged;
    }

    protected override void OnDisabled()
    {
        base.OnDisabled();
        if (GodotObject.IsInstanceValid(Context.Hero))
            Context.Hero.WeaponsChanged -= OnNumbersChanged;
    }

    protected override void OnHealthChanged(float current, float max) =>
        SetCritical(HealthMath.IsBelow(current, max, Value(LowHealthCritTalentDef.Health)));

    protected override void Clear() => SetCritical(false);

    private void SetCritical(bool critical)
    {
        for (int i = 0; i < Hero.SlotCount; i++)
        {
            if (Context.Hero.GetWeapon(i) is MeleeWeapon weapon && GodotObject.IsInstanceValid(weapon))
                weapon.AlwaysCritical = critical;
        }
    }
}
