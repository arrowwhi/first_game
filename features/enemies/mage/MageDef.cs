using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа скелета-мага: к полям EnemyDef добавляет сцену, радиус и задержку удара по площади.
/// Дальность каста, тайминги и урон у мага — общие поля атаки EnemyDef (AttackRange, AttackWindup,
/// AttackActiveTime, AttackCooldown, AttackDamage): других атак у него нет. <see cref="AreaAttackState"/>
/// получает числа через <see cref="IAreaAttackDef"/>. Экземпляр — data/enemies/skeleton_mage.tres.
/// </summary>
[GlobalClass]
public partial class MageDef : EnemyDef, IAreaAttackDef
{
    /// <summary>Сцена удара, её корень — AreaStrike. У мага своя наследуемая сцена с другим цветом круга.</summary>
    [ExportGroup("Удар по площади")]
    [Export] public PackedScene? AreaScene { get; set; }

    /// <summary>Радиус круга, м.</summary>
    [Export] public float AreaRadius { get; set; } = 2f;

    /// <summary>Сколько круг-предупреждение лежит на полу до удара, с: за это время из круга можно выйти.</summary>
    [Export] public float AreaDelay { get; set; } = 1f;

    // Явная реализация интерфейса (IAreaAttackDef.X): эти свойства видны только через интерфейс
    // и в инспектор не попадают. Похоже на private-переопределение виртуальной функции в C++.
    float IAreaAttackDef.AreaRange => AttackRange;
    float IAreaAttackDef.AreaWindup => AttackWindup;
    float IAreaAttackDef.AreaActiveTime => AttackActiveTime;
    float IAreaAttackDef.AreaCooldown => AttackCooldown;
    float IAreaAttackDef.AreaDamage => AttackDamage;
}
