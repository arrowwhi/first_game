using Game.Core.Stats;

namespace Game.Core.Items;

/// <summary>
/// Описание одного случайного бонуса: какую характеристику он меняет, как и в каком диапазоне на уровне 1.
/// Набор бонусов слота — это просто список таких записей, он приходит в генератор как данные.
/// Позже ресурс <c>AffixDef</c> в слое Godot будет отдавать эту запись через <c>ToSpec()</c>.
/// </summary>
public sealed record AffixSpec
{
    /// <param name="id">Строковый Id бонуса, у ресурса равен имени файла. Не пустой.</param>
    /// <param name="stat">Какую характеристику меняет.</param>
    /// <param name="kind">Прибавка или процент, см. <see cref="ModifierKind"/>.</param>
    /// <param name="min">Нижняя граница значения на уровне 1. Конечная.</param>
    /// <param name="max">Верхняя граница значения на уровне 1. Конечная, не меньше <paramref name="min"/>.</param>
    /// <exception cref="ArgumentException">Пустой Id или <paramref name="min"/> больше <paramref name="max"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Граница не конечная или число вне перечисления.</exception>
    public AffixSpec(string id, StatId stat, ModifierKind kind, float min, float max)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!Enum.IsDefined(stat))
            throw new ArgumentOutOfRangeException(nameof(stat), stat, "Неизвестная характеристика.");
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид модификатора.");
        if (!float.IsFinite(min))
            throw new ArgumentOutOfRangeException(nameof(min), min, "Граница должна быть конечной.");
        if (!float.IsFinite(max))
            throw new ArgumentOutOfRangeException(nameof(max), max, "Граница должна быть конечной.");
        if (min > max)
            throw new ArgumentException($"Нижняя граница {min} больше верхней {max}.", nameof(min));

        Id = id;
        Stat = stat;
        Kind = kind;
        Min = min;
        Max = max;
    }

    public string Id { get; }

    public StatId Stat { get; }

    public ModifierKind Kind { get; }

    public float Min { get; }

    public float Max { get; }
}
