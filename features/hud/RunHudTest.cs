using System.Collections.Generic;
using Game.Player;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Тестовая сцена интерфейса захода: арена, герой, настоящий RunController с level_01 и HUD.
/// Собирает их так же, как будет собирать главная сцена: сначала HUD подключается к здоровью и заходу,
/// потом заход стартует. Отладочные клавиши убивают врагов и ранят героя, чтобы быстро пройти волны.
/// </summary>
public partial class RunHudTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private RunController _run = null!;
    [Export] private HudRoot _hud = null!;

    /// <summary>Точка, где встаёт герой. Узел из сцены арены.</summary>
    [Export] private Node3D _heroStart = null!;

    /// <summary>Урон герою по клавише U.</summary>
    [Export] private float _heroDamagePerPress = 25f;

    /// <summary>Урон, которым клавиши K и J убивают врага: заведомо больше любого здоровья.</summary>
    [Export] private float _killDamage = 1_000_000f;

    // Перезагрузка уже стоит в очереди: второе нажатие в том же кадре не ставит вторую.
    private bool _restartQueued;

    /// <summary>Сколько врагов в AliveEnemies. Для проверок скриптом: сам список из GDScript не виден.</summary>
    public int AliveEnemyCount => _run.AliveEnemies.Count;

    public override void _Ready()
    {
        // Дети уже прошли _Ready (сначала дети, потом родитель): герой, арена, контроллер и HUD готовы.
        _hero.GlobalPosition = _heroStart.GlobalPosition;

        // Порядок важен: подписчики до StartRun, потому что первые сигналы волны 1 приходят внутри него.
        _hud.Setup(_hero.Health);
        _hud.SetupRun(_run);
        _hud.RestartRequested += OnRestartRequested;

        _run.StartRun();
    }

    public override void _ExitTree()
    {
        _hud.RestartRequested -= OnRestartRequested;
    }

    // Отладочная сцена: клавиши проверяются напрямую, без действий ввода из project.godot.
    // K, J и U не заняты ни одним действием: на занятой клавише (D — это move_right) урон шёл бы вместе с бегом.
    public override void _UnhandledInput(InputEvent @event)
    {
        // is с шаблоном — проверка типа и полей в одном выражении, как dynamic_cast плюс if в C++.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.K:
                KillAllEnemies();
                break;
            case Key.J:
                KillOneEnemy();
                break;
            case Key.U:
                _hero.Health.TakeDamage(_heroDamagePerPress);
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>Убивает всех появившихся живых врагов волны.</summary>
    public void KillAllEnemies()
    {
        // Копия списка: каждая смерть убирает врага из AliveEnemies прямо во время обхода,
        // а менять коллекцию под foreach нельзя (как инвалидация итераторов std::vector в C++).
        var targets = new List<Node3D>(_run.AliveEnemies);
        foreach (Node3D enemy in targets)
            Kill(enemy);
    }

    /// <summary>Убивает одного врага: первого в AliveEnemies.</summary>
    public void KillOneEnemy()
    {
        if (_run.AliveEnemies.Count > 0)
            Kill(_run.AliveEnemies[0]);
    }

    private void Kill(Node3D enemy)
    {
        // Компонент здоровья — дочерний узел врага (enemy.tscn). Путь вниз по дереву правилами разрешён.
        var health = enemy.GetNodeOrNull<HealthComponent>("HealthComponent");
        // ?. — вызов, только если слева не null (в C++ — if (health) health->TakeDamage(...)).
        health?.TakeDamage(_killDamage);
    }

    private void OnRestartRequested()
    {
        // Две отложенные перезагрузки подряд: вторая застала бы дерево без текущей сцены и дала бы ошибку движка.
        if (_restartQueued)
            return;
        _restartQueued = true;

        // Новый заход — перезагрузка сцены (Won и Lost конечные). Сигнал пришёл посреди обработки нажатия кнопки,
        // поэтому перезагрузка откладывается до конца кадра (в C++ — лямбда в очереди главного цикла).
        GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }
}
