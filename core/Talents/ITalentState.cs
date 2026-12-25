namespace Game.Core.Talents;

/// <summary>
/// Дерево талантов глазами интерфейса: ранги, очки того слоя, который платит, и причины отказа. Только для чтения.
/// Один и тот же вид дерева показывает и постоянную раскладку в лагере (<see cref="TalentLoadout"/>), и дерево захода
/// (<see cref="RunTalents"/>): различия слоёв прячет реализация.
/// </summary>
// interface — как в C++ класс из одних чисто виртуальных методов.
public interface ITalentState
{
    TalentTreeSpec Tree { get; }

    /// <summary>Выбранная ветка группы (стихия мага); <c>null</c> — ещё не выбрана или выбирать не из чего.</summary>
    string? ChosenBranch { get; }

    /// <summary>Свободные очки слоя, который платит.</summary>
    int FreePoints { get; }

    /// <summary>Ранг узла, по которому считаются условия: в заходе — постоянный вместе с временным.</summary>
    int Rank(string nodeId);

    /// <summary>Временная часть ранга; у постоянной раскладки всегда 0.</summary>
    int RunRank(string nodeId);

    /// <summary>Сколько очков вложено в ветку при рангах <see cref="Rank"/>.</summary>
    /// <exception cref="ArgumentException">Ветки нет в дереве.</exception>
    int PointsIn(string branchId);

    /// <summary>Можно ли купить следующий ранг узла; <see cref="TalentRefusal.None"/> — можно. Ничего не меняет.</summary>
    TalentRefusal CheckBuy(string nodeId);
}
