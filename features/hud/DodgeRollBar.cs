using Game.Player;
using Godot;

namespace Game.Hud;

/// <summary>
/// Полоска перезарядки переката на месте полоски щита (у лучника щита нет). Один скрипт без отдельного презентера
/// (CLAUDE.md, «Интерфейс», п. 6): слушает сигналы переката, а отсчёт перезарядки читает каждый кадр, пока он идёт
/// (сигнала на него нет, как на отсчёт пробития щита). Полная полоска — перекат готов. Перекат только читает.
/// Пока переката нет (приём класса другой) или он не подключён, полоска скрыта.
/// </summary>
public partial class DodgeRollBar : ProgressBar
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private DodgeRoll? _roll;

    [Export] private Label _valueLabel = null!;

    private DodgeRoll? _bound;

    // Шаблоны надписей лежат в .tscn: готовый перекат и отсчёт перезарядки.
    [Export] private string _readyText = "Перекат готов";
    private string _cooldownFormat = "";

    /// <summary>Надпись на полоске сейчас. Для проверок скриптом.</summary>
    public string ValueText => _valueLabel.Text;

    /// <summary>Подключает перекат из кода. Можно звать до и после добавления в дерево.</summary>
    public void Setup(DodgeRoll roll)
    {
        _roll = roll;
        if (IsNodeReady() && IsInsideTree())
            Bind(roll);
    }

    public override void _Ready()
    {
        _cooldownFormat = _valueLabel.Text;
        Visible = false;
        SetProcess(false);
        if (_roll != null)
            Bind(_roll);
    }

    public override void _EnterTree()
    {
        if (IsNodeReady() && _roll != null)
            Bind(_roll);
    }

    public override void _ExitTree()
    {
        // Полоска может жить меньше героя: подписка += хранится в узле переката.
        Unbind();
    }

    public override void _Process(double delta)
    {
        Refresh();
    }

    private void Bind(DodgeRoll roll)
    {
        Unbind();
        _bound = roll;
        _bound.Started += OnStarted;
        _bound.AvailableChanged += OnAvailableChanged;
        OnAvailableChanged(roll.Available);
    }

    private void Unbind()
    {
        if (_bound != null && IsInstanceValid(_bound))
        {
            _bound.Started -= OnStarted;
            _bound.AvailableChanged -= OnAvailableChanged;
        }
        _bound = null;
    }

    private void OnStarted(Vector3 direction)
    {
        SetProcess(true);
        Refresh();
    }

    private void OnAvailableChanged(bool available)
    {
        Visible = available;
        SetProcess(available);
        Refresh();
    }

    private void Refresh()
    {
        if (_bound == null || !IsInstanceValid(_bound))
            return;
        float total = _bound.Cooldown;
        float left = _bound.CooldownLeft;
        MaxValue = 1.0;
        Value = total > 0f ? 1f - left / total : 1f;
        _valueLabel.Text = left > 0f ? string.Format(_cooldownFormat, left) : _readyText;
        // Перезарядка кончилась — кадры не нужны до следующего рывка.
        if (left <= 0f)
            SetProcess(false);
    }
}
