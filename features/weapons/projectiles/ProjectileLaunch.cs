using Game.Core.Combat;
using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Параметры запуска снаряда: откуда, куда, как быстро, как далеко и с какими числами урона.
/// Заполняется инициализатором: <c>new ProjectileLaunch { Position = ..., Direction = ..., ... }</c>.
/// </summary>
// readonly record struct — неизменяемая структура-значение, как struct с const-полями в C++;
// required — поле обязано быть задано в инициализаторе, иначе ошибка компиляции.
public readonly record struct ProjectileLaunch
{
    /// <summary>Начальная позиция в мире.</summary>
    public required Vector3 Position { get; init; }

    /// <summary>Направление полёта; длина любая, снаряд нормирует сам. Нулевое — ошибка запуска.</summary>
    public required Vector3 Direction { get; init; }

    /// <summary>Скорость, м/с.</summary>
    public required float Speed { get; init; }

    /// <summary>Наибольший путь, м: пролетев его, снаряд исчезает. Обычно WeaponDef.Range.</summary>
    public required float MaxRange { get; init; }

    /// <summary>Урон оружия до усиления характеристикой, крита и брони.</summary>
    public required float Damage { get; init; }

    /// <summary>Тип оружия: какая характеристика атакующего усиливает урон. null — остаётся тот, что задан в сцене снаряда.</summary>
    // WeaponType? у перечисления — значение, которого может не быть, как std::optional<WeaponType>.
    public WeaponType? WeaponType { get; init; }

    /// <summary>Маска зон получения урона, которые бьёт снаряд: Layers.EnemyHurtbox у героя, Layers.HeroHurtbox у врагов.</summary>
    public required uint TargetHurtboxMask { get; init; }

    /// <summary>Характеристики атакующего. null — без усиления и крита.</summary>
    public StatsComponent? AttackerStats { get; init; }

    /// <summary>Правила боя. null — остаются те, что заданы в сцене снаряда.</summary>
    public CombatRulesDef? CombatRules { get; init; }

    /// <summary>Генератор крита оружия. null — у снаряда свой.</summary>
    public System.Random? CritRandom { get; init; }
}
