namespace Game.Enemies;

/// <summary>
/// Числа рывка (<see cref="DashState"/>). Их даёт наследник EnemyDef врага с рывком: усиленный воин —
/// <see cref="EliteWarriorDef"/>, босс — свой наследник. Состояние читает их из Enemy.Def через этот интерфейс,
/// поэтому один и тот же DashState работает у любого врага, чей ресурс реализует IDashDef.
/// </summary>
// Интерфейс C# — как абстрактный класс C++ из одних чисто виртуальных функций, только без полей и без
// ромбовидного наследования: класс наследует один базовый класс и сколько угодно интерфейсов.
public interface IDashDef
{
    /// <summary>Подготовка: враг стоит, доворачивается к цели, на полу видна полоса броска, с.</summary>
    float DashWindup { get; }

    /// <summary>Скорость броска, м/с.</summary>
    float DashSpeed { get; }

    /// <summary>Ближе этого (по горизонтали между центрами) рывок не начинается, м. Больше AttackRange.</summary>
    float DashMinRange { get; }

    /// <summary>Дальше этого рывок не начинается; это же наибольший путь броска, м.</summary>
    float DashMaxRange { get; }

    /// <summary>Урон броска до усиления Силой, крита и брони цели. Наносится не больше одного раза за рывок.</summary>
    float DashDamage { get; }

    /// <summary>Пауза после броска: враг стоит, окно для ответного удара, с.</summary>
    float DashRecovery { get; }

    /// <summary>От начала подготовки до следующего рывка, с.</summary>
    float DashCooldown { get; }
}
