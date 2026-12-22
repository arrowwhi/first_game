using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Числа магазина (DESIGN.md, 9): сколько предметов в ассортименте и с какими весами выпадают редкости.
/// Какие базы и бонусы бывают, сюда не входит: их передают в <c>Shop.Restock</c> (<see cref="ShopStockSource"/>), тем же списком,
/// что и для добычи.
/// </summary>
// Класс, а не record: внутри словарь, и сравнение record по значению сравнило бы его по ссылке.
public sealed class ShopRules
{
    /// <param name="stockSize">Сколько предметов в ассортименте после обновления. Не меньше 1.</param>
    /// <param name="rarityWeights">
    /// Веса редкостей для <see cref="ItemGenerator.RollRarity"/>: конечные, не меньше нуля, хотя бы один больше нуля.
    /// Редкость без веса в магазине не появляется.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Размер меньше 1, вес вне допустимого диапазона или ключ вне перечисления.</exception>
    /// <exception cref="ArgumentException">Все веса нулевые.</exception>
    public ShopRules(int stockSize, IReadOnlyDictionary<Rarity, float> rarityWeights)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stockSize, 1);
        // AsReadOnly — обёртка над своей копией: привести её обратно к Dictionary и поменять нельзя.
        RarityWeights = RarityWeightCheck.Copy(rarityWeights, nameof(rarityWeights)).AsReadOnly();
        StockSize = stockSize;
    }

    public int StockSize { get; }

    /// <summary>Веса редкостей. Только для чтения.</summary>
    public IReadOnlyDictionary<Rarity, float> RarityWeights { get; }
}
