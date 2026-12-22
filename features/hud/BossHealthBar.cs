using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Полоска здоровья босса: имя сверху, большая полоска под ним. Один скрипт без отдельного презентера
/// (CLAUDE.md, «Интерфейс», п. 6): слушает HealthChanged и Died здоровья, которое ей передали, и пишет значение
/// в ProgressBar. Какого врага показать, решает презентер (HudRoot). Здоровье только читает.
/// Пока босса нет, полоска скрыта; по смерти босса прячется и отписывается.
/// </summary>
public partial class BossHealthBar : VBoxContainer
{
    [Export] private Label _nameLabel = null!;
    [Export] private ProgressBar _bar = null!;

    // Здоровье, на чьи сигналы полоска подписана сейчас. Босс живёт меньше HUD: отписка по Died и в _ExitTree.
    private HealthComponent? _bound;

    /// <summary>Показываемое имя. Для проверок скриптом.</summary>
    public string ShownName => _nameLabel.Text;

    /// <summary>Показываемое здоровье (значение полоски). Для проверок скриптом.</summary>
    public double ShownHealth => _bar.Value;

    public override void _Ready()
    {
        Visible = false;
    }

    /// <summary>Показать здоровье врага с этим именем. Вызывать после _Ready (HudRoot зовёт из обработчиков захода).</summary>
    public void Setup(HealthComponent health, string displayName)
    {
        Unbind();

        if (health.IsDead)
        {
            Visible = false;
            return;
        }

        _nameLabel.Text = displayName;
        _bound = health;
        _bound.HealthChanged += OnHealthChanged;
        _bound.Died += OnDied;

        // Начальное значение читаем сами: сигнал придёт только при первом уроне.
        OnHealthChanged(health.Current, health.MaxHealth);
        Visible = true;
    }

    public override void _ExitTree()
    {
        // Подписка += хранится в здоровье босса: если HUD уберут раньше босса, его сигнал позвал бы удалённый объект.
        Unbind();
    }

    private void Unbind()
    {
        // Босс мог быть уже удалён: у удалённого объекта отписываться не от чего.
        if (_bound != null && IsInstanceValid(_bound))
        {
            _bound.HealthChanged -= OnHealthChanged;
            _bound.Died -= OnDied;
        }

        _bound = null;
    }

    private void OnHealthChanged(float current, float max)
    {
        _bar.MaxValue = max;
        _bar.Value = current;
    }

    private void OnDied()
    {
        Unbind();
        Visible = false;
    }
}
