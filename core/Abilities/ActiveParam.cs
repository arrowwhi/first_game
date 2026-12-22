namespace Game.Core.Abilities;

/// <summary>
/// Параметр применяемой способности, который меняют числовые усиления. Числа явные, не переставлять:
/// в .tres усиления хранится число.
/// </summary>
public enum ActiveParam
{
    /// <summary>Сила: урон (огненный шар, вихрь, ледяная волна) или сколько лечит лечение.</summary>
    Power = 1,

    /// <summary>Площадь: радиус удара.</summary>
    Area = 2,

    /// <summary>Перезарядка, с.</summary>
    Cooldown = 3,

    /// <summary>Цена в мане.</summary>
    ManaCost = 4,

    /// <summary>Длительность действия: замедление ледяной волны.</summary>
    Duration = 5,
}
