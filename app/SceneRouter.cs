using Godot;

namespace Game.App;

/// <summary>
/// Автозагрузка, которая переключает экраны: главное меню, лагерь, заход (DESIGN.md, 10; CLAUDE.md, «Автозагрузки»).
/// Игровой логики и состояния игры здесь нет: только смена текущей сцены. Что сохранить перед уходом, решает экран.
/// <para>
/// Зарегистрирована скриптом, без сцены: настраивать нечего, пути сцен — константы ниже.
/// Читают её только корневые скрипты экранов (<c>MainMenu</c>, <c>CampScreen</c>, <c>Main</c>).
/// </para>
/// </summary>
public partial class SceneRouter : Node
{
    /// <summary>Путь узла автозагрузки в дереве: автозагрузки — дети корня с именем из <c>project.godot</c>.</summary>
    public const string AutoloadPath = "/root/SceneRouter";

    public const string MainMenuScene = "res://features/menu/main_menu.tscn";
    public const string CampScene = "res://features/camp/camp.tscn";

    /// <summary>Заход — главная сцена захода в <c>app/</c>.</summary>
    public const string RunScene = "res://app/main.tscn";

    // Сцена, переход на которую уже стоит в очереди; null — очереди нет.
    private string? _pending;

    /// <summary>Переход уже запрошен и ещё не выполнен: новые запросы до его выполнения не принимаются.</summary>
    public bool IsChanging => _pending is not null;

    /// <summary>Сколько смен сцены выполнено с запуска. Для проверок скриптом.</summary>
    public int ChangeCount { get; private set; }

    public void GoToMainMenu() => GoTo(MainMenuScene);

    public void GoToCamp() => GoTo(CampScene);

    public void GoToRun() => GoTo(RunScene);

    /// <summary>
    /// Ставит смену текущей сцены в очередь до конца кадра. Повторный запрос, пока первый не выполнен
    /// (двойное нажатие, две кнопки в одном кадре), игнорируется: выполняется только первый.
    /// </summary>
    /// <returns><c>true</c> — запрос принят.</returns>
    public bool GoTo(string scenePath)
    {
        if (_pending is not null)
        {
            GD.Print($"SceneRouter: переход на {_pending} уже в очереди, запрос {scenePath} пропущен.");
            return false;
        }

        _pending = scenePath;
        // Обычно просят из обработчика кнопки, то есть посреди обработки ввода текущей сцены. ChangeSceneToFile
        // сразу вынимает текущую сцену из дерева, поэтому вызов откладывается до конца кадра (CallDeferred —
        // как лямбда в очереди главного цикла в C++).
        CallDeferred(MethodName.ApplyPending);
        return true;
    }

    private void ApplyPending()
    {
        string? path = _pending;
        if (path is null)
            return;

        Error error = GetTree().ChangeSceneToFile(path);
        // Очередь освобождается сразу: старой сцены уже нет в дереве, новая войдёт в него в конце кадра,
        // и просить следующий переход она будет уже из своих обработчиков.
        _pending = null;
        if (error != Error.Ok)
        {
            GD.PushError($"SceneRouter: не удалось открыть сцену {path}: {error}.");
            return;
        }

        ChangeCount++;
    }
}
