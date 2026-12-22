using Game.Player;
using Godot;

namespace Game.Hud;

/// <summary>
/// Полоска прочности щита под полоской здоровья. Один скрипт без отдельного презентера (CLAUDE.md, «Интерфейс», п. 6):
/// слушает сигналы щита и пишет прочность в ProgressBar. Пробитый щит — другой цвет заливки и надпись с отсчётом.
/// Пока щит недоступен (в руках не оружие ближнего боя) или не подключён, полоска скрыта. Щит только читает.
/// </summary>
public partial class ShieldBar : ProgressBar
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private Shield? _shield;

    [Export] private Label _valueLabel = null!;
    [Export] private Label _brokenLabel = null!;
    [Export] private StyleBox? _fillNormal;
    [Export] private StyleBox? _fillBroken;

    // Щит, на чьи сигналы полоска подписана сейчас. Отдельно от _shield, как в HudRoot: после выхода из дерева
    // подписок нет, а _shield помнит, к чему привязаться при возвращении.
    private Shield? _bound;

    // Шаблоны надписей лежат в .tscn, код подставляет числа (string.Format — как snprintf по строке формата).
    private string _valueFormat = "";
    private string _brokenFormat = "";

    /// <summary>Видна ли сейчас надпись «щит пробит». Для проверок скриптом.</summary>
    public bool ShowsBroken => _brokenLabel.Visible;

    /// <summary>Подключает щит из кода. Можно звать до и после добавления в дерево.</summary>
    public void Setup(Shield shield)
    {
        _shield = shield;
        if (IsNodeReady() && IsInsideTree())
            Bind(shield);
    }

    public override void _Ready()
    {
        _valueFormat = _valueLabel.Text;
        _brokenFormat = _brokenLabel.Text;
        _brokenLabel.Visible = false;
        Visible = false;
        SetProcess(false);

        if (_shield != null)
            Bind(_shield);
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписки сняты в _ExitTree, восстанавливаем. При первом входе это сделает _Ready.
        if (IsNodeReady() && _shield != null)
            Bind(_shield);
    }

    public override void _ExitTree()
    {
        // Полоска может жить меньше щита (HUD убрали, а герой остался): подписка += хранится в щите,
        // и без отписки его сигнал позвал бы удалённый объект.
        Unbind();
    }

    public override void _Process(double delta)
    {
        // Отсчёт пробития меняется каждый кадр, сигнала на это нет: читаем, пока щит пробит.
        if (_bound != null && IsInstanceValid(_bound) && _bound.IsBroken)
            _brokenLabel.Text = string.Format(_brokenFormat, _bound.BrokenTimeLeft);
    }

    private void Bind(Shield shield)
    {
        Unbind();

        _bound = shield;
        _bound.DurabilityChanged += OnDurabilityChanged;
        _bound.BrokenChanged += OnBrokenChanged;
        _bound.AvailableChanged += OnAvailableChanged;

        // Начальная картинка из свойств: сигналы Setup щита могли прийти до подключения.
        OnDurabilityChanged(shield.Durability, shield.MaxDurability);
        OnBrokenChanged(shield.IsBroken);
        OnAvailableChanged(shield.Available);
    }

    private void Unbind()
    {
        // Щит мог быть удалён раньше полоски: у удалённого отписываться не от чего.
        if (_bound != null && IsInstanceValid(_bound))
        {
            _bound.DurabilityChanged -= OnDurabilityChanged;
            _bound.BrokenChanged -= OnBrokenChanged;
            _bound.AvailableChanged -= OnAvailableChanged;
        }

        _bound = null;
    }

    private void OnDurabilityChanged(float current, float max)
    {
        MaxValue = max;
        Value = current;
        _valueLabel.Text = string.Format(_valueFormat, Mathf.RoundToInt(current), Mathf.RoundToInt(max));
    }

    private void OnBrokenChanged(bool broken)
    {
        _brokenLabel.Visible = broken;
        _valueLabel.Visible = !broken;
        StyleBox? fill = broken ? _fillBroken : _fillNormal;
        if (fill != null)
            AddThemeStyleboxOverride("fill", fill);
        SetProcess(broken);
        if (broken && _bound != null)
            _brokenLabel.Text = string.Format(_brokenFormat, _bound.BrokenTimeLeft);
    }

    private void OnAvailableChanged(bool available)
    {
        Visible = available;
    }
}
