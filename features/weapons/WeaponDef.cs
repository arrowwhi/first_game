using Game.Core.Combat;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Описание оружия: тип, числа на уровне предмета 1, сцена поведения и модель для руки.
/// Общие поля здесь, особенное для типа — в наследниках: MeleeWeaponDef (тайминги замаха),
/// RangedWeaponDef и MagicWeaponDef (их добавляют ветки дальнобойного и магического оружия).
/// Экземпляры лежат в data/weapons/. Во время игры только читается: ресурс общий для всех, кто его загрузил,
/// а урон на уровне предмета приходит в узел оружия через Weapon.Damage.
/// </summary>
// Наследники ресурса работают как наследники класса в C++: поле типа WeaponDef принимает и MeleeWeaponDef,
// а в .tres записан скрипт конкретного наследника.
[GlobalClass]
public partial class WeaponDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Название для интерфейса: HUD слотов оружия, отладочная панель.</summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>Тип оружия: какая характеристика владельца усиливает урон. В .tres хранится числом.</summary>
    [Export] public WeaponType Type { get; set; } = WeaponType.Melee;

    /// <summary>Урон оружия на уровне 1: до усиления характеристикой, крита и брони.</summary>
    [Export] public float Damage { get; set; } = 10f;

    /// <summary>Ударов (выстрелов) в секунду при скорости атаки владельца 1. Та же единица, что ItemBaseSpec.AttackSpeed.</summary>
    [Export] public float AttackSpeed { get; set; } = 1f;

    /// <summary>Дальность атаки, м: у ближнего боя дальняя грань зоны удара, у снаряда наибольший путь.</summary>
    [Export] public float Range { get; set; } = 2f;

    /// <summary>
    /// Модель оружия для руки владельца. Может быть пустой. В руку её ставит владелец: герой кладёт экземпляр
    /// под кость handslot_r (узел WeaponHold) и показывает только модель текущего оружия.
    /// </summary>
    [Export] public PackedScene? Model { get; set; }

    /// <summary>
    /// Поворот и сдвиг модели относительно хвата руки. Единичный — как держит меч Knight.glb (у пропов KayKit
    /// ось +Y модели уходит вперёд от кисти). Посоху его задают, чтобы навершие смотрело вверх.
    /// </summary>
    [Export] public Transform3D ModelTransform { get; set; } = Transform3D.Identity;

    /// <summary>Сцена поведения оружия, её корень — наследник Weapon. Владелец создаёт оружие из неё.</summary>
    [Export] public PackedScene? WeaponScene { get; set; }

    /// <summary>Клип владельца для атаки этим оружием (у героя — имя анимации Knight.glb).</summary>
    [Export] public StringName AttackAnimation { get; set; } = new();
}
