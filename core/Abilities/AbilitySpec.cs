using Game.Core.Combat;

namespace Game.Core.Abilities;

/// <summary>
/// Описание одной способности для правил выбора: вид, привязка к оружию, предел взятий и вес в предложении.
/// Эффекта здесь нет, только то, что нужно, чтобы решить, предлагать ли способность и можно ли её взять.
/// Позже ресурс <c>AbilityDef</c> в слое Godot будет отдавать эту запись через <c>ToSpec()</c>.
/// </summary>
// Не позиционная запись, а record с явным конструктором, как CombatRules: в конструкторе проверки,
// а свойства только get, поэтому выражение `with { ... }` не создаст запись в обход проверок.
// В C++ это класс с проверкой в конструкторе и одними const-геттерами.
public sealed record AbilitySpec
{
    /// <param name="id">Строковый Id способности, у ресурса равен имени файла. Не пустой.</param>
    /// <param name="kind">Пассивная или применяемая.</param>
    /// <param name="weapon">Тип оружия, к которому привязана способность; <c>null</c> — общая.</param>
    /// <param name="maxTakes">Сколько раз можно взять за заход. Не меньше 1; у применяемой ровно 1.</param>
    /// <param name="weight">Вес в предложении: чем больше, тем чаще выпадает. Конечный и больше нуля.</param>
    /// <exception cref="ArgumentException">Пустой Id или применяемая с пределом больше 1.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Предел меньше 1, вес не больше нуля или не конечный.</exception>
    public AbilitySpec(string id, AbilityKind kind, WeaponType? weapon, int maxTakes, float weight)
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

        Id = id;
        Kind = kind;
        Weapon = weapon;
        MaxTakes = maxTakes;
        Weight = weight;
    }

    public string Id { get; }

    public AbilityKind Kind { get; }

    /// <summary><c>null</c> — общая способность, иначе предлагается, только если оружие этого типа надето.</summary>
    // WeaponType? у значимого типа — значение, которого может не быть, как std::optional<WeaponType>.
    public WeaponType? Weapon { get; }

    /// <summary>
    /// Сколько раз можно взять за заход. Это данные: числовым обычно 3, меняющим механику 1,
    /// дополнительной жизни 2. Особых случаев по Id в коде нет.
    /// </summary>
    public int MaxTakes { get; }

    /// <summary>Вес редкости в предложении: больше — чаще. Сравнивается только с весами других кандидатов.</summary>
    public float Weight { get; }
}
