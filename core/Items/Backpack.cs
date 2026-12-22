namespace Game.Core.Items;

/// <summary>
/// Рюкзак: найденные и снятые предметы (DESIGN.md, 6.3 и 9). Список без пустых ячеек: предметы идут подряд,
/// удаление сдвигает следующие. Один экземпляр (по ссылке) лежит в рюкзаке не больше одного раза.
/// Отказ (рюкзак полон, предмет уже лежит) возвращается как <c>false</c> и ничего не меняет.
/// <para>
/// Предметов может быть больше вместимости: так загрузка сохранения кладёт снятое чужое оружие, когда места нет
/// (<see cref="AddOverflow"/>), чтобы предмет не пропал. Пока <see cref="Count"/> не меньше <see cref="Capacity"/>,
/// <see cref="TryAdd"/> отказывает; убирать, переставлять и надевать предметы можно как обычно.
/// </para>
/// </summary>
public sealed class Backpack
{
    /// <summary>Вместимость по умолчанию: 20 ячеек (DESIGN.md, 9).</summary>
    public const int DefaultCapacity = 20;

    private readonly List<ItemInstance> _items = new();

    // Обёртка только для чтения над тем же списком: не копия, видит все изменения.
    // В отличие от простого приведения к IReadOnlyList, её нельзя привести обратно к List и поменять.
    private readonly IReadOnlyList<ItemInstance> _view;

    /// <param name="capacity">Сколько предметов помещается. Не меньше 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Вместимость меньше 1.</exception>
    public Backpack(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
        _view = _items.AsReadOnly();
    }

    /// <summary>Содержимое изменилось. Приходит после того, как изменение применено.</summary>
    public event Action? Changed;

    public int Capacity { get; }

    public int Count => _items.Count;

    public bool IsFull => _items.Count >= Capacity;

    /// <summary>Сколько предметов ещё помещается; 0, если рюкзак полон или переполнен.</summary>
    public int FreeSlots => Math.Max(0, Capacity - _items.Count);

    /// <summary>Предметы по порядку ячеек. Вид только для чтения, как const std::vector& наружу.</summary>
    public IReadOnlyList<ItemInstance> Items => _view;

    /// <summary>Лежит ли в рюкзаке именно этот экземпляр (по ссылке).</summary>
    public bool Contains(ItemInstance item) => IndexOf(item) >= 0;

    /// <summary>Номер ячейки с этим экземпляром (по ссылке); -1 — такого нет.</summary>
    public int IndexOf(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        // ReferenceEquals сравнивает адреса, как два указателя в C++.
        return _items.FindIndex(x => ReferenceEquals(x, item));
    }

    /// <summary>Кладёт предмет в конец. Отказ, если рюкзак полон или этот экземпляр уже лежит.</summary>
    /// <returns><c>true</c> — положен, <c>false</c> — отказ.</returns>
    public bool TryAdd(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (IsFull || Contains(item))
            return false;

        _items.Add(item);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Убирает этот экземпляр. Возвращает false, если его не было.</summary>
    public bool Remove(ItemInstance item)
    {
        int index = IndexOf(item);
        if (index < 0)
            return false;

        RemoveAt(index);
        return true;
    }

    /// <summary>Убирает предмет из ячейки; следующие сдвигаются. Возвращает убранный.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне [0, Count).</exception>
    public ItemInstance RemoveAt(int index)
    {
        CheckIndex(index);
        ItemInstance item = _items[index];
        _items.RemoveAt(index);
        Changed?.Invoke();
        return item;
    }

    /// <summary>
    /// Меняет местами предметы двух ячеек. Число предметов не меняется, поэтому работает и в полном рюкзаке.
    /// Одна и та же ячейка — ничего не меняется, события нет.
    /// </summary>
    /// <returns><c>true</c> — поменялись, <c>false</c> — <paramref name="a"/> равен <paramref name="b"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне [0, Count).</exception>
    public bool Swap(int a, int b)
    {
        CheckIndex(a);
        CheckIndex(b);
        if (a == b)
            return false;

        // Обмен кортежем, как std::swap: обе правые части вычисляются до присваивания.
        (_items[a], _items[b]) = (_items[b], _items[a]);
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Переносит предмет из ячейки <paramref name="from"/> в ячейку <paramref name="to"/>: предметы между ними
    /// сдвигаются на одну ячейку, как при удалении и вставке. <c>Move(i, Count - 1)</c> переносит предмет в конец.
    /// Одна и та же ячейка — ничего не меняется, события нет.
    /// </summary>
    /// <returns><c>true</c> — перенесён, <c>false</c> — <paramref name="from"/> равен <paramref name="to"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне [0, Count).</exception>
    public bool Move(int from, int to)
    {
        CheckIndex(from);
        CheckIndex(to);
        if (from == to)
            return false;

        // Удаление и вставка внутри одного вызова: подписчики увидят одно событие и уже готовый порядок.
        ItemInstance item = _items[from];
        _items.RemoveAt(from);
        _items.Insert(to, item);
        Changed?.Invoke();
        return true;
    }

    // internal — видно только внутри сборки Game.Core, примерно как friend для всей библиотеки в C++.
    // Нужна ItemTransfer: прежний надетый предмет встаёт на место надетого. Проверки делает вызывающий.
    internal void ReplaceAt(int index, ItemInstance item)
    {
        CheckIndex(index);
        _items[index] = item;
        Changed?.Invoke();
    }

    // Кладёт предмет в конец, даже если рюкзак полон: Count станет больше Capacity. Только для загрузки сохранения,
    // где снятое чужое оружие иначе пропало бы. Повтор экземпляра по-прежнему запрещён.
    internal void AddOverflow(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Contains(item))
            throw new InvalidOperationException("Этот экземпляр уже лежит в рюкзаке.");

        _items.Add(item);
        Changed?.Invoke();
    }

    private void CheckIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _items.Count);
    }
}
