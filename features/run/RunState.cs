namespace Game.Run;

/// <summary>
/// Состояние захода в RunController. Won и Lost конечные: из них заход больше не выходит,
/// новый заход — это перезагрузка сцены.
/// </summary>
// Явные числа, как у перечислений в Core: значение может попасть в данные или сохранение.
public enum RunState
{
    /// <summary>StartRun ещё не вызван.</summary>
    NotStarted = 0,

    /// <summary>Волна CurrentWave идёт.</summary>
    WaveInProgress = 1,

    /// <summary>
    /// Перерыв перед волной CurrentWave + 1. На шаге 3 это пауза и кнопка «дальше», на шаге 8 — выбор способности.
    /// </summary>
    Intermission = 2,

    /// <summary>Пройдена последняя волна.</summary>
    Won = 3,

    /// <summary>Герой погиб.</summary>
    Lost = 4,
}
