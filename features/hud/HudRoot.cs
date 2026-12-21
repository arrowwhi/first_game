using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Корень HUD и его презентер: показывает здоровье героя, а при смерти — панель с кнопкой перезапуска.
/// Модель (HealthComponent) только читает, сцену сам не перезагружает: просит об этом сигналом RestartRequested.
/// </summary>
public partial class HudRoot : CanvasLayer
{
    // Слушает корень сцены (сейчас тестовая сцена, на шаге 3 — RunController) и перезапускает игру.
    [Signal] public delegate void RestartRequestedEventHandler();

    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    // HealthComponent? — ссылка, которая может быть null; без ? компилятор предупреждал бы о null (как T* против T& в C++).
    [Export] private HealthComponent? _health;

    private ProgressBar _healthBar = null!;
    private Label _healthLabel = null!;
    private Control _deathPanel = null!;
    private Button _restartButton = null!;

    // Компонент, на чьи сигналы подписан HUD прямо сейчас. Отдельно от _health: после выхода из дерева
    // подписок нет, а _health помнит, к чему привязаться при возвращении.
    private HealthComponent? _bound;

    /// <summary>Подключает модель из кода. Можно вызывать и до добавления в дерево, и после.</summary>
    public void Setup(HealthComponent health)
    {
        _health = health;

        // До _Ready узлы %HealthBar и прочие ещё не найдены, поэтому только запоминаем компонент:
        // _Ready привяжет его сам. После _Ready привязываем сразу.
        if (IsNodeReady())
            Bind(health);
    }

    public override void _Ready()
    {
        // % — поиск по уникальному имени внутри этой сцены, не зависит от того, где узел лежит в дереве.
        _healthBar = GetNode<ProgressBar>("%HealthBar");
        _healthLabel = GetNode<Label>("%HealthLabel");
        _deathPanel = GetNode<Control>("%DeathPanel");
        _restartButton = GetNode<Button>("%RestartButton");

        // += на сигнале — подписка, -= — отписка: как добавить/убрать функцию в списке std::function.
        // Кнопка — дочерний узел HUD и живёт столько же, поэтому от неё не отписываемся.
        _restartButton.Pressed += OnRestartPressed;

        if (_health != null)
            Bind(_health);
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево (узел вынули и вставили обратно): _Ready второй раз не вызывается,
        // а подписки сняты в _ExitTree — восстанавливаем их. При первом входе узел ещё не готов, тут ничего.
        if (IsNodeReady() && _health != null)
            Bind(_health);
    }

    public override void _ExitTree()
    {
        Unbind();
    }

    private void Bind(HealthComponent health)
    {
        Unbind();

        _bound = health;
        _bound.HealthChanged += OnHealthChanged;
        _bound.Died += OnDied;

        // Начальное значение читаем сами: в _Ready компонент сигнал не шлёт, а Current верен в любой момент.
        OnHealthChanged(health.Current, health.MaxHealth);
        if (health.IsDead)
            OnDied();
    }

    private void Unbind()
    {
        // Компонент мог быть уже удалён раньше HUD (IsInstanceValid — как проверка висячего указателя,
        // которой в C++ нет). У удалённого объекта отписываться не от чего.
        if (_bound != null && IsInstanceValid(_bound))
        {
            _bound.HealthChanged -= OnHealthChanged;
            _bound.Died -= OnDied;
        }

        _bound = null;
    }

    private void OnHealthChanged(float current, float max)
    {
        _healthBar.MaxValue = max;
        _healthBar.Value = current;

        // Обычное округление: погрешность float (99,0000153 после десяти ударов по 0,1) не должна давать лишнюю единицу.
        // Но живой герой (0,4 HP) не видит 0: для current > 0 показываем не меньше 1.
        int shown = Mathf.RoundToInt(current);
        if (current > 0f && shown < 1)
            shown = 1;
        _healthLabel.Text = $"{shown} / {Mathf.RoundToInt(max)}";

        // Здоровье вернули (Restore) — герой снова жив, панель смерти не нужна.
        if (current > 0f)
            _deathPanel.Visible = false;
    }

    private void OnDied()
    {
        _deathPanel.Visible = true;

        // Кнопка в фокусе сама нажимается на ui_accept (Enter, Space): своего действия ввода не нужно.
        _restartButton.GrabFocus();
    }

    private void OnRestartPressed()
    {
        // EmitSignal... — метод, который генератор кода Godot создал по делегату RestartRequestedEventHandler.
        EmitSignalRestartRequested();
    }
}
