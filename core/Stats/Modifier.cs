namespace Game.Core.Stats;

/// <summary>Как модификатор входит в итог характеристики. Числа явные, не переставлять.</summary>
public enum ModifierKind
{
    /// <summary>Прибавка к базе: +5 силы.</summary>
    Flat = 1,

    /// <summary>Доля от суммы базы и прибавок: 0,1 = +10%. Проценты складываются между собой.</summary>
    Percent = 2,
}

/// <summary>
/// Одно изменение одной характеристики. <see cref="Source"/> — тот, кто его повесил (предмет, способность):
/// по нему снимаются все модификаторы источника разом, сравнение идёт по ссылке.
/// </summary>
// record — класс с готовыми конструктором, сравнением по значению и ToString; свойства только для чтения.
// Ближе всего в C++ — неизменяемая struct с operator== = default.
public sealed record Modifier(StatId Stat, ModifierKind Kind, float Value, object Source);
