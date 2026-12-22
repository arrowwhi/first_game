using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект широкого замаха (<see cref="WideSwingDef"/>): ставит MeleeWeapon.ArcScale и RangeScale на оружие ближнего
/// боя героя в обоих слотах (1 + доля × взятия) и переставляет их на новое оружие по Hero.WeaponsChanged.
/// При отключении возвращает множители 1. Бьёт оружие только из рук, поэтому лук или посох в руках эффекта не видят.
/// </summary>
public sealed class WideSwingEffect : WeaponAbilityEffect
{
    private readonly WideSwingDef _def;

    public WideSwingEffect(WideSwingDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Множитель ширины зоны удара при нынешнем числе взятий.</summary>
    public float ArcScale => 1f + _def.ArcPercentPerTake * TimesTaken;

    /// <summary>Множитель глубины зоны удара при нынешнем числе взятий.</summary>
    public float RangeScale => 1f + _def.RangePercentPerTake * TimesTaken;

    protected override void OnTaken(int timesTaken)
    {
        if (IsAttached)
            Apply();
    }

    protected override void OnAttached()
    {
        // Герой может пережить эффект (перезапуск — новая сцена, но и отключение без неё): отписка в OnDetached.
        Context.Hero.WeaponsChanged += Apply;
        Apply();
    }

    protected override void OnDetached()
    {
        if (!GodotObject.IsInstanceValid(Context.Hero))
            return;
        Context.Hero.WeaponsChanged -= Apply;
        ForEachHeroWeapon<MeleeWeapon>(weapon =>
        {
            weapon.ArcScale = 1f;
            weapon.RangeScale = 1f;
        });
    }

    private void Apply()
    {
        ForEachHeroWeapon<MeleeWeapon>(weapon =>
        {
            weapon.ArcScale = ArcScale;
            weapon.RangeScale = RangeScale;
        });
    }
}
