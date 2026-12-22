using Godot;

namespace Game.Shared;

/// <summary>
/// Строка «название — значение»: характеристика героя, свойство и бонус в подсказке, строка сравнения, цена.
/// Название слева, значение прижато вправо. Только показывает: тексты и цвет значения задаёт экран или подсказка.
/// </summary>
public partial class StatRow : HBoxContainer
{
    [Export] private Label _caption = null!;
    [Export] private Label _value = null!;

    private string _captionText = "";
    private string _valueText = "";
    private Color? _valueColor;

    /// <summary>Название слева.</summary>
    [Export]
    public string Caption
    {
        get => _captionText;
        set
        {
            _captionText = value;
            Refresh();
        }
    }

    /// <summary>Значение справа, уже записанное текстом (<see cref="ItemTextFormat"/>).</summary>
    [Export]
    public string Value
    {
        get => _valueText;
        set
        {
            _valueText = value;
            Refresh();
        }
    }

    /// <summary>Задаёт оба текста и цвет значения; <c>null</c> — цвет надписи из темы.</summary>
    public void Set(string caption, string value, Color? valueColor = null)
    {
        _captionText = caption;
        _valueText = value;
        _valueColor = valueColor;
        Refresh();
    }

    public override void _Ready() => Refresh();

    private void Refresh()
    {
        // Сеттеры [Export]-свойств движок зовёт ещё при создании узла, до назначения ссылок на дочерние узлы.
        if (!IsNodeReady())
            return;

        _caption.Text = _captionText;
        _value.Text = _valueText;
        if (_valueColor is { } color)
            _value.AddThemeColorOverride("font_color", color);
        else
            _value.RemoveThemeColorOverride("font_color");
    }
}
