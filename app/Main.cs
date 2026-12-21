using System.Collections.Generic;
using Game.Enemies;
using Game.Hud;
using Game.Player;
using Godot;

namespace Game.App;

/// <summary>
/// Корень главной сцены: собирает бой шага 2. Ставит героя в точку старта арены, создаёт врагов
/// у точек появления и натравливает их на героя, подключает HUD к здоровью героя,
/// по просьбе HUD перезапускает бой. До шага 3 (волны и RunController) состояние боя живёт в этой сцене.
/// </summary>
public partial class Main : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;

    /// <summary>Сцена врага, которого создаёт бой.</summary>
    [Export] private PackedScene _enemyScene = null!;

    /// <summary>Родитель созданных врагов.</summary>
    [Export] private Node3D _enemiesRoot = null!;

    /// <summary>Точка, где встаёт герой. Узел из сцены арены.</summary>
    [Export] private Node3D _heroStart = null!;

    /// <summary>Узел, чьи дочерние Node3D — точки появления врагов. Из сцены арены.</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>Сколько врагов создаётся при старте. Волны появятся на шаге 3.</summary>
    [Export] private int _enemyCount = 4;

    // Перезагрузка уже стоит в очереди: второе нажатие в том же кадре не ставит вторую.
    private bool _restartQueued;

    public override void _Ready()
    {
        // Дети уже прошли _Ready (сначала дети, потом родитель): герой, арена и HUD готовы.
        _hero.GlobalPosition = _heroStart.GlobalPosition;

        _hud.Setup(_hero.Health);
        // HUD — дочерний узел и живёт столько же, сколько Main. Отписка в _ExitTree ниже — для симметрии
        // с подпиской: если Main когда-нибудь вынут из дерева, HUD не позовёт его зря.
        _hud.RestartRequested += OnRestartRequested;

        SpawnEnemies();
    }

    public override void _ExitTree()
    {
        _hud.RestartRequested -= OnRestartRequested;
    }

    private void SpawnEnemies()
    {
        // List<T> — динамический массив, как std::vector в C++.
        var points = new List<Node3D>();
        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is Node3D point)
                points.Add(point);
        }

        if (points.Count == 0)
        {
            GD.PushError($"{Name}: у {_spawnPoints.Name} нет дочерних точек появления, враги не созданы.");
            return;
        }

        for (int i = 0; i < _enemyCount; i++)
        {
            // Точки берутся равномерно по списку: 4 врага из 12 точек встают в 1-ю, 4-ю, 7-ю и 10-ю,
            // то есть в углы арены. Если врагов больше, чем точек, некоторые точки повторяются.
            Node3D point = points[i * points.Count / _enemyCount];

            // Instantiate<T> создаёт копию сцены и приводит корень к типу, как static_cast после new в C++.
            var enemy = _enemyScene.Instantiate<Enemy>();
            // Position — координата относительно родителя, а точка дана в мировых: переводим в систему _enemiesRoot.
            // До AddChild GlobalPosition у врага не задать: он ещё не в дереве.
            enemy.Position = _enemiesRoot.ToLocal(point.GlobalPosition);
            // Цель — герой как Node3D: в features/enemies класс Hero не упоминается.
            enemy.Setup(_hero);
            // forceReadableName: имена SkeletonMinion2, SkeletonMinion3 вместо служебных @CharacterBody3D@N.
            _enemiesRoot.AddChild(enemy, forceReadableName: true);
        }
    }

    private void OnRestartRequested()
    {
        // Две отложенные перезагрузки подряд: вторая застала бы дерево без текущей сцены и дала бы ошибку движка.
        if (_restartQueued)
            return;
        _restartQueued = true;

        // Всё состояние боя живёт в сцене, автозагрузок нет: перезапуск — это перезагрузка сцены.
        // ReloadCurrentScene сразу вынимает текущую сцену из дерева, а сигнал пришёл посреди обработки
        // нажатия кнопки HUD. CallDeferred откладывает вызов до конца кадра (в C++ — лямбда в очереди главного цикла).
        GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }
}
