using System.Collections.Generic;
using Game.DevTools;
using Godot;

namespace Game.App;

/// <summary>
/// Автозагрузка, которая переключает экраны: главное меню, лагерь, заход (DESIGN.md, 10; CLAUDE.md, «Автозагрузки»).
/// Игровой логики и состояния игры здесь нет: только смена текущей сцены. Что сохранить перед уходом, решает экран.
/// <para>
/// Зарегистрирована скриптом, без сцены: настраивать нечего, пути сцен — константы ниже.
/// Читают её только корневые скрипты экранов (<c>MainMenu</c>, <c>CampScreen</c>, <c>Main</c>).
/// </para>
/// <para>
/// Сцены меню, лагеря и захода загружаются один раз при запуске и держатся загруженными, пока работает игра:
/// переход идёт через <c>ChangeSceneToPacked</c>. Если сцену при каждом переходе загружать заново, ресурсы
/// со скриптом C# (<c>*Def</c>) уходят из кеша и возвращаются в него, и на этом ловится гонка движка
/// «Handle is not initialized» (CLAUDE.md, «Проверено на шаге 7»).
/// </para>
/// <para>Шаг 12: перед сменой сцены снимает паузу дерева (уход из захода через меню паузы).</para>
/// <para>
/// Админка данных (<see cref="DataAdminScreen"/>) открывается только в отладочной сборке (<c>OS.IsDebugBuild()</c>)
/// и заранее не загружается: в собранном приложении её сцена не нужна. Переход назад в меню она просит сигналом.
/// </para>
/// </summary>
public partial class SceneRouter : Node
{
    /// <summary>Путь узла автозагрузки в дереве: автозагрузки — дети корня с именем из <c>project.godot</c>.</summary>
    public const string AutoloadPath = "/root/SceneRouter";

    public const string MainMenuScene = "res://features/menu/main_menu.tscn";
    public const string CampScene = "res://features/camp/camp_screen.tscn";

    /// <summary>Заход — главная сцена захода в <c>app/</c>.</summary>
    public const string RunScene = "res://app/main.tscn";

    /// <summary>Админка данных: только в отладочной сборке, путь знает только роутер.</summary>
    public const string DataAdminScene = "res://features/dev_tools/admin/data_admin_screen.tscn";

    // Загруженные сцены по пути. Словарь держит ссылки на PackedScene, поэтому они и их ресурсы не выгружаются.
    private readonly Dictionary<string, PackedScene> _scenes = new();

    // Сцена, переход на которую уже стоит в очереди; null — очереди нет.
    private string? _pending;

    /// <summary>Переход уже запрошен и ещё не выполнен: новые запросы до его выполнения не принимаются.</summary>
    public bool IsChanging => _pending is not null;

    /// <summary>Сколько смен сцены выполнено с запуска. Для проверок скриптом.</summary>
    public int ChangeCount { get; private set; }

    public override void _Ready()
    {
        foreach (string path in new[] { MainMenuScene, CampScene, RunScene })
            Preload(path);
    }

    public void GoToMainMenu() => GoTo(MainMenuScene);

    public void GoToCamp() => GoTo(CampScene);

    public void GoToRun() => GoTo(RunScene);

    /// <summary>
    /// Есть ли в этой сборке админка данных: только в отладочной сборке и только если сцена в ней есть. Запуск
    /// из проекта — да. Экспорт (и выпускной, и отладочный, <c>--export-debug</c>) — нет: пресет исключает
    /// <c>features/dev_tools/admin/*</c>, сцены в pck нет, и кнопка без этой проверки давала бы ERROR.
    /// </summary>
    public static bool HasDataAdmin => OS.IsDebugBuild() && ResourceLoader.Exists(DataAdminScene);

    /// <summary>Открывает админку данных. В выпускной сборке её нет: запрос не принимается.</summary>
    public bool GoToDataAdmin() => HasDataAdmin && GoTo(DataAdminScene);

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
        // Обычно просят из обработчика кнопки, то есть посреди обработки ввода текущей сцены. ChangeSceneToPacked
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

        PackedScene? scene = Preload(path);
        // Новый экран не начинается на паузе: меню паузы захода снимает её и само, уходя из дерева, но экраны
        // меню и лагеря на паузе не работали бы вовсе, поэтому здесь ещё раз, перед каждой сменой.
        GetTree().Paused = false;
        Error error = scene is null ? Error.FileNotFound
            : path == DataAdminScene ? OpenDataAdmin(scene)
            : GetTree().ChangeSceneToPacked(scene);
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

    // Админка создаётся здесь, чтобы до входа в дерево подписаться на её сигнал «назад в меню»: сам экран
    // автозагрузку не читает. Подписка живёт вместе с экраном, отписка не нужна.
    private Error OpenDataAdmin(PackedScene scene)
    {
        if (scene.Instantiate() is not DataAdminScreen admin)
            return Error.InvalidData;
        admin.MenuRequested += GoToMainMenu;
        return GetTree().ChangeSceneToNode(admin);
    }

    // Сцена из словаря; при первом обращении загружается и остаётся в нём. null — загрузить не удалось.
    private PackedScene? Preload(string path)
    {
        if (_scenes.TryGetValue(path, out PackedScene? scene))
            return scene;
        scene = ResourceLoader.Load<PackedScene>(path);
        if (scene is null)
        {
            GD.PushError($"SceneRouter: сцена {path} не загрузилась.");
            return null;
        }
        _scenes[path] = scene;
        return scene;
    }
}
