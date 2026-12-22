using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа удара по площади для <see cref="AreaAttackState"/>: дальность каста, тайминги, урон, радиус, задержка
/// и сцена удара. Его реализует наследник EnemyDef того врага, у которого есть такой удар: маг (<see cref="MageDef"/>)
/// и, позже, босс. Состояние читает числа через этот интерфейс, а не через конкретный класс, поэтому
/// его можно поставить в сцену любого врага, чей ресурс реализует интерфейс.
/// </summary>
// Интерфейс C# — как абстрактный класс C++ из одних чисто виртуальных функций, только без полей:
// ресурс наследует EnemyDef и вдобавок «обещает» эти свойства.
public interface IAreaAttackDef
{
    /// <summary>Сцена удара, её корень — AreaStrike (features/weapons/magic/).</summary>
    PackedScene? AreaScene { get; }

    /// <summary>С какого расстояния до цели (по горизонтали между центрами) враг начинает каст, м.</summary>
    float AreaRange { get; }

    /// <summary>Жест каста до появления круга, с при скорости атаки 1.</summary>
    float AreaWindup { get; }

    /// <summary>Активная фаза атаки (круг уже поставлен), с при скорости атаки 1. На сам удар не влияет.</summary>
    float AreaActiveTime { get; }

    /// <summary>Пауза после активной фазы до следующего каста, с при скорости атаки 1. Не меньше AreaDelay.</summary>
    float AreaCooldown { get; }

    /// <summary>Урон удара до усиления Интеллектом, крита и брони цели.</summary>
    float AreaDamage { get; }

    /// <summary>Радиус круга, м.</summary>
    float AreaRadius { get; }

    /// <summary>Сколько круг-предупреждение лежит на полу до удара, с. От скорости атаки не зависит.</summary>
    float AreaDelay { get; }
}
