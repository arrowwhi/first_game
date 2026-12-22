namespace Game.Weapons;

/// <summary>
/// Форма атаки магического оружия. В .tres хранится числом: значения не переставлять и не переиспользовать.
/// Объявлена в слое Godot, а не в Core: форму читает только узел MagicWeapon, правил с числами о ней в Core нет.
/// </summary>
public enum MagicForm
{
    /// <summary>Снаряд, который доворачивает к ближайшей цели (HomingProjectile).</summary>
    Homing = 0,

    /// <summary>Удар по площади в точке прицела после задержки (AreaStrike).</summary>
    Area = 1,
}
