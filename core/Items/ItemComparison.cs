using Game.Core.Stats;

namespace Game.Core.Items;

/// <summary>
/// Сравнение предмета-кандидата с надетым (DESIGN.md, 6.3; лагерь — PLAN.md, шаг 10): насколько изменятся
/// главные свойства и бонусы, если надеть кандидата вместо надетого. Только считает, ничего не меняет.
/// <para>
/// Главные свойства (<see cref="ItemProperty"/>) берутся у обоих предметов: объединение свойств их типов,
/// по возрастанию числа свойства. Бонусы складываются по паре «характеристика + вид»: два бонуса к Силе на одном
/// предмете дали бы одну строку с суммой. Бонус, которого у одного из предметов нет, считается у него равным нулю.
/// Броня и прочность, которые предмет вешает модификаторами, сюда не входят: это главные свойства.
/// </para>
/// Надетого может не быть (<c>null</c>, место пусто): тогда у него все числа равны нулю.
/// Разница <c>Delta = Candidate − Equipped</c>: больше нуля — кандидат лучше (у всех свойств и характеристик больше — лучше).
/// </summary>
public sealed class ItemComparison
{
    private ItemComparison(ItemInstance candidate, ItemInstance? equipped, PropertyDelta[] properties, StatDelta[] stats)
    {
        Candidate = candidate;
        Equipped = equipped;
        Properties = properties;
        Stats = stats;
    }

    public ItemInstance Candidate { get; }

    /// <summary>Надетый предмет; <c>null</c> — место пусто.</summary>
    public ItemInstance? Equipped { get; }

    /// <summary>Главные свойства по возрастанию числа <see cref="ItemProperty"/>.</summary>
    public IReadOnlyList<PropertyDelta> Properties { get; }

    /// <summary>Бонусы, сложенные по характеристике и виду, по возрастанию <see cref="StatId"/>, затем вида.</summary>
    public IReadOnlyList<StatDelta> Stats { get; }

    /// <summary>Сравнивает кандидата с надетым. Типы предметов не проверяются: сравнить можно любые два.</summary>
    /// <param name="candidate">Что собираются надеть.</param>
    /// <param name="equipped">Что надето сейчас; <c>null</c> — ничего.</param>
    /// <exception cref="ArgumentNullException">Кандидат равен <c>null</c>.</exception>
    public static ItemComparison Compare(ItemInstance candidate, ItemInstance? equipped)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        // SortedSet — упорядоченное множество, как std::set: объединение без повторов сразу по возрастанию.
        var propertyKeys = new SortedSet<ItemProperty>(candidate.Slot.MainProperties());
        if (equipped is not null)
            propertyKeys.UnionWith(equipped.Slot.MainProperties());

        PropertyDelta[] properties = propertyKeys
            .Select(p => new PropertyDelta(p, candidate.ValueOf(p), equipped?.ValueOf(p) ?? 0f))
            .ToArray();

        Dictionary<(StatId, ModifierKind), float> candidateStats = SumAffixes(candidate);
        Dictionary<(StatId, ModifierKind), float> equippedStats = equipped is null ? new() : SumAffixes(equipped);

        // Кортежи сравниваются по полям слева направо, как std::pair: сначала характеристика, потом вид.
        StatDelta[] stats = candidateStats.Keys
            .Union(equippedStats.Keys)
            .Order()
            .Select(key => new StatDelta(
                key.Item1,
                key.Item2,
                candidateStats.GetValueOrDefault(key),
                equippedStats.GetValueOrDefault(key)))
            .ToArray();

        return new ItemComparison(candidate, equipped, properties, stats);
    }

    private static Dictionary<(StatId, ModifierKind), float> SumAffixes(ItemInstance item)
    {
        var sums = new Dictionary<(StatId, ModifierKind), float>();
        foreach (AffixRoll affix in item.Affixes)
            sums[(affix.Stat, affix.Kind)] = sums.GetValueOrDefault((affix.Stat, affix.Kind)) + affix.Value;
        return sums;
    }
}

/// <summary>Одно главное свойство в сравнении: значение у кандидата, у надетого и разница.</summary>
// Позиционный record: конструктор и свойства только для чтения пишет компилятор, как у Modifier.
public sealed record PropertyDelta(ItemProperty Property, float Candidate, float Equipped)
{
    /// <summary>Кандидат минус надетый: больше нуля — кандидат лучше.</summary>
    public float Delta => Candidate - Equipped;
}

/// <summary>Сумма бонусов к одной характеристике одного вида: у кандидата, у надетого и разница.</summary>
public sealed record StatDelta(StatId Stat, ModifierKind Kind, float Candidate, float Equipped)
{
    /// <summary>Кандидат минус надетый: больше нуля — кандидат лучше.</summary>
    public float Delta => Candidate - Equipped;
}
