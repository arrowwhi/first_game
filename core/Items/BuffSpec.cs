using Game.Core.Stats;

namespace Game.Core.Items;

/// <summary>Одно изменение характеристики, которое даёт усиление: что, как и на сколько.</summary>
/// <param name="Stat">Какая характеристика.</param>
/// <param name="Kind">Прибавка или процент.</param>
/// <param name="Value">Значение. У процента — доля: 0,5 = +50%.</param>
public sealed record BuffEffect(StatId Stat, ModifierKind Kind, float Value);

/// <summary>
/// Временное усиление (DESIGN.md, 8): какой вид, сколько секунд действует и какие характеристики меняет.
/// Ресурс <c>BuffDef</c> в слое Godot отдаёт эту запись через <c>ToSpec()</c>. Время считает <see cref="BuffTimers"/>,
/// модификаторы для блока характеристик строит <see cref="CreateModifiers"/>.
/// </summary>
// Класс, а не record: внутри список, и сравнение record по значению сравнило бы его по ссылке.
public sealed class BuffSpec
{
    /// <param name="kind">Вид усиления.</param>
    /// <param name="duration">Длительность в секундах. Больше нуля, конечная.</param>
    /// <param name="effects">Изменения характеристик. Без <c>null</c>, характеристики и виды из перечислений, значения конечные.</param>
    /// <exception cref="ArgumentNullException">Список или его элемент равны <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Число вне перечисления, длительность или значение вне допустимого.</exception>
    public BuffSpec(BuffKind kind, float duration, IEnumerable<BuffEffect> effects)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестное усиление.");
        if (!(duration > 0f) || !float.IsFinite(duration))
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Длительность должна быть больше нуля и конечной.");
        ArgumentNullException.ThrowIfNull(effects);

        var copy = new List<BuffEffect>();
        foreach (BuffEffect effect in effects)
        {
            if (effect is null)
                throw new ArgumentNullException(nameof(effects), "В списке изменений есть пустой элемент.");
            if (!Enum.IsDefined(effect.Stat))
                throw new ArgumentOutOfRangeException(nameof(effects), effect.Stat, "Неизвестная характеристика.");
            if (!Enum.IsDefined(effect.Kind))
                throw new ArgumentOutOfRangeException(nameof(effects), effect.Kind, "Неизвестный вид модификатора.");
            if (!float.IsFinite(effect.Value))
                throw new ArgumentOutOfRangeException(nameof(effects), effect.Value, "Значение должно быть конечным.");
            copy.Add(effect);
        }

        Kind = kind;
        Duration = duration;
        Effects = copy.AsReadOnly();
    }

    public BuffKind Kind { get; }

    /// <summary>Длительность в секундах.</summary>
    public float Duration { get; }

    /// <summary>Изменения характеристик. Только для чтения.</summary>
    public IReadOnlyList<BuffEffect> Effects { get; }

    /// <summary>
    /// Модификаторы для блока характеристик с источником <paramref name="source"/>: по нему же они потом снимаются
    /// одним вызовом <see cref="StatBlock.RemoveBySource"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Источник равен <c>null</c>.</exception>
    public IReadOnlyList<Modifier> CreateModifiers(object source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Effects.Select(e => new Modifier(e.Stat, e.Kind, e.Value, source)).ToArray();
    }
}
