using Game.Enemies;
using Game.Hud;
using Game.Player;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена скелета-мага: настоящий герой с мечом и щитом, HUD со здоровьем, щитом и слотами оружия, стена, маги
/// в точках появления. N — новые маги, M — мелкий скелет перед героем (проверка, что круги мага бьют
/// только героя), R — оживить героя. Лежит в dev_tools/, потому что собирает героя и врагов вместе.
/// Открытые методы — для проверки без окна. В игру не входит.
/// </summary>
public partial class MageTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private NavigationRegion3D _navigationRegion = null!;

    [Export] private PackedScene _mageScene = null!;
    [Export] private PackedScene _minionScene = null!;

    /// <summary>Узел, чьи дочерние Node3D — точки появления магов.</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>Ставить магов в точки появления при запуске. Проверки без окна выключают и ставят сами.</summary>
    [Export] private bool _spawnOnReady = true;

    /// <summary>На каком расстоянии перед героем встаёт мелкий скелет по клавише M, м.</summary>
    [Export] private float _minionDistance = 3f;

    public override void _Ready()
    {
        // Запекание в главном потоке, как в EnemySandbox: сетка готова сразу, в том числе без окна.
        _navigationRegion.BakeNavigationMesh(onThread: false);

        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        // Строка слотов: видно, что в руках. Щит работает только с мечом.
        _hud.SetupWeapons(_hero);

        if (_spawnOnReady)
            SpawnMages();
    }

    // Отладочные клавиши проверяются напрямую, без действий ввода: N, M и R ничем не заняты.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.N:
                SpawnMages();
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

    /// <summary>Маг в этой точке с целью «герой».</summary>
    public Enemy SpawnMage(Vector3 position) => SpawnEnemy(_mageScene, position);

    /// <summary>По магу в каждую точку появления.</summary>
    public void SpawnMages()
    {
        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is Node3D point)
                SpawnMage(point.GlobalPosition);
        }
    }
}
