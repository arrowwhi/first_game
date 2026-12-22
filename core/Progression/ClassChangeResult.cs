namespace Game.Core.Progression;

/// <summary>
/// Итог смены класса (<see cref="HeroProfile.TryChangeClass"/>). При любом отказе профиль не меняется.
/// Числа явные, как у остальных перечислений: значения не переставлять и не переиспользовать.
/// </summary>
public enum ClassChangeResult
{
    /// <summary>Класс сменён.</summary>
    Changed = 0,

    /// <summary>Герой уже этого класса.</summary>
    SameClass = 1,

    /// <summary>Такого класса нет в правилах профиля (<see cref="ProfileRules.Classes"/>).</summary>
    UnknownClass = 2,

    /// <summary>В рюкзаке меньше свободных ячеек, чем предметов, которые нужно снять (<see cref="HeroProfile.ClassChangeSpaceNeeded"/>).</summary>
    BackpackFull = 3,
}
