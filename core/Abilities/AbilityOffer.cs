using Game.Core.Combat;

namespace Game.Core.Abilities;

/// <summary>
/// Предложения способностей: несколько разных вариантов, из которых игрок берёт один.
/// Два вида выбора: обычный после волны (<see cref="RollRegular"/>: пассивные и усиления)
/// и выбор применяемой (<see cref="RollActive"/>). Когда какой вызывать — решают данные захода, не этот класс.
/// Отбор в обоих: подходит к надетому оружию и <see cref="RunAbilities.CanTake"/>. Выбор среди кандидатов — по весу.
/// </summary>
// static class — только статические методы, экземпляров нет; в C++ это функции в namespace.
public static class AbilityOffer
{
    /// <summary>Сколько вариантов предлагается обычно: одна из трёх.</summary>
    public const int DefaultSize = 3;

    /// <summary>
    /// Обычный выбор после волны: до <paramref name="size"/> разных пассивных способностей и усилений.
    /// Применяемых среди вариантов нет; усиления — только для применяемых, которые уже взяты.
    /// </summary>
    /// <param name="equippedWeapons">Типы надетого оружия: от 0 до 2, могут совпадать.</param>
    /// <returns>Способности в порядке выбора, без повторов; кандидатов меньше — вариантов меньше, может быть 0.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> меньше нуля.</exception>
    public static IReadOnlyList<AbilitySpec> RollRegular(
        AbilityPool pool,
        RunAbilities run,
        IEnumerable<WeaponType> equippedWeapons,
        Random rng,
        int size = DefaultSize) =>
        Roll(pool, run, equippedWeapons, rng, size, kind => kind is AbilityKind.Passive or AbilityKind.Upgrade);

    /// <summary>
    /// Выбор применяемой: до <paramref name="size"/> разных применяемых способностей, ещё не взятых.
    /// Оба слота заняты — пустой список.
    /// </summary>
    /// <param name="equippedWeapons">Типы надетого оружия: от 0 до 2, могут совпадать.</param>
    /// <returns>Способности в порядке выбора, без повторов; кандидатов меньше — вариантов меньше, может быть 0.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> меньше нуля.</exception>
    public static IReadOnlyList<AbilitySpec> RollActive(
        AbilityPool pool,
        RunAbilities run,
        IEnumerable<WeaponType> equippedWeapons,
        Random rng,
        int size = DefaultSize) =>
        Roll(pool, run, equippedWeapons, rng, size, kind => kind == AbilityKind.Active);

    // Взвешенная выборка без возвращения: каждая способность выпадает с вероятностью, пропорциональной
    // весу среди ещё не выбранных кандидатов. При одном наборе, состоянии захода и зерне результат один и тот же.
    // Func<AbilityKind, bool> — ссылка на функцию-предикат, как std::function<bool(AbilityKind)>.
    private static IReadOnlyList<AbilitySpec> Roll(
        AbilityPool pool,
        RunAbilities run,
        IEnumerable<WeaponType> equippedWeapons,
        Random rng,
        int size,
        Func<AbilityKind, bool> kindFits)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(equippedWeapons);
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentOutOfRangeException.ThrowIfNegative(size);

        // HashSet — множество на хеш-таблице, как std::unordered_set; повторы типов схлопываются.
        var weapons = new HashSet<WeaponType>(equippedWeapons);

        // Where/ToList — LINQ: ленивый фильтр по последовательности, как std::views::filter, и сбор в список.
        // Порядок кандидатов — порядок набора: от него зависит воспроизводимость при одном зерне.
        List<AbilitySpec> candidates = pool.All
            .Where(spec => kindFits(spec.Kind)
                && (spec.Weapon is null || weapons.Contains(spec.Weapon.Value))
                && run.CanTake(spec))
            .ToList();

        var offer = new List<AbilitySpec>(Math.Min(size, candidates.Count));
        while (offer.Count < size && candidates.Count > 0)
        {
            int index = PickWeighted(candidates, rng);
            offer.Add(candidates[index]);
            candidates.RemoveAt(index);
        }

        return offer;
    }

    // Один шаг выборки: точка на отрезке [0, сумма весов) и проход по накопленной сумме.
    // Считаем в double, чтобы сумма float-весов не теряла точность.
    private static int PickWeighted(List<AbilitySpec> candidates, Random rng)
    {
        double total = 0.0;
        foreach (AbilitySpec spec in candidates)
            total += spec.Weight;

        double point = rng.NextDouble() * total;
        double cumulative = 0.0;
        for (int i = 0; i < candidates.Count; i++)
        {
            cumulative += candidates[i].Weight;
            if (point < cumulative)
                return i;
        }

        // Из-за округления точка может не попасть ни в один отрезок: тогда берём последнего.
        return candidates.Count - 1;
    }
}
