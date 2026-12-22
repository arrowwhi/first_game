using Game.Player;
using Godot;

namespace Game.Hud;

/// <summary>
/// Полоска маны героя под полосками здоровья и щита. Один скрипт без отдельного презентера (CLAUDE.md, «Интерфейс», п. 6):
/// слушает ManaComponent.ManaChanged и пишет запас в ProgressBar. Ману только читает. Без маны полоска скрыта.
/// </summary>
public partial class ManaBar : ProgressBar
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private ManaComponent? _mana;

    [Export] private Label _valueLabel = null!;

    // Мана, на чей сигнал полоска подписана сейчас. Отдельно от _mana, как в ShieldBar.
    private ManaComponent? _bound;

    // Шаблон надписи из .tscn («Мана {0} / {1}»), код подставляет числа.
    private string _valueFormat = "";

    /// <summary>Надпись на полоске сейчас. Для проверок скриптом.</summary>
    public string ValueText => _valueLabel.Text;

    /// <summary>Подключает ману из кода. Можно звать до и после добавления в дерево.</summary>
    public void Setup(ManaComponent mana)
    {
        _mana = mana;
        if (IsNodeReady() && IsInsideTree())
            Bind(mana);
    }

    public override void _Ready()
    {
        _valueFormat = _valueLabel.Text;
        Visible = false;
        if (_mana != null)
            Bind(_mana);
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписка снята в _ExitTree, восстанавливаем. При первом входе это сделает _Ready.
        if (IsNodeReady() && _mana != null)
            Bind(_mana);
    }

    public override void _ExitTree()
    {
        // Полоска может жить меньше героя: подписка += хранится в компоненте маны.
        Unbind();
    }

    private void Bind(ManaComponent mana)
    {
        Unbind();
        _bound = mana;
        _bound.ManaChanged += OnManaChanged;
        Visible = true;
        // Начальная картинка из свойств: Setup маны мог прийти до подключения.
        OnManaChanged(mana.Current, mana.Max);
    }

    private void Unbind()
    {
        if (_bound != null && IsInstanceValid(_bound))
            _bound.ManaChanged -= OnManaChanged;
        _bound = null;
    }

    private void OnManaChanged(float current, float max)
    {
        MaxValue = max;
        Value = current;
        // Вниз: 19,9 маны — это ещё не 20, способность за 20 не применить.
        _valueLabel.Text = string.Format(_valueFormat, Mathf.FloorToInt(current), Mathf.RoundToInt(max));
    }
}
