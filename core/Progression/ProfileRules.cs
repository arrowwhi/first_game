using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Правила, из которых собирается профиль героя (<see cref="HeroProfile"/>): характеристики, уровни,
/// ступени сложности и вместимость рюкзака. Одни и те же правила нужны и новому профилю, и загрузке сохранения.
/// </summary>
// Класс, а не record: правила внутри — классы со словарями, и сравнение record по значению сравнило бы их по ссылке.
public sealed class ProfileRules
{
    /// <param name="stats">Как производные характеристики считаются из основных.</param>
    /// <param name="levels">Стоимость уровней, очки за уровень, стартовые основные.</param>
    /// <param name="difficulty">Ступени сложности.</param>
    /// <param name="backpackCapacity">Вместимость рюкзака. Не меньше 1.</param>
    /// <exception cref="ArgumentNullException">Одно из правил равно <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Вместимость меньше 1.</exception>
    public ProfileRules(
        StatRules stats,
        LevelRules levels,
        DifficultyRules difficulty,
        int backpackCapacity = Backpack.DefaultCapacity)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(difficulty);
        ArgumentOutOfRangeException.ThrowIfLessThan(backpackCapacity, 1);

        Stats = stats;
        Levels = levels;
        Difficulty = difficulty;
        BackpackCapacity = backpackCapacity;
        StartingItems = Array.Empty<StartingItem>();
    }

    /// <summary>Правила со стартовыми предметами нового героя (см. <see cref="HeroProfile.CreateNew"/>).</summary>
    /// <param name="startingItems">Стартовые предметы; места не повторяются. Пустой список — герой начинает ни с чем.</param>
    /// <exception cref="ArgumentNullException">Одно из правил, список или его элемент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Вместимость меньше 1.</exception>
    /// <exception cref="ArgumentException">Два стартовых предмета в одном месте.</exception>
    // Отдельная перегрузка, а не новый необязательный параметр: так прежний конструктор остаётся тем же,
    // и код, собранный против него, не ломается. : this(...) — вызов другого конструктора, как делегирование в C++11.
    public ProfileRules(
        StatRules stats,
        LevelRules levels,
        DifficultyRules difficulty,
        int backpackCapacity,
        IEnumerable<StartingItem> startingItems)
        : this(stats, levels, difficulty, backpackCapacity)
    {
        ArgumentNullException.ThrowIfNull(startingItems);

        // Своя копия: правила не меняются, даже если вызывающий потом поправит свой список.
        StartingItem[] items = startingItems.ToArray();
        var slots = new HashSet<EquipSlot>();
        foreach (StartingItem item in items)
        {
            if (item is null)
                throw new ArgumentNullException(nameof(startingItems), "В списке стартовых предметов есть пустой элемент.");
            if (!slots.Add(item.Slot))
                throw new ArgumentException($"Два стартовых предмета в месте {item.Slot}.", nameof(startingItems));
        }

        StartingItems = items;
    }

    public StatRules Stats { get; }

    public LevelRules Levels { get; }

    public DifficultyRules Difficulty { get; }

    public int BackpackCapacity { get; }

    /// <summary>Предметы, надетые на нового героя, в порядке данных. Без них — пустой список.</summary>
    public IReadOnlyList<StartingItem> StartingItems { get; }
}
