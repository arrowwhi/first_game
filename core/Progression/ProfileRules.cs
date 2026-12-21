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
    }

    public StatRules Stats { get; }

    public LevelRules Levels { get; }

    public DifficultyRules Difficulty { get; }

    public int BackpackCapacity { get; }
}
