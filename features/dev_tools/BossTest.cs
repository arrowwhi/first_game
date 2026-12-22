using Game.Enemies;
using Game.Hud;
using Game.Player;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена босса: настоящий герой со слотами оружия и щитом, HUD, стена, босс и простая полоска
/// его здоровья. Сцена исполняет просьбу босса о призыве (Enemy.SummonRequested) так, как это будет делать заход:
/// точки на кольце приводятся к навигационной сетке, призванные идут к герою. Лимит одновременно живых
/// призванных держит сцена (<see cref="_summonLimit"/>): сам босс их не считает.
/// B — новый босс (если прежнего нет), E — усиленный воин рядом с боссом для сравнения, M — мелкий скелет
/// перед героем, R — оживить героя. Лежит в dev_tools/, потому что собирает героя и врагов вместе.
/// Открытые методы — для проверки без окна. В игру не входит.
/// </summary>
public partial class BossTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private NavigationRegion3D _navigationRegion = null!;

    [Export] private PackedScene _bossScene = null!;
    [Export] private PackedScene _eliteScene = null!;
    [Export] private PackedScene _minionScene = null!;

    /// <summary>Где появляется босс.</summary>
    [Export] private Node3D _bossPoint = null!;

    [ExportGroup("Полоска босса")]
    [Export] private Control _bossBarRoot = null!;
    [Export] private Label _bossName = null!;
    [Export] private ProgressBar _bossBar = null!;

    /// <summary>Ставить босса при запуске. Проверки без окна выключают и ставят сами.</summary>
    [ExportGroup("Настройки")]
    [Export] private bool _spawnOnReady = true;

    /// <summary>
    /// Сколько призванных может быть живо одновременно. Лишние из просьбы не создаются. Черновое число сцены:
    /// в заходе лимит выберет сборка.
    /// </summary>
    [Export] private int _summonLimit = 6;

    /// <summary>На каком расстоянии перед героем встаёт мелкий скелет по клавише M, м.</summary>
    [Export] private float _minionDistance = 3f;

    /// <summary>Сдвиг усиленного воина от босса по клавише E, м.</summary>
    [Export] private Vector3 _eliteOffset = new(4f, 0f, 0f);

    private Enemy? _boss;

    /// <summary>Текущий босс; null, если его нет или он удалён.</summary>
    public Enemy? Boss => _boss != null && IsInstanceValid(_boss) ? _boss : null;

    /// <summary>Сколько призванных живо сейчас, включая тех, чьё создание отложено до конца кадра.</summary>
    public int SummonedAlive { get; private set; }

    /// <summary>Сколько призванных создано за всё время.</summary>
    public int SummonedTotal { get; private set; }

    /// <summary>Сколько просьб о призыве пришло.</summary>
    public int SummonRequests { get; private set; }

    public override void _Ready()
    {
        // Запекание в главном потоке, как в EnemySandbox: сетка готова сразу, в том числе без окна.
        // Сетка запечена под радиус босса (agent_radius в сцене): с ней босс не задевает стену.
        _navigationRegion.BakeNavigationMesh(onThread: false);

        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        _hud.SetupWeapons(_hero);
        _bossBarRoot.Visible = false;

        if (_spawnOnReady)
            SpawnBoss(_bossPoint.GlobalPosition);
    }

    // Отладочные клавиши проверяются напрямую, без действий ввода: B, E, M и R ничем не заняты.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.B:
                if (Boss == null)
                    SpawnBoss(_bossPoint.GlobalPosition);
                break;
            case Key.E:
                SpawnEnemy(_eliteScene, (Boss?.GlobalPosition ?? _bossPoint.GlobalPosition) + _eliteOffset);
                break;
            case Key.M:
                SpawnEnemy(_minionScene, _hero.GlobalPosition - _hero.GlobalBasis.Z * _minionDistance);
                break;
            case Key.R:
                _hero.Health.Restore();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>Враг из сцены в этой точке с целью «герой». Возвращает его.</summary>
    public Enemy SpawnEnemy(PackedScene scene, Vector3 position)
    {
        // Instantiate<T> создаёт копию сцены и приводит корень к типу, как static_cast после new в C++.
        var enemy = scene.Instantiate<Enemy>();
        enemy.Position = position;
        enemy.Setup(_hero);
        AddChild(enemy, forceReadableName: true);
        return enemy;
    }

    /// <summary>Босс в этой точке: цель «герой», полоска здоровья, исполнение призыва.</summary>
    public Enemy SpawnBoss(Vector3 position)
    {
        var boss = _bossScene.Instantiate<Enemy>();
        boss.Position = position;
        boss.Setup(_hero);
        // Босс живёт меньше сцены: при его удалении движок сам снимет эти подписки, отписка не нужна.
        boss.SummonRequested += OnSummonRequested;
        boss.Died += OnBossDied;
        boss.Health.HealthChanged += OnBossHealthChanged;
        AddChild(boss, forceReadableName: true);
        _boss = boss;

        _bossName.Text = boss.Def?.DisplayName ?? "";
        _bossBarRoot.Visible = boss.Def?.IsBoss ?? false;
        OnBossHealthChanged(boss.Health.Current, boss.Health.MaxHealth);
        return boss;
    }

    // Исполнение призыва — тот же контракт, что у захода: count врагов из scene по кругу радиуса radius вокруг center,
    // точки приведены к сетке, цель — герой. Отложенно: просьба приходит из кадра физики босса.
    private void OnSummonRequested(PackedScene scene, int count, Vector3 center, float radius)
    {
        SummonRequests++;
        if (scene == null)
        {
            GD.PushWarning($"{Name}: просьба о призыве без сцены, пропущена.");
            return;
        }

        int allowed = Mathf.Min(count, _summonLimit - SummonedAlive);
        for (int i = 0; i < allowed; i++)
        {
            float angle = Mathf.Tau * i / allowed;
            Vector3 position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            // Считаем сразу, а не при создании: две просьбы в одном кадре не обойдут лимит.
            SummonedAlive++;
            // Отложенный вызов метода этого узла, а не лямбды: если сцену удалят до конца кадра,
            // движок просто не позовёт метод удалённого узла.
            CallDeferred(MethodName.SpawnSummoned, scene, position);
        }
    }

    private void SpawnSummoned(PackedScene scene, Vector3 position)
    {
        Node node = scene.Instantiate();
        if (node is not Enemy enemy)
        {
            GD.PushError($"{Name}: корень сцены призыва {scene.ResourcePath} не Enemy.");
            // Узел не попал в дерево, его никто не удалит: освобождаем сразу, как delete в C++.
            node.Free();
            SummonedAlive--;
            return;
        }

        // Точка на кольце может оказаться в стене или за краем: ставим в ближайшую точку сетки.
        Vector3 onMesh = NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap, position);
        enemy.Position = ToLocal(onMesh);
        enemy.Setup(_hero);
        enemy.Died += OnSummonedDied;
        AddChild(enemy, forceReadableName: true);
        SummonedTotal++;
    }

    private void OnSummonedDied() => SummonedAlive--;

    // Полоска — вид, эта сцена — её презентер: значение пишется только здесь.
    private void OnBossHealthChanged(float current, float max)
    {
        _bossBar.MaxValue = max;
        _bossBar.Value = current;
    }

    private void OnBossDied() => _bossBarRoot.Visible = false;
}
