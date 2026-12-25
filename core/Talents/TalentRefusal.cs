namespace Game.Core.Talents;

/// <summary>
/// Почему ранг узла нельзя купить (DESIGN.md, 6.7). Интерфейс показывает по ней подсказку. Проверки идут в порядке чисел:
/// возвращается первая причина. Числа явные, значения не переставлять.
/// </summary>
public enum TalentRefusal
{
    /// <summary>Отказа нет: ранг можно купить (или он куплен).</summary>
    None = 0,

    /// <summary>Узла с таким Id в дереве нет.</summary>
    UnknownNode = 1,

    /// <summary>Узел в ветке на выбор, а ветка ещё не выбрана (маг не выбрал стихию).</summary>
    BranchNotChosen = 2,

    /// <summary>Узел в ветке на выбор, а выбрана другая.</summary>
    OtherBranchChosen = 3,

    /// <summary>Взяты все ранги узла.</summary>
    MaxRank = 4,

    /// <summary>Узел второго яруса или ключевой: не взят корень ветки.</summary>
    RootRequired = 5,

    /// <summary>Ключевой узел: не взят ни один узел второго яруса.</summary>
    MiddleRequired = 6,

    /// <summary>Ключевой узел: в ветке мало очков (<see cref="TalentTreeSpec.KeystoneBranchPoints"/>).</summary>
    BranchPointsRequired = 7,

    /// <summary>Свободных очков меньше цены ранга.</summary>
    NotEnoughPoints = 8,
}
