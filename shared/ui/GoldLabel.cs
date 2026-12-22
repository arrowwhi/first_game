using Godot;

namespace Game.Shared;

/// <summary>
/// Строка золота: монета и сумма с разделением разрядов («1 250»). Только показывает: сумму задаёт экран
/// по событию кошелька (<c>Wallet.Changed</c>). <see cref="Short"/> — сумме не хватает на покупку, она красная.
/// </summary>
public partial class GoldLabel : HBoxContainer
{
    [Export] private Control _coin = null!;
    [Export] private Label _amountLabel = null!;

    private int _amount;
    private bool _short;

    /// <summary>Сколько золота показать.</summary>
    [Export]
    public int Amount
    {
        get => _amount;
        set
        {
            _amount = value;
            Refresh();
        }
    }

    /// <summary>Не хватает золота: сумма красным цветом «хуже» из темы.</summary>
    [Export]
    public bool Short
    {
        get => _short;
        set
        {
            _short = value;
            Refresh();
        }
    }

    /// <summary>Текст суммы, как на экране. До готовности узла — та же запись из <see cref="Amount"/>. Для проверок скриптом.</summary>
    public string Text => IsNodeReady() ? _amountLabel.Text : ItemTextFormat.Gold(_amount);

    public override void _Ready()
    {
        // Монета — квадрат со скруглением в половину стороны; цвет из темы (UiColors.Gold).
        _coin.SelfModulate = UiColors.Gold(this);
        Refresh();
    }

    private void Refresh()
    {
        if (!IsNodeReady())
            return;

        _amountLabel.Text = ItemTextFormat.Gold(_amount);
        _amountLabel.AddThemeColorOverride("font_color", _short ? UiColors.Delta(this, -1) : UiColors.Gold(this));
    }
}
