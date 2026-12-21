using System.Globalization;
using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Цены предметов в магазине (DESIGN.md, 9): цена зависит от уровня и редкости, продажа — за долю цены.
/// Логика принимает числа как данные.
/// <para>
/// ЧЕРНОВИК формулы, по образцу роста предметов (DESIGN.md, 6.3):
/// <c>покупка = round(BasePrice × множитель редкости × (1 + LevelGrowth × (уровень − 1)))</c>,
/// округление к ближайшему, половина — от нуля; <c>продажа = floor(покупка × SellFraction)</c>.
/// База предмета (меч или амулет) на цену не влияет.
/// </para>
/// </summary>
// Класс, а не record: внутри словарь, и сравнение record по значению сравнило бы его по ссылке.
public sealed class PriceRules
{
    private readonly Dictionary<Rarity, float> _rarityMultipliers;

    /// <param name="basePrice">Цена обычного предмета уровня 1. Не меньше нуля.</param>
    /// <param name="levelGrowth">Рост цены за уровень: 0,5 = +50% за каждый уровень сверх первого. Конечный, не меньше нуля.</param>
    /// <param name="rarityMultipliers">Множитель цены для <b>каждой</b> редкости. Конечный, не меньше нуля.</param>
    /// <param name="sellFraction">Доля цены покупки, за которую предмет продаётся. В [0, 1].</param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или ключ вне перечисления.</exception>
    /// <exception cref="ArgumentException">Для какой-то редкости нет множителя.</exception>
    public PriceRules(int basePrice, float levelGrowth, IReadOnlyDictionary<Rarity, float> rarityMultipliers, float sellFraction)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(basePrice);
        if (!(levelGrowth >= 0f) || !float.IsFinite(levelGrowth))
            throw new ArgumentOutOfRangeException(nameof(levelGrowth), levelGrowth, "Рост цены должен быть конечным и не меньше нуля.");
        ArgumentNullException.ThrowIfNull(rarityMultipliers);
        if (!(sellFraction >= 0f && sellFraction <= 1f))
            throw new ArgumentOutOfRangeException(nameof(sellFraction), sellFraction, "Доля продажи должна быть в [0, 1].");

        _rarityMultipliers = new Dictionary<Rarity, float>();
        foreach ((Rarity rarity, float multiplier) in rarityMultipliers)
        {
            if (!Enum.IsDefined(rarity))
                throw new ArgumentOutOfRangeException(nameof(rarityMultipliers), rarity, "Неизвестная редкость.");
            if (!(multiplier >= 0f) || !float.IsFinite(multiplier))
                throw new ArgumentOutOfRangeException(nameof(rarityMultipliers), multiplier, $"Множитель {rarity} должен быть конечным и не меньше нуля.");
            _rarityMultipliers[rarity] = multiplier;
        }

        foreach (Rarity rarity in Enum.GetValues<Rarity>())
        {
            if (!_rarityMultipliers.ContainsKey(rarity))
                throw new ArgumentException($"Нет множителя цены для редкости {rarity}.", nameof(rarityMultipliers));
        }

        BasePrice = basePrice;
        LevelGrowth = levelGrowth;
        SellFraction = sellFraction;
    }

    public int BasePrice { get; }

    public float LevelGrowth { get; }

    public float SellFraction { get; }

    /// <summary>Множитель цены редкости.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Редкость вне перечисления.</exception>
    public float RarityMultiplier(Rarity rarity) =>
        _rarityMultipliers.TryGetValue(rarity, out float multiplier)
            ? multiplier
            : throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость.");

    /// <summary>Цена покупки предмета такого уровня и редкости.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1 или редкость вне перечисления.</exception>
    /// <exception cref="OverflowException">Цена не помещается в <c>int</c>.</exception>
    public int BuyPrice(int level, Rarity rarity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        // decimal — десятичное число с плавающей точкой (128 бит), в стандарте C++ аналога нет.
        // Считаем в нём, чтобы половина при округлении цены оставалась ровной половиной, а не 0,4999999.
        decimal price = BasePrice * ToDecimal(RarityMultiplier(rarity)) * (1m + ToDecimal(LevelGrowth) * (level - 1));
        // Приведение decimal → int само бросает OverflowException, если число не помещается.
        return (int)Math.Round(price, MidpointRounding.AwayFromZero);
    }

    /// <summary>Цена покупки этого предмета: по его уровню и редкости.</summary>
    /// <exception cref="OverflowException">Цена не помещается в <c>int</c>.</exception>
    public int BuyPrice(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return BuyPrice(item.Level, item.Rarity);
    }

    /// <summary>Цена продажи: <c>floor(цена покупки × SellFraction)</c>.</summary>
    /// <exception cref="OverflowException">Цена покупки не помещается в <c>int</c>.</exception>
    public int SellPrice(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        // decimal по той же причине, что в BuyPrice: 100 × 0,7f даёт ровно 70, а не 69,99999.
        return (int)Math.Floor(BuyPrice(item) * ToDecimal(SellFraction));
    }

    // Число из данных записано десятично (0,7), а float хранит ближайшее двоичное (0,699999988…).
    // Кратчайшая запись float, которая читается обратно в то же число, и есть задуманное значение:
    // её и переводим в decimal. Прямое приведение (decimal)0.7f дало бы 0,699999988….
    // Переполнение decimal (число больше ~7,9e28) бросает OverflowException.
    private static decimal ToDecimal(float value) =>
        decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
}
