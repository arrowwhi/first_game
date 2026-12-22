using Godot;

namespace Game.Weapons;

/// <summary>
/// Оружие ближнего боя: к общим полям WeaponDef добавляет тайминги замаха.
/// Все времена — при скорости атаки владельца 1, оружие делит их на Weapon.AttackSpeed.
/// Задержка между началами ударов отдельно не задаётся: это 1 / AttackSpeed ресурса.
/// </summary>
[GlobalClass]
public partial class MeleeWeaponDef : WeaponDef
{
    /// <summary>От начала замаха до включения зоны атаки, с.</summary>
    [Export] public float WindupTime { get; set; } = 0.1f;

    /// <summary>Сколько зона атаки остаётся включённой, с.</summary>
    [Export] public float ActiveTime { get; set; } = 0.15f;

    /// <summary>Полная длина замаха, с. По её истечении приходит AttackEnded.</summary>
    [Export] public float SwingDuration { get; set; } = 0.5f;
}
