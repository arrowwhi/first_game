using Game.Core.Combat;
using Game.Core.Stats;

namespace Game.Core.Items;

/// <summary>
/// Конкретный предмет: база, уровень, редкость и выпавшие бонусы. Неизменяемый.
/// Случайные предметы собирает <see cref="ItemGenerator"/>; именной предмет — <see cref="NamedItemSpec.Create"/>
/// конструктором с Id именного (<see cref="NamedId"/>) и бонусами, заданными вручную.
/// <para>
/// Это класс, а не record, намеренно: экземпляр служит источником (<see cref="Modifier.Source"/>)
/// своих модификаторов, а они снимаются по ссылке на источник. Два предмета с одинаковыми полями —
/// это два разных предмета, поэтому сравнение должно идти по ссылке, как у обычного класса.
/// </para>
/// </summary>
public sealed class ItemInstance
{
    private readonly AffixRoll[] _affixes;
    private readonly Modifier[] _modifiers;

    /// <param name="itemBase">База предмета.</param>
    /// <param name="level">Уровень предмета, не меньше 1.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="affixes">
    /// Выпавшие бонусы, уже с учётом уровня. Id не повторяются. Их число редкости не проверяется:
    /// правило «сколько бонусов у редкости» относится к генератору, именной предмет может его нарушать.
    /// </param>
    /// <exception cref="ArgumentNullException">База, список бонусов или один из бонусов равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1 или редкость вне перечисления.</exception>
    /// <exception cref="ArgumentException">Бонус с одним Id встречается дважды.</exception>
    public ItemInstance(ItemBaseSpec itemBase, int level, Rarity rarity, IEnumerable<AffixRoll> affixes)
        // : this(...) — вызов другого конструктора этого же класса, как делегирующий конструктор C++11.
        : this(itemBase, level, rarity, affixes, namedId: null)
    {
    }

    /// <summary>Предмет с признаком именного. Остальные параметры — как у конструктора без <paramref name="namedId"/>.</summary>
    /// <param name="itemBase">База предмета.</param>
    /// <param name="level">Уровень предмета, не меньше 1.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="affixes">Бонусы с учётом уровня. Id не повторяются, число редкости не проверяется.</param>
    /// <param name="namedId">
    /// Id именного предмета (<see cref="NamedItemSpec.Id"/>); <c>null</c> — обычный предмет. Если задан, не пустой.
    /// </param>
    /// <exception cref="ArgumentNullException">База, список бонусов или один из бонусов равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1 или редкость вне перечисления.</exception>
    /// <exception cref="ArgumentException">Бонус с одним Id встречается дважды или Id именного пустой.</exception>
    public ItemInstance(ItemBaseSpec itemBase, int level, Rarity rarity, IEnumerable<AffixRoll> affixes, string? namedId)
    {
        ArgumentNullException.ThrowIfNull(itemBase);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        if (!Enum.IsDefined(rarity))
            throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость.");
        ArgumentNullException.ThrowIfNull(affixes);

        // Своя копия: предмет не меняется, даже если вызывающий потом поправит свой список.
        if (namedId is not null && string.IsNullOrWhiteSpace(namedId))
            throw new ArgumentException("Id именного предмета пустой: у обычного предмета должен быть null.", nameof(namedId));

        _affixes = affixes.ToArray();
        var ids = new HashSet<string>();
        foreach (AffixRoll affix in _affixes)
        {
            if (affix is null)
                throw new ArgumentNullException(nameof(affixes), "В списке бонусов есть пустой элемент.");
            // HashSet.Add возвращает false, если такой элемент уже есть, как insert(...).second в std::set.
            if (!ids.Add(affix.AffixId))
                throw new ArgumentException($"Бонус {affix.AffixId} встречается на предмете дважды.", nameof(affixes));
        }

        Base = itemBase;
        Level = level;
        Rarity = rarity;
        NamedId = namedId;
        Damage = itemBase.AtLevel(itemBase.Damage, level);
        Armor = itemBase.AtLevel(itemBase.Armor, level);
        ShieldDurability = itemBase.AtLevel(itemBase.ShieldDurability, level);
        _modifiers = BuildModifiers();
    }

    public ItemBaseSpec Base { get; }

    public int Level { get; }

    public Rarity Rarity { get; }

    /// <summary>
    /// Id именного предмета (<see cref="NamedItemSpec.Id"/>); <c>null</c> у обычного. Именной — это обычная
    /// <see cref="Rarity"/> плюс этот признак: отдельной редкости у него нет.
    /// </summary>
    // string? — ссылка, которая может быть null, как const char* без гарантии; компилятор следит за проверками.
    public string? NamedId { get; }

    /// <summary>Именной ли предмет: <see cref="NamedId"/> задан.</summary>
    public bool IsNamed => NamedId is not null;

    // IReadOnlyList — вид «только чтение» на массив, как const std::vector& наружу.
    public IReadOnlyList<AffixRoll> Affixes => _affixes;

    public ItemSlot Slot => Base.Slot;

    /// <summary>Класс героя базы (<see cref="ItemBaseSpec.HeroClass"/>); <see cref="Items.HeroClass.None"/> — любой.</summary>
    public HeroClass HeroClass => Base.HeroClass;

    /// <summary>Тип оружия; <c>null</c> у всего, что не оружие.</summary>
    public WeaponType? WeaponType => Base.WeaponType;

    /// <summary>Урон оружия с учётом уровня; 0 у всего, что не оружие.</summary>
    public float Damage { get; }

    /// <summary>Ударов в секунду; от уровня не зависит.</summary>
    public float AttackSpeed => Base.AttackSpeed;

    /// <summary>Дальность атаки в метрах; от уровня не зависит.</summary>
    public float Range => Base.Range;

    /// <summary>Броня с учётом уровня; 0 у всего, что не шлем, нагрудник или сапоги.</summary>
    public float Armor { get; }

    /// <summary>Прочность щита с учётом уровня; 0 у всего, что не щит.</summary>
    public float ShieldDurability { get; }

    /// <summary>Угол сектора блока в градусах; от уровня не зависит, 0 у всего, что не щит.</summary>
    public float BlockAngle => Base.BlockAngle;

    /// <summary>
    /// Модификаторы характеристик, которые предмет даёт надетым. Источник у всех — этот экземпляр,
    /// поэтому снять их разом можно через <see cref="StatBlock.RemoveBySource"/>.
    /// Состав: броня у шлема, нагрудника и сапог (<see cref="StatId.Armor"/>, прибавка),
    /// прочность у щита (<see cref="StatId.ShieldDurability"/>, прибавка), затем бонусы в их порядке.
    /// Урон, скорость атаки и дальность оружия модификаторами не становятся: это поля предмета.
    /// Список собран один раз в конструкторе и каждый раз возвращается тот же.
    /// </summary>
    public IReadOnlyList<Modifier> Modifiers() => _modifiers;

    private Modifier[] BuildModifiers()
    {
        var modifiers = new List<Modifier>(_affixes.Length + 1);
        if (Slot.IsArmor())
            modifiers.Add(new Modifier(StatId.Armor, ModifierKind.Flat, Armor, this));
        else if (Slot == ItemSlot.Shield)
            modifiers.Add(new Modifier(StatId.ShieldDurability, ModifierKind.Flat, ShieldDurability, this));

        foreach (AffixRoll affix in _affixes)
            modifiers.Add(new Modifier(affix.Stat, affix.Kind, affix.Value, this));

        return modifiers.ToArray();
    }
}
