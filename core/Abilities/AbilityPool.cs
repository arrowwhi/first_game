using System.Diagnostics.CodeAnalysis;

namespace Game.Core.Abilities;

/// <summary>
/// Набор способностей, из которого строится предложение. Приходит как данные (позже — из ресурса-списка),
/// папка не сканируется. Порядок сохраняется как задан: от него зависит, какой результат даст
/// выборка при одном и том же зерне.
/// </summary>
public sealed class AbilityPool
{
    private readonly AbilitySpec[] _all;
    private readonly Dictionary<string, AbilitySpec> _byId = new();

    /// <exception cref="ArgumentException">
    /// Два описания с одним Id или усиление, которое ссылается на способность, отсутствующую в наборе
    /// или не применяемую.
    /// </exception>
    /// <exception cref="ArgumentNullException">Набор или один из его элементов равен <c>null</c>.</exception>
    // IEnumerable<T> — любая последовательность, которую можно пройти foreach, как пара итераторов в C++.
    public AbilityPool(IEnumerable<AbilitySpec> abilities)
    {
        ArgumentNullException.ThrowIfNull(abilities);

        // Своя копия: набор не меняется после создания, даже если вызывающий поправит свой список.
        _all = abilities.ToArray();
        foreach (AbilitySpec spec in _all)
        {
            if (spec is null)
                throw new ArgumentNullException(nameof(abilities), "В наборе есть пустой элемент.");
            if (!_byId.TryAdd(spec.Id, spec))
                throw new ArgumentException($"Способность {spec.Id} встречается в наборе дважды.", nameof(abilities));
        }

        // Ссылки усилений проверяются вторым проходом, когда собран весь набор:
        // применяемая может стоять в списке и после своего усиления.
        foreach (AbilitySpec spec in _all)
        {
            if (spec.Kind != AbilityKind.Upgrade)
                continue;
            // Upgrades у усиления не null: это проверил конструктор AbilitySpec; ! снимает предупреждение компилятора.
            if (!_byId.TryGetValue(spec.Upgrades!, out AbilitySpec? target))
                throw new ArgumentException(
                    $"Усиление {spec.Id} ссылается на способность {spec.Upgrades}, которой нет в наборе.", nameof(abilities));
            if (target.Kind != AbilityKind.Active)
                throw new ArgumentException(
                    $"Усиление {spec.Id} ссылается на {spec.Upgrades}, а она не применяемая.", nameof(abilities));
        }
    }

    /// <summary>Все способности в исходном порядке.</summary>
    // IReadOnlyList<T> — список только для чтения, примерно const std::vector<T>& наружу.
    public IReadOnlyList<AbilitySpec> All => _all;

    /// <exception cref="KeyNotFoundException">Способности с таким Id в наборе нет.</exception>
    public AbilitySpec Get(string id) =>
        _byId.TryGetValue(id, out AbilitySpec? spec)
            ? spec
            : throw new KeyNotFoundException($"Способности {id} в наборе нет.");

    /// <summary>Возвращает false, если способности с таким Id нет; тогда <paramref name="spec"/> равен <c>null</c>.</summary>
    // [MaybeNullWhen(false)] подсказывает компилятору: при false out-параметр может быть null.
    public bool TryGet(string id, [MaybeNullWhen(false)] out AbilitySpec spec) => _byId.TryGetValue(id, out spec);
}
