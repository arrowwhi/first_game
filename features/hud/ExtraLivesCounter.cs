using Game.Core.Stats;
using Game.Player;
using Godot;

namespace Game.Hud;

/// <summary>
/// Запас дополнительных жизней героя рядом с полоской HP («♥ ×N»). Скрыт, пока жизней нет (на старте их нет,
/// DESIGN.md, 4). Один скрипт без отдельного презентера (CLAUDE.md, «Интерфейс», п. 6): слушает характеристики героя
/// (ExtraLives) и Hero.Revived, число читает из Hero.ExtraLivesLeft. Героя только читает.
/// </summary>
public partial class ExtraLivesCounter : PanelContainer
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private Hero? _hero;

    [Export] private Label _label = null!;

    // Герой, на чьи сигналы виджет подписан сейчас. Отдельно от _hero, как в ManaBar.
    private Hero? _bound;

    // Шаблон надписи из .tscn («♥ ×{0}»), код подставляет число.
    private string _format = "";

    /// <summary>Сколько жизней показано сейчас (0 — виджет скрыт). Для проверок скриптом.</summary>
    public int ShownLives { get; private set; }

    /// <summary>Надпись сейчас. Для проверок скриптом.</summary>
    public string Text => _label.Text;

    /// <summary>Подключает героя из кода. Можно звать до и после добавления в дерево.</summary>
    public void Setup(Hero hero)
    {
        _hero = hero;
        if (IsNodeReady() && IsInsideTree())
            Bind(hero);
    }

    public override void _Ready()
    {
        _format = _label.Text;
        Visible = false;
        if (_hero != null)
            Bind(_hero);
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписка снята в _ExitTree, восстанавливаем. При первом входе это сделает _Ready.
        if (IsNodeReady() && _hero != null)
            Bind(_hero);
    }

    public override void _ExitTree()
    {
        // Виджет может жить меньше героя: подписки хранятся у героя и его характеристик.
        Unbind();
    }

    private void Bind(Hero hero)
    {
        Unbind();
        _bound = hero;
        _bound.Revived += OnRevived;
        _bound.Stats.StatsChanged += OnStatsChanged;
        Refresh();
    }

    private void Unbind()
    {
        if (_bound != null && IsInstanceValid(_bound))
        {
            _bound.Revived -= OnRevived;
            // Характеристики — дочерний узел героя: если герой ещё не удалён, то и они на месте.
            if (IsInstanceValid(_bound.Stats))
                _bound.Stats.StatsChanged -= OnStatsChanged;
        }
        _bound = null;
    }

    private void OnRevived(int livesLeft) => Refresh();

    private void OnStatsChanged(int statId)
    {
        if (statId == (int)StatId.ExtraLives)
            Refresh();
    }

    private void Refresh()
    {
        ShownLives = _bound != null && IsInstanceValid(_bound) ? _bound.ExtraLivesLeft : 0;
        _label.Text = string.Format(_format, ShownLives);
        Visible = ShownLives > 0;
    }
}
