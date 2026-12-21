using Game.Core.Combat;

namespace Game.Core.Abilities;

/// <summary>
/// Описание одной способности для правил выбора: вид, привязка к оружию, предел взятий, вес в предложении
/// и, у усиления, какую применяемую оно улучшает.
/// Эффекта здесь нет, только то, что нужно, чтобы решить, предлагать ли способность и можно ли её взять.
/// Позже ресурс <c>AbilityDef</c> в слое Godot будет отдавать эту запись через <c>ToSpec()</c>.
/// </summary>
// Не позиционная запись, а record с явным конструктором, как CombatRules: в конструкторе проверки,
// а свойства только get, поэтому выражение `with { ... }` не создаст запись в обход проверок.
// В C++ это класс с проверкой в конструкторе и одними const-геттерами.
public sealed record AbilitySpec
{
    /// <param name="id">Строковый Id способности, у ресурса равен имени файла. Не пустой.</param>
    /// <param name="kind">Пассивная, применяемая или усиление.</param>
    /// <param name="weapon">Тип оружия, к которому привязана способность; <c>null</c> — общая.</param>
    /// <param name="maxTakes">Сколько раз можно взять за заход. Не меньше 1; у применяемой ровно 1.</param>
    /// <param name="weight">Вес в предложении: чем больше, тем чаще выпадает. Конечный и больше нуля.</param>
    /// <param name="upgrades">
    /// Только у усиления: Id применяемой способности, которую оно улучшает. Не пустой и не равен своему Id.
    /// У пассивной и применяемой — <c>null</c>.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Пустой Id; применяемая с пределом больше 1; у усиления нет <paramref name="upgrades"/> или он равен своему Id;
    /// у пассивной или применяемой задан <paramref name="upgrades"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Предел меньше 1, вес не больше нуля или не конечный.</exception>
    // Параметр со значением по умолчанию — как в C++: при вызове его можно опустить.
    public AbilitySpec(string id, AbilityKind kind, WeaponType? weapon, int maxTakes, float weight, string? upgrades = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        // IsDefined отсекает числа вне перечисления: enum в C# такой же «int с именами», как в C++.
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид способности.");
        if (weapon is { } type && !Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "Неизвестный тип оружия.");
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTakes, 1);
        // NaN не больше нуля, поэтому его ловит первая проверка; бесконечность — вторая.
        if (!(weight > 0f) || !float.IsFinite(weight))
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "Вес должен быть конечным и больше нуля.");
        // Повторное взятие применяемой не определено: второй слот с той же способностью бессмыслен.
        if (kind == AbilityKind.Active && maxTakes != 1)
            throw new ArgumentException("Применяемую способность можно взять только один раз.", nameof(maxTakes));
        if (kind == AbilityKind.Upgrade)
        {
            if (string.IsNullOrWhiteSpace(upgrades))
                throw new ArgumentException($"Усиление {id} должно указывать Id применяемой способности.", nameof(upgrades));
            if (upgrades == id)
                throw new ArgumentException($"Усиление {id} не может улучшать само себя.", nameof(upgrades));
        }
        else if (upgrades is not null)
        {
            throw new ArgumentException($"Способность {id} не усиление: улучшаемая способность задаётся только усилению.", nameof(upgrades));
        }

        Id = id;
        Kind = kind;
        Weapon = weapon;
        MaxTakes = maxTakes;
        Weight = weight;
        Upgrades = upgrades;
    }

    public string Id { get; }

    public AbilityKind Kind { get; }

    /// <summary>
    /// <c>null</c> — общая способность, иначе предлагается, только если оружие этого типа надето.
    /// Действует для всех видов, у усиления тоже своё поле (обычно <c>null</c>).
    /// </summary>
    // WeaponType? у значимого типа — значение, которого может не быть, как std::optional<WeaponType>.
    public WeaponType? Weapon { get; }

    /// <summary>
    /// Сколько раз можно взять за заход. Это данные: числовым пассивным и усилениям обычно 3,
    /// меняющим механику 1, дополнительной жизни 2, применяемой всегда 1. Особых случаев по Id в коде нет.
    /// </summary>
    public int MaxTakes { get; }

    /// <summary>Вес редкости в предложении: больше — чаще. Сравнивается только с весами других кандидатов.</summary>
    public float Weight { get; }

    /// <summary>
    /// У усиления — Id применяемой способности, которую оно улучшает; у остальных видов <c>null</c>.
    /// Что такая применяемая есть в наборе, проверяет <see cref="AbilityPool"/>.
    /// </summary>
    // string? — ссылка, которой разрешено быть null (nullable reference types); в C++ ближе всего const char*, который бывает nullptr.
    public string? Upgrades { get; }
}
