using Game.Enemies;
using Game.Player;
using Godot;

namespace Game.Run;

/// <summary>
/// Тестовая сцена захода: арена, герой, камера и run.tscn без интерфейса. Пишет в журнал всё, что делают
/// RunController и WaveSpawner, сам начинает заход и сам закрывает перерывы через _nextWaveDelay секунд.
/// Выбор способности (шаг 8) делает сам: берёт первый вариант.
/// В игру не входит.
/// </summary>
public partial class RunSandbox : Node3D
{
    [Export] private RunController _run = null!;
    [Export] private WaveSpawner _spawner = null!;
    [Export] private Hero _hero = null!;

    /// <summary>Точка, где встаёт герой. Узел из сцены арены.</summary>
    [Export] private Node3D _heroStart = null!;

    /// <summary>Через сколько секунд после начала перерыва сама начинается следующая волна.</summary>
    [Export] private float _nextWaveDelay = 2f;

    private double _time;

    public override void _Ready()
    {
        // Дети уже прошли _Ready (сначала дети, потом родитель): арена, герой и заход готовы.
        _hero.GlobalPosition = _heroStart.GlobalPosition;

        // Заход и спаунер — дочерние узлы песочницы и живут столько же, сколько она: отписка не нужна.
        _run.WaveStarted += OnWaveStarted;
        _run.EnemiesRemainingChanged += OnEnemiesRemainingChanged;
        _run.WaveCleared += (wave, total) => Log($"волна {wave}/{total} пройдена");
        _run.IntermissionStarted += OnIntermissionStarted;
        _run.RunWon += () => Log("победа");
        _run.RunLost += () => Log($"поражение на волне {_run.CurrentWave}, осталось врагов {_run.EnemiesRemaining}");
        _spawner.SpawnWarned += position => Log($"маркер в {position}");
        _spawner.EnemySpawned += OnEnemySpawned;
        _run.AbilityChoiceRequested += OnAbilityChoiceRequested;

        // Подписчики подключены: первые сигналы волны 1 придут прямо внутри StartRun.
        _run.StartRun();
    }

    public override void _PhysicsProcess(double delta)
    {
        _time += delta;
    }

    private void OnWaveStarted(int wave, int totalWaves)
    {
        Log($"волна {wave}/{totalWaves} началась, врагов {_run.EnemiesTotal}");
    }

    private void OnEnemiesRemainingChanged(int remaining, int total)
    {
        Log($"осталось {remaining}/{total}");
    }

    private void OnEnemySpawned(Enemy enemy)
    {
        Log($"появился {enemy.Name} в {enemy.GlobalPosition}");
    }

    // async void — обработчик сигнала, который ждёт таймер и продолжается позже, в другом кадре
    // (как корутина C++20 с co_await). await ToSignal ждёт сигнал Timeout, не блокируя игру.
    private async void OnIntermissionStarted(int nextWave, int totalWaves)
    {
        Log($"перерыв перед волной {nextWave}/{totalWaves}, следующая через {_nextWaveDelay} с");

        // processInPhysics: таймер идёт по кадрам физики, с --fixed-fps результат повторяется.
        SceneTreeTimer timer = GetTree().CreateTimer(_nextWaveDelay, processAlways: false, processInPhysics: true);
        await ToSignal(timer, SceneTreeTimer.SignalName.Timeout);

        // За время ожидания песочницу могли закрыть: тогда к заходу не обращаемся.
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;

        _run.StartNextWave();
    }

    private void OnAbilityChoiceRequested(int kind)
    {
        // Отложенно: ChooseAbility из обработчика сигнала выбора сразу открыл бы следующий выбор внутри этого же вызова.
        Callable.From(ChooseFirst).CallDeferred();
    }

    private void ChooseFirst()
    {
        if (!_run.IsChoosingAbility)
            return;
        string id = _run.CurrentChoiceList[0].Id;
        Log($"выбор способности ({_run.ChoiceKind}): берём {id}");
        _run.ChooseAbility(id);
    }

    private void Log(string message)
    {
        GD.Print($"[{_time,6:F2}] {message}");
    }
}
