using Game.Core.Combat;
using Godot;

namespace Game.Shared;

/// <summary>
/// Приём лучника: перекат (DESIGN.md, 6.6). Нажатие ПКМ — рывок на <see cref="Distance"/> м за <see cref="Duration"/> с
/// в сторону движения (стоит — от курсора), на это время герой неуязвим и не атакует. В Core уходит через
/// <see cref="ToSpec"/> как <see cref="DodgeRollRules"/>.
/// </summary>
[GlobalClass]
public partial class DodgeRollMoveDef : HeroMoveDef
{
    /// <summary>Дальность рывка, м.</summary>
    [Export] public float Distance { get; set; } = 4f;

    /// <summary>Длительность рывка и неуязвимости, с.</summary>
    [Export] public float Duration { get; set; } = 0.3f;

    /// <summary>Перезарядка, с: отсчёт с начала рывка.</summary>
    [Export] public float Cooldown { get; set; } = 2.5f;

    /// <summary>
    /// Проходит ли рывок сквозь врагов: на время рывка тело героя не сталкивается с телами врагов (слой enemy).
    /// Сквозь стены рывок не проходит никогда.
    /// </summary>
    [Export] public bool PassThroughEnemies { get; set; } = true;

    /// <summary>Запись для Core. Неверные числа — исключение ArgumentOutOfRangeException из DodgeRollRules.</summary>
    public DodgeRollRules ToSpec() => new(Distance, Duration, Cooldown);
}
