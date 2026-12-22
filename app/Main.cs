using Game.DevTools;
using Game.Hud;
using Game.Player;
using Game.Run;
using Godot;

namespace Game.App;

/// <summary>
/// Корень главной сцены: собирает заход шага 3. Ставит героя в точку старта арены, подключает HUD
/// к здоровью, щиту и слотам оружия героя и к заходу, запускает заход и по просьбе HUD перезапускает его перезагрузкой сцены.
/// Снаряды и удары по площади оружия героя кладутся в узел Projectiles.
/// Врагов создаёт заход (RunController и его WaveSpawner), состоянием захода владеет он же.
/// Подключает к характеристикам героя отладочную панель (F3 или `).
/// Шаг 10: по кнопке HUD «В лагерь» уходит в лагерь (SceneRouter), по победе отмечает в профиле Session
/// пройденную ступень выбранного уровня.
/// </summary>
public partial class Main : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private RunController _run = null!;
    [Export] private DebugPanel _debugPanel = null!;

    /// <summary>Родитель врагов захода. После поражения его обработка выключается.</summary>
    [Export] private Node3D _enemiesRoot = null!;

    /// <summary>Точка, где встаёт герой. Узел из сцены арены.</summary>
    [Export] private Node3D _heroStart = null!;

    /// <summary>Куда оружие героя кладёт снаряды и удары по площади: живёт столько же, сколько сцена, переживает смену оружия.</summary>
    [Export] private Node3D _projectilesRoot = null!;

    // Перезагрузка уже стоит в очереди: второе нажатие в том же кадре не ставит вторую.
    private bool _restartQueued;

    public override void _Ready()
    {
        // Дети уже прошли _Ready (сначала дети, потом родитель): герой, арена, заход и HUD готовы.
        // Заход к этому моменту и в дереве: StartRun проверяет это.
        _hero.GlobalPosition = _heroStart.GlobalPosition;
        _hero.ProjectileParent = _projectilesRoot;

        // Порядок важен: подписчики до StartRun, потому что первые сигналы волны 1 приходят внутри него.
        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        _hud.SetupWeapons(_hero);
        _hud.SetupRun(_run);
        // Строка «Последний удар» панели — по Hero.DamageDealt: удары любого оружия героя, меча и снарядов.
        // Панель не зависит ни от паузы, ни от выключения Enemies после поражения: у неё process_mode = Always.
        _debugPanel.Setup(_hero.Stats, _hero);
        // HUD и заход — дочерние узлы и живут столько же, сколько Main. Отписка в _ExitTree — для симметрии
        // с подпиской: если Main когда-нибудь вынут из дерева, они не позовут его зря.
        _hud.RestartRequested += OnRestartRequested;
        _hud.CampRequested += OnCampRequested;
        _run.RunWon += OnRunWon;
        _run.RunLost += OnRunLost;

        _run.StartRun();
    }

    public override void _ExitTree()
    {
        _hud.RestartRequested -= OnRestartRequested;
        _hud.CampRequested -= OnCampRequested;
        _run.RunWon -= OnRunWon;
        _run.RunLost -= OnRunLost;
    }

    private void OnRunLost()
    {
        // Черновое решение: после поражения враги замирают, чтобы под панелью «Поражение» не продолжался бой
        // по телу героя. Новых врагов заход уже не создаёт (WaveSpawner.Stop до сигнала RunLost).
        // Disabled выключает _Process и _PhysicsProcess у Enemies и всех его потомков, а их тела и зоны
        // уходят из физики. Дерево целиком на паузу не ставится: HUD и камера работают как обычно.
        // Запись отложена: смертельный удар обычно приходит из сигнала зоны (area_entered), пока движок
        // рассылает события физики, а выключать в это время узлы с CollisionObject внутри нельзя — движок пишет
        // ошибку и зону, которая шлёт сигнал, из физики не убирает. SetDeferred откладывает запись до конца кадра,
        // как в HitboxComponent и HurtboxComponent (в C++ — лямбда в очереди главного цикла).
        _enemiesRoot.SetDeferred(Node.PropertyName.ProcessMode, (int)ProcessModeEnum.Disabled);
    }

    private void OnRestartRequested()
    {
        // Две отложенные перезагрузки подряд: вторая застала бы дерево без текущей сцены и дала бы ошибку движка.
        if (_restartQueued)
            return;
        _restartQueued = true;

        // Всё состояние захода живёт в сцене, автозагрузок нет: новый заход — это перезагрузка сцены.
        // ReloadCurrentScene сразу вынимает текущую сцену из дерева, а сигнал пришёл посреди обработки
        // нажатия кнопки HUD. CallDeferred откладывает вызов до конца кадра (в C++ — лямбда в очереди главного цикла).
        GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }

    // ---------- Лагерь (шаг 10) ----------

    private void OnRunWon()
    {
        // Прямой запуск сцены (без меню и лагеря): уровень не выбран, отмечать нечего.
        Session session = GetNode<Session>(Session.AutoloadPath);
        if (session.SelectedLevelId.Length == 0)
            return;

        // Пройденная ступень открывает следующую (DESIGN.md, 9). На диск не пишет: сохранит лагерь при возврате.
        // Ступень выбрана через TrySelectRun и потому открыта: исключения MarkCleared здесь не ожидаются.
        if (session.Profile.Tiers.MarkCleared(session.SelectedLevelId, session.SelectedTier))
            GD.Print($"{Name}: пройдена ступень {session.SelectedTier} уровня {session.SelectedLevelId}, открыта следующая.");
    }

    private void OnCampRequested()
    {
        // Тот же флаг, что у перезапуска: перезапуск и лагерь в одном кадре дали бы две смены сцены.
        if (_restartQueued)
            return;
        _restartQueued = true;

        // SceneRouter сам откладывает смену сцены до конца кадра и не даёт поставить вторую.
        GetNode<SceneRouter>(SceneRouter.AutoloadPath).GoToCamp();
    }
}
