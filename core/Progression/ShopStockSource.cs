using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Из чего магазин собирает ассортимент (<see cref="Shop.Restock(int, ShopStockSource, Random)"/>): список баз
/// и для каждой базы свой набор бонусов. Набор привязан к базе, а не к типу предмета: у оружия он свой
/// на каждый тип (ближний бой, лук, посох), и по одному <see cref="ItemSlot"/> его не выбрать.
/// <para>
/// Слой Godot собирает источник из данных предметов: <c>new ShopStockSource(db.BaseSpecs(), db.AffixesFor)</c>.
/// Наборы запрашиваются один раз, при создании: дальше источник от данных не зависит.
/// </para>
/// </summary>
public sealed class ShopStockSource
{
    private readonly ItemBaseSpec[] _bases;
    private readonly IReadOnlyList<AffixSpec>[] _affixes;

    /// <param name="bases">Из каких баз выбирать, равновероятно. Не пустой, без <c>null</c>.</param>
    /// <param name="affixesFor">
    /// Набор бонусов базы. Вызывается по разу на каждую базу; <c>null</c> или пустой список — у предметов
    /// этой базы бонусов нет.
    /// </param>
    /// <exception cref="ArgumentNullException">Аргумент или база равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Список баз пуст.</exception>
    // Func<ItemBaseSpec, IReadOnlyList<AffixSpec>?> — делегат «функция от базы», как std::function в C++.
    // Метод другого объекта (db.AffixesFor) подставляется по имени, без лямбды.
    public ShopStockSource(IEnumerable<ItemBaseSpec> bases, Func<ItemBaseSpec, IReadOnlyList<AffixSpec>?> affixesFor)
    {
        ArgumentNullException.ThrowIfNull(bases);
        ArgumentNullException.ThrowIfNull(affixesFor);

        _bases = bases.ToArray();
        if (_bases.Length == 0)
            throw new ArgumentException("Список баз пуст: магазину не из чего собирать предметы.", nameof(bases));
        if (_bases.Any(b => b is null))
            throw new ArgumentNullException(nameof(bases), "В списке баз есть пустой элемент.");

        // Копия каждого набора: источник не должен меняться, если вызывающий потом поменяет свой список.
        _affixes = _bases.Select(b => (IReadOnlyList<AffixSpec>)(affixesFor(b)?.ToArray() ?? [])).ToArray();
    }

    /// <summary>Базы по порядку. Только для чтения.</summary>
    public IReadOnlyList<ItemBaseSpec> Bases => _bases;

    /// <summary>Набор бонусов базы с номером <paramref name="index"/> в <see cref="Bases"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне списка.</exception>
    public IReadOnlyList<AffixSpec> AffixesAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _bases.Length);
        return _affixes[index];
    }
}
