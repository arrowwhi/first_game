namespace Game.Core.Items;

/// <summary>
/// Что выпало из одного монстра (DESIGN.md, 8): золото, зелья, временное усиление и редкость предмета.
/// Сам предмет здесь не строится: по <see cref="ItemRarity"/> его собирает вызывающий через
/// <see cref="ItemGenerator.Generate"/>, уровень предмета — ступень сложности. Результат <see cref="LootRoller.Roll"/>.
/// </summary>
// record с явным конструктором: сравнение по значению компилятор пишет сам (удобно для проверки
// «одно зерно — один результат»), а проверки обойти через `with { ... }` нельзя.
public sealed record LootDrop
{
    /// <param name="gold">Золото. Не меньше нуля.</param>
    /// <param name="healthPotion">Выпало зелье здоровья.</param>
    /// <param name="manaPotion">Выпало зелье маны.</param>
    /// <param name="buff">Выпавшее усиление; <c>null</c> — не выпало.</param>
    /// <param name="itemRarity">Редкость выпавшего предмета; <c>null</c> — предмет не выпал.</param>
    /// <exception cref="ArgumentOutOfRangeException">Золото меньше нуля или число вне перечисления.</exception>
    public LootDrop(int gold, bool healthPotion, bool manaPotion, BuffKind? buff, Rarity? itemRarity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(gold);
        if (buff is { } b && !Enum.IsDefined(b))
            throw new ArgumentOutOfRangeException(nameof(buff), buff, "Неизвестное усиление.");
        if (itemRarity is { } r && !Enum.IsDefined(r))
            throw new ArgumentOutOfRangeException(nameof(itemRarity), itemRarity, "Неизвестная редкость.");

        Gold = gold;
        HealthPotion = healthPotion;
        ManaPotion = manaPotion;
        Buff = buff;
        ItemRarity = itemRarity;
    }

    public int Gold { get; }

    public bool HealthPotion { get; }

    public bool ManaPotion { get; }

    /// <summary>Выпавшее усиление; <c>null</c> — не выпало.</summary>
    // BuffKind? у значимого типа — как std::optional<BuffKind>.
    public BuffKind? Buff { get; }

    /// <summary>Редкость выпавшего предмета; <c>null</c> — предмет не выпал.</summary>
    public Rarity? ItemRarity { get; }

    /// <summary>Выпал ли предмет.</summary>
    public bool HasItem => ItemRarity is not null;
}
