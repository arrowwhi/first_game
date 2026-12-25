using Game.Core.Combat;
using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Параметры удара по площади: где, какого радиуса, через сколько и с какими числами урона.
/// Заполняется инициализатором, как ProjectileLaunch.
/// </summary>
// readonly record struct — неизменяемая структура-значение; required — поле обязано быть задано в инициализаторе.
public readonly record struct AreaStrikeLaunch
{
    /// <summary>Центр удара в мире, обычно на полу.</summary>
    public required Vector3 Position { get; init; }

    /// <summary>Радиус удара, м.</summary>
    public required float Radius { get; init; }

    /// <summary>От установки до урона, с; 0 — сразу. Всё это время видно предупреждение.</summary>
    public float Delay { get; init; }

    /// <summary>Урон оружия до усиления характеристикой, крита и брони.</summary>
    public required float Damage { get; init; }

    /// <summary>Тип оружия: какая характеристика атакующего усиливает урон. null — остаётся тот, что задан в сцене удара.</summary>
    public WeaponType? WeaponType { get; init; }

    /// <summary>Маска зон получения урона, которые бьёт удар.</summary>
    public required uint TargetHurtboxMask { get; init; }

    /// <summary>Характеристики атакующего. null — без усиления и крита.</summary>
    public StatsComponent? AttackerStats { get; init; }

    /// <summary>Генератор крита оружия. null — у удара свой.</summary>
    public System.Random? CritRandom { get; init; }

    /// <summary>Каждое попадание критическое при любом шансе.</summary>
    public bool AlwaysCritical { get; init; }
}
