using Game.Player;
using Godot;

namespace Game.Hud;

/// <summary>
/// Полоска барьера на месте полоски щита (у мага щита нет). Один скрипт без отдельного презентера (CLAUDE.md,
/// «Интерфейс», п. 6). Пока барьер поднят — остаток предела и время (своя заливка); опущен — перезарядка, полная
/// полоска — можно поднимать. Слушает сигналы барьера, а отсчёты читает каждый кадр, пока они идут. Барьер только
/// читает. Пока барьера нет (приём класса другой) или он не подключён, полоска скрыта.
/// </summary>
public partial class BarrierBar : ProgressBar
{
    [Export] private Barrier? _barrier;

    [Export] private Label _valueLabel = null!;
    [Export] private StyleBox? _fillActive;
    [Export] private StyleBox? _fillCooldown;

    /// <summary>Надпись готового барьера: {0} — цена в мане.</summary>
    [Export] private string _readyFormat = "Барьер готов ({0} маны)";

    /// <summary>Надпись перезарядки: {0} — секунды.</summary>
    [Export] private string _cooldownFormat = "Барьер: {0:0.0} с";

    private Barrier? _bound;

    // Надпись поднятого барьера — текст метки в .tscn: {0} остаток, {1} предел, {2} секунды.
    private string _activeFormat = "";

    /// <summary>Надпись на полоске сейчас. Для проверок скриптом.</summary>
    public string ValueText => _valueLabel.Text;

    /// <summary>Подключает барьер из кода. Можно звать до и после добавления в дерево.</summary>
    public void Setup(Barrier barrier)
    {
        _barrier = barrier;
        if (IsNodeReady() && IsInsideTree())
            Bind(barrier);
    }

    public override void _Ready()
    {
        _activeFormat = _valueLabel.Text;
        Visible = false;
        SetProcess(false);
        if (_barrier != null)
            Bind(_barrier);
    }

    public override void _EnterTree()
    {
        if (IsNodeReady() && _barrier != null)
            Bind(_barrier);
    }

    public override void _ExitTree()
    {
        Unbind();
    }

    public override void _Process(double delta)
    {
        Refresh();
    }

    private void Bind(Barrier barrier)
    {
        Unbind();
        _bound = barrier;
        _bound.Raised += OnRaised;
        _bound.Absorbed += OnAbsorbed;
        _bound.Ended += OnEnded;
        _bound.AvailableChanged += OnAvailableChanged;
        OnAvailableChanged(barrier.Available);
    }

    private void Unbind()
    {
        if (_bound != null && IsInstanceValid(_bound))
        {
            _bound.Raised -= OnRaised;
            _bound.Absorbed -= OnAbsorbed;
            _bound.Ended -= OnEnded;
            _bound.AvailableChanged -= OnAvailableChanged;
        }
        _bound = null;
    }

    private void OnRaised(float capacity) => Wake();

    private void OnAbsorbed(float absorbed, float left, Vector3 sourcePosition) => Wake();

    private void OnEnded(bool broken) => Wake();

    private void OnAvailableChanged(bool available)
    {
        Visible = available;
        Wake();
    }

    private void Wake()
    {
        SetProcess(Visible);
        Refresh();
    }

    private void Refresh()
    {
        if (_bound == null || !IsInstanceValid(_bound))
            return;

        bool active = _bound.IsActive;
        StyleBox? fill = active ? _fillActive : _fillCooldown;
        if (fill != null)
            AddThemeStyleboxOverride("fill", fill);

        MaxValue = 1.0;
        if (active)
        {
            Value = _bound.Capacity > 0f ? _bound.Left / _bound.Capacity : 0f;
            _valueLabel.Text = string.Format(_activeFormat, Mathf.RoundToInt(_bound.Left), Mathf.RoundToInt(_bound.Capacity),
                _bound.TimeLeft);
            return;
        }

        float total = _bound.Cooldown;
        float left = _bound.CooldownLeft;
        Value = total > 0f ? 1f - left / total : 1f;
        _valueLabel.Text = left > 0f
            ? string.Format(_cooldownFormat, left)
            : string.Format(_readyFormat, Mathf.RoundToInt(_bound.ManaCost));
        if (left <= 0f)
            SetProcess(false);
    }
}
