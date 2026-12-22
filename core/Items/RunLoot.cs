namespace Game.Core.Items;

/// <summary>
/// Добыча одного захода, ещё не перенесённая в профиль: подобранное золото и предметы (DESIGN.md, 3 и 8).
/// После захода (победа или поражение — DESIGN.md, 3: после поражения ничего не теряется) её забирают
/// через <see cref="Take"/> и кладут в кошелёк и рюкзак профиля.
/// <para>
/// Вместимость предметов — сколько ячеек рюкзака профиля было свободно на старте захода. В отличие от
/// <see cref="Backpack"/>, она может быть нулём: рюкзак профиля уже полон, предметы захода некуда положить.
/// </para>
/// Отказ (места нет, предмет уже лежит) возвращается как <c>false</c> и ничего не меняет.
/// </summary>
public sealed class RunLoot
{
    private readonly List<ItemInstance> _items = new();
    private readonly IReadOnlyList<ItemInstance> _view;

    /// <param name="itemCapacity">Сколько предметов поместится. Не меньше нуля.</param>
    /// <exception cref="ArgumentOutOfRangeException">Вместимость отрицательная.</exception>
    public RunLoot(int itemCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(itemCapacity);
        ItemCapacity = itemCapacity;
        // Обёртка только для чтения над тем же списком, как const std::vector& наружу.
        _view = _items.AsReadOnly();
    }

    /// <summary>Подобранное и ещё не забранное золото.</summary>
    public int Gold { get; private set; }

    /// <summary>
    /// Сколько предметов ещё поместится вместе с уже лежащими. <see cref="Take"/> уменьшает её на число забранных:
    /// они заняли ячейки рюкзака профиля.
    /// </summary>
    public int ItemCapacity { get; private set; }

    /// <summary>Подобранные и ещё не забранные предметы, в порядке подбора.</summary>
    public IReadOnlyList<ItemInstance> Items => _view;

    /// <summary>Сколько ещё предметов можно подобрать.</summary>
    public int FreeSlots => ItemCapacity - _items.Count;

    public bool IsFull => FreeSlots <= 0;

    /// <summary>Есть ли что забирать.</summary>
    public bool IsEmpty => Gold == 0 && _items.Count == 0;

    /// <summary>Добавляет золото.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Сумма отрицательная.</exception>
    /// <exception cref="OverflowException">Итог не помещается в <c>int</c>; золото не меняется.</exception>
    public void AddGold(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        // checked — переполнение бросает исключение, а не заворачивается в отрицательное число, как в C++.
        Gold = checked(Gold + amount);
    }

    /// <summary>Кладёт предмет. Отказ, если места нет или этот экземпляр (по ссылке) уже лежит.</summary>
    /// <returns><c>true</c> — положен, <c>false</c> — отказ.</returns>
    public bool TryAddItem(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (IsFull || _items.Exists(x => ReferenceEquals(x, item)))
            return false;

        _items.Add(item);
        return true;
    }

    /// <summary>
    /// Забирает всё накопленное и обнуляет его. Вместимость уменьшается на число забранных предметов,
    /// поэтому после переноса в профиль подбирать можно ровно столько, сколько там осталось места.
    /// Повторный вызов без нового подбора возвращает пустую добычу: ничего не переносится дважды.
    /// </summary>
    public RunLootTaken Take()
    {
        var taken = new RunLootTaken(Gold, _items.ToArray());
        ItemCapacity -= _items.Count;
        Gold = 0;
        _items.Clear();
        return taken;
    }
}

/// <summary>Что забрано из <see cref="RunLoot"/> одним вызовом <see cref="RunLoot.Take"/>.</summary>
/// <param name="Gold">Золото.</param>
/// <param name="Items">Предметы в порядке подбора; своя копия, не меняется.</param>
// record с позиционными параметрами: компилятор сам пишет конструктор и свойства только для чтения.
public sealed record RunLootTaken(int Gold, IReadOnlyList<ItemInstance> Items)
{
    /// <summary>Ничего не забрано.</summary>
    public bool IsEmpty => Gold == 0 && Items.Count == 0;
}
