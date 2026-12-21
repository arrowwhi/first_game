namespace Game.Core.Progression;

/// <summary>
/// Ступени сложности (DESIGN.md, 9): список параметров по ступеням, ступень 1 — первая в списке.
/// Логика принимает их как данные.
/// <para>
/// ЧЕРНОВИК: ступеней ровно столько, сколько записей в списке. Это и предел открытия
/// (<see cref="DifficultyTiers.MarkCleared"/> на последней ступени ничего не открывает), и граница запроса:
/// за пределами списка — исключение, без экстраполяции.
/// </para>
/// </summary>
public sealed class DifficultyRules
{
    private readonly TierSpec[] _tiers;

    /// <param name="tiers">Параметры ступеней по порядку, начиная со ступени 1. Не пустой, без <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">Список или элемент равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Список пуст.</exception>
    public DifficultyRules(IEnumerable<TierSpec> tiers)
    {
        ArgumentNullException.ThrowIfNull(tiers);
        // Своя копия: правила не меняются, даже если вызывающий потом поправит свой список.
        _tiers = tiers.ToArray();
        if (_tiers.Length == 0)
            throw new ArgumentException("Нужна хотя бы одна ступень.", nameof(tiers));
        if (_tiers.Any(t => t is null))
            throw new ArgumentNullException(nameof(tiers), "В списке ступеней есть пустой элемент.");
    }

    /// <summary>Сколько всего ступеней; высшая ступень равна этому числу.</summary>
    public int MaxTier => _tiers.Length;

    /// <summary>Параметры ступени.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Ступень вне [1, <see cref="MaxTier"/>].</exception>
    public TierSpec Tier(int tier)
    {
        CheckTier(tier);
        return _tiers[tier - 1];
    }

    /// <summary>Уровень предметов, которые появляются на ступени: равен номеру ступени (DESIGN.md, 6.3 и 9).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Ступень вне [1, <see cref="MaxTier"/>].</exception>
    public int ItemLevelForTier(int tier)
    {
        CheckTier(tier);
        return tier;
    }

    // internal: ей же пользуется DifficultyTiers, чтобы правило границ было одно.
    internal void CheckTier(int tier, string paramName = "tier")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tier, 1, paramName);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tier, MaxTier, paramName);
    }
}
