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
    /// Перерыв перед волной CurrentWave + 1: выборы способностей (если есть), затем кнопка «дальше».
    /// </summary>
    Intermission = 2,

    /// <summary>Пройдена последняя волна.</summary>
    Won = 3,

    /// <summary>Герой погиб.</summary>
    Lost = 4,
}
