using Game.Core.Combat;

namespace Game.Core.Abilities;

/// <summary>
/// Предложение способностей после волны: несколько разных вариантов, из которых игрок берёт один.
/// Отбор: общие и привязанные к надетому оружию, ещё не взятые до предела. Выбор среди них — по весу.
/// </summary>
// static class — только статические методы, экземпляров нет; в C++ это функции в namespace.
public static class AbilityOffer
{
    /// <summary>Сколько вариантов предлагается обычно (DESIGN.md, 6.5: одна из трёх).</summary>
    public const int DefaultSize = 3;

    /// <summary>
    /// Выбирает до <paramref name="size"/> разных способностей. Взвешенная выборка без возвращения:
    /// каждая выпадает с вероятностью, пропорциональной весу среди ещё не выбранных кандидатов.
    /// Кандидатов меньше <paramref name="size"/> — вариантов столько, сколько кандидатов (может быть 0).
    /// При одном наборе, состоянии захода и зерне <paramref name="rng"/> результат один и тот же.
    /// </summary>
    /// <param name="equippedWeapons">Типы надетого оружия: от 0 до 2, могут совпадать.</param>
    /// <returns>Способности в порядке выбора, без повторов.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> меньше нуля.</exception>
    public static IReadOnlyList<AbilitySpec> Roll(
        AbilityPool pool,
        RunAbilities run,
        IEnumerable<WeaponType> equippedWeapons,
        Random rng,
        int size = DefaultSize)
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
            .Where(spec => (spec.Weapon is null || weapons.Contains(spec.Weapon.Value)) && run.CanTake(spec))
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
