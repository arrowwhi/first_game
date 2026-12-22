namespace Game.Run;

/// <summary>Какой выбор способности сейчас идёт в перерыве захода (RunController.ChoiceKind).</summary>
// Явные числа: значение уходит в сигнал AbilityChoiceRequested числом.
public enum AbilityChoiceKind
{
    /// <summary>Выбора нет.</summary>
    None = 0,

    /// <summary>Выбор применяемой способности (на Q или E).</summary>
    Active = 1,

    /// <summary>Обычный выбор после волны: пассивные и усиления.</summary>
    Regular = 2,
}
