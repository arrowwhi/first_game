using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Строка основной характеристики на экране характеристик: «Сила — 12 → 14» и кнопки «−» и «+».
/// Это вид (CLAUDE.md, «Интерфейс»): показывает то, что задал экран, и сообщает о нажатиях сигналами.
/// Очки сам не считает и модель не трогает: доступность кнопок и тексты приходят из <see cref="SetState"/>.
/// </summary>
public partial class PrimaryStatRow : HBoxContainer
{
    /// <summary>Нажат «+»; аргумент — число <c>StatId</c> строки.</summary>
    [Signal]
    public delegate void PlusClickedEventHandler(int stat);

    /// <summary>Нажат «−»; аргумент — число <c>StatId</c> строки.</summary>
    [Signal]
    public delegate void MinusClickedEventHandler(int stat);

    [Export] private StatRow _row = null!;
    [Export] private Button _minus = null!;
    [Export] private Button _plus = null!;

    /// <summary>
    /// Какая характеристика в строке: число <c>StatId</c>. Строка его не толкует, только возвращает в сигналах,
    /// как адрес ячейки у <see cref="ItemCell"/>.
    /// </summary>
    public int Stat { get; set; }

    /// <summary>Кнопка «+». Для проверок скриптом.</summary>
    public Button PlusButton => _plus;

    /// <summary>Кнопка «−». Для проверок скриптом.</summary>
    public Button MinusButton => _minus;

    /// <summary>Текст значения, как на экране. Для проверок скриптом.</summary>
    public string ValueText => _row.Value;

    public override void _Ready()
    {
        // Кнопки — дети строки и живут столько же: отписка не нужна.
        _plus.Pressed += () => EmitSignal(SignalName.PlusClicked, Stat);
        _minus.Pressed += () => EmitSignal(SignalName.MinusClicked, Stat);
    }

    /// <summary>Тексты, цвет значения (<c>null</c> — из темы) и доступность кнопок.</summary>
    public void SetState(string caption, string value, Color? valueColor, bool canPlus, bool canMinus)
    {
        _row.Set(caption, value, valueColor);
        _plus.Disabled = !canPlus;
        _minus.Disabled = !canMinus;
    }
}
