namespace Game.Core.Items;

/// <summary>
/// Именной предмет: сделанный вручную предмет с заранее заданными бонусами (DESIGN.md, 6.3). Выпадает с босса
/// с небольшим шансом (<see cref="LootTableSpec.NamedChance"/>), в дополнение к обычному предмету.
/// Ресурс <c>NamedItemDef</c> в слое Godot отдаёт эту запись через <c>ToSpec()</c>.
/// <para>
/// Название здесь не хранится: это текст для интерфейса, он живёт в <c>NamedItemDef.DisplayName</c>, как у базы.
/// Новой редкости нет: именной — это обычная <see cref="Items.Rarity"/> плюс признак <see cref="ItemInstance.NamedId"/>.
/// Отдельная редкость затронула бы бросок редкости, веса ступеней, цены и магазин.
/// </para>
/// <para>
/// Бонусы — обычные <see cref="AffixRoll"/> со значениями на уровне 1. Они не обязаны входить в набор слота базы,
/// их число не обязано совпадать с редкостью. На уровне L значения растут по формуле базы
/// (<see cref="ItemBaseSpec.AtLevel"/>), как у случайного предмета и как главное свойство.
/// </para>
/// </summary>
// Класс, а не record, как LootTableSpec: внутри массив, и сравнение record по значению сравнило бы его по ссылке.
public sealed class NamedItemSpec
{
    private readonly AffixRoll[] _affixes;

    /// <param name="id">Строковый Id, у ресурса равен имени файла. Его пишет сохранение. Не пустой.</param>
    /// <param name="itemBase">База предмета.</param>
    /// <param name="rarity">Редкость: цвет и цена считаются по ней, как у обычного предмета.</param>
    /// <param name="affixes">Бонусы со значениями на уровне 1. Id не повторяются. Может быть пустым.</param>
    /// <exception cref="ArgumentException">Пустой Id или бонус с одним Id встречается дважды.</exception>
    /// <exception cref="ArgumentNullException">База, список бонусов или один из бонусов равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Редкость вне перечисления.</exception>
    public NamedItemSpec(string id, ItemBaseSpec itemBase, Rarity rarity, IEnumerable<AffixRoll> affixes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(itemBase);
        if (!Enum.IsDefined(rarity))
            throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость.");
        ArgumentNullException.ThrowIfNull(affixes);

        // Своя копия: запись не меняется, даже если вызывающий потом поправит свой список.
        _affixes = affixes.ToArray();
        var ids = new HashSet<string>();
        foreach (AffixRoll affix in _affixes)
        {
            if (affix is null)
                throw new ArgumentNullException(nameof(affixes), "В списке бонусов есть пустой элемент.");
            if (!ids.Add(affix.AffixId))
                throw new ArgumentException($"Бонус {affix.AffixId} встречается у именного {id} дважды.", nameof(affixes));
        }

        Id = id;
        Base = itemBase;
        Rarity = rarity;
    }

    public string Id { get; }

    public ItemBaseSpec Base { get; }

    public Rarity Rarity { get; }

    /// <summary>Бонусы со значениями на уровне 1, в заданном порядке. Только для чтения.</summary>
    public IReadOnlyList<AffixRoll> Affixes => _affixes;

    /// <summary>
    /// Собирает предмет уровня <paramref name="level"/>: база, редкость и бонусы этой записи, значения бонусов
    /// пересчитаны на уровень (<see cref="ItemBaseSpec.AtLevel"/>), <see cref="ItemInstance.NamedId"/> равен <see cref="Id"/>.
    /// Случайности нет: одна запись и один уровень дают одинаковые числа. Каждый вызов — новый экземпляр.
    /// </summary>
    /// <param name="level">Уровень предмета, не меньше 1. В игре — ступень сложности, как у обычной добычи.</param>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1.</exception>
    public ItemInstance Create(int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);

        var rolls = new AffixRoll[_affixes.Length];
        for (int i = 0; i < _affixes.Length; i++)
        {
            AffixRoll affix = _affixes[i];
            rolls[i] = new AffixRoll(affix.AffixId, affix.Stat, affix.Kind, Base.AtLevel(affix.Value, level));
        }

        return new ItemInstance(Base, level, Rarity, rolls, Id);
    }
}
