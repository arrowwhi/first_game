using Game.Core.Stats;

namespace Game.Core.Items;

/// <summary>
/// Бонус, который уже выпал на конкретном предмете: Id бонуса из набора, характеристика, вид
/// и итоговое значение с учётом уровня предмета. У именного предмета задаётся вручную.
/// </summary>
public sealed record AffixRoll
{
    /// <param name="affixId">Id бонуса (<see cref="AffixSpec.Id"/>). Не пустой.</param>
    /// <param name="stat">Какую характеристику меняет.</param>
    /// <param name="kind">Прибавка или процент.</param>
    /// <param name="value">Итоговое значение, уже с учётом уровня. Конечное.</param>
    /// <exception cref="ArgumentException">Пустой Id.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Значение не конечное или число вне перечисления.</exception>
    public AffixRoll(string affixId, StatId stat, ModifierKind kind, float value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(affixId);
        if (!Enum.IsDefined(stat))
            throw new ArgumentOutOfRangeException(nameof(stat), stat, "Неизвестная характеристика.");
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид модификатора.");
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "Значение должно быть конечным.");

        AffixId = affixId;
        Stat = stat;
        Kind = kind;
        Value = value;
    }

    public string AffixId { get; }

    public StatId Stat { get; }

    public ModifierKind Kind { get; }

    public float Value { get; }
}
