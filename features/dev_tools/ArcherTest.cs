using System.Collections.Generic;
using Game.Enemies;
using Game.Hud;
using Game.Player;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена скелета-стрелка: настоящий герой со щитом, стены и колонна, несколько стрелков.
/// Пишет в журнал смену состояний стрелков, урон по герою и смерти. Клавиша R ставит стрелков заново
/// и оживляет героя. В игру не входит.
/// </summary>
public partial class ArcherTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private NavigationRegion3D _navigationRegion = null!;

    /// <summary>Сцена стрелка: skeleton_archer.tscn.</summary>
    [Export] private PackedScene _archerScene = null!;

    /// <summary>Точки появления: по стрелку на каждого ребёнка (Marker3D).</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>Куда кладутся стрелки.</summary>
    [Export] private Node3D _archersRoot = null!;

    /// <summary>Писать в журнал смену состояний стрелков.</summary>
    [Export] private bool _logStates = true;

    // Последнее записанное состояние каждого стрелка: Dictionary — как std::unordered_map в C++.
    private readonly Dictionary<Enemy, string> _lastStates = new();

    public override void _Ready()
    {
        // Запекание в главном потоке, как в EnemySandbox: сетка готова сразу, в том числе без окна.
        _navigationRegion.BakeNavigationMesh(onThread: false);

        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        // Строка слотов: видно, что в руках. Щит работает только с мечом.
        _hud.SetupWeapons(_hero);
        // Герой — ребёнок сцены и живёт столько же: отписка не нужна.
        _hero.Health.HealthChanged += OnHeroHealthChanged;

        SpawnArchers();
    }

    // Отладочная сцена: клавиша проверяется напрямую, без действий ввода из project.godot. R не занята.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.R })
            return;

        ResetArchers();
        GetViewport().SetInputAsHandled();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_logStates)
            return;

        foreach (Node child in _archersRoot.GetChildren())
        {
            if (child is not Enemy archer || archer.StateMachine.Current is not { } state)
                continue;

            string name = state.Name;
            // TryGetValue — поиск без исключения, как find() у std::unordered_map.
            if (_lastStates.TryGetValue(archer, out string? last) && last == name)
                continue;

            _lastStates[archer] = name;
            GD.Print($"[ArcherTest] {archer.Name}: {name}, до героя {archer.HorizontalDistanceToTarget():0.0} м");
        }
    }

    /// <summary>Удаляет всех стрелков, ставит новых в точки появления и оживляет героя.</summary>
    public void ResetArchers()
    {
        foreach (Node child in _archersRoot.GetChildren())
            child.QueueFree();
        _lastStates.Clear();

        _hero.Health.Restore();
        SpawnArchers();
        GD.Print("[ArcherTest] стрелки поставлены заново");
    }

    private void SpawnArchers()
    {
        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is not Node3D point)
                continue;

            var archer = _archerScene.Instantiate<Enemy>();
            archer.Setup(_hero);
            _archersRoot.AddChild(archer, forceReadableName: true);
            archer.GlobalPosition = point.GlobalPosition;
            // Подписчик (сцена) живёт дольше стрелка: подписка пропадает вместе с ним, отписка не нужна.
            string archerName = archer.Name;
            archer.Died += () => GD.Print($"[ArcherTest] {archerName} умер");
        }
    }

    private void OnHeroHealthChanged(float current, float max)
    {
        GD.Print($"[ArcherTest] здоровье героя {current:0.#} / {max:0.#}");
    }
}
