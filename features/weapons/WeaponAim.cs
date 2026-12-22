using Godot;

namespace Game.Weapons;

/// <summary>
/// Куда целится владелец оружия: точка на плоскости прицела, точка пола и есть ли прицел вообще.
/// Владелец (герой) считает обе точки сам и отдаёт их в Weapon.TryAttack: оружие не знает про камеру и курсор.
/// Ближний бой прицел не смотрит, дальнобойное берёт AimPoint, удар по площади — FloorPoint.
/// </summary>
// readonly record struct — неизменяемая структура-значение с готовыми ==, ToString и конструктором из списка полей:
// в C++ ближе всего struct с const-полями и operator== = default. Копируется по значению, в куче не живёт.
// Из GDScript такой тип не виден: для проверок есть Weapon.TryAttackAt и Hero.AimAtWorldPoint.
public readonly record struct WeaponAim(Vector3 AimPoint, Vector3 FloorPoint, bool HasAim)
{
    /// <summary>
    /// Прицела нет (курсор в мёртвой зоне или ещё ни разу не попал на плоскость): AimPoint — впереди владельца
    /// на дальности оружия и на высоте прицела, FloorPoint — под ногами владельца.
    /// </summary>
    /// <param name="origin">Ноги владельца в мире.</param>
    /// <param name="forward">Куда смотрит владелец; берётся только горизонтальная часть.</param>
    /// <param name="range">Дальность оружия, м.</param>
    /// <param name="aimHeight">Высота плоскости прицела над ногами, м.</param>
    public static WeaponAim None(Vector3 origin, Vector3 forward, float range, float aimHeight)
    {
        forward.Y = 0f;
        forward = forward.IsZeroApprox() ? Vector3.Forward : forward.Normalized();
        return new WeaponAim(origin + forward * range + Vector3.Up * aimHeight, origin, false);
    }
}
