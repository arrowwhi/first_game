using Godot;

namespace Game.Hud;

/// <summary>
/// Счётчик золота захода в HUD. Виджет только показывает (CLAUDE.md, «Интерфейс», п. 3): число ему передаёт
/// презентер <see cref="HudRoot"/> по сигналу добычи. До первого числа скрыт.
/// </summary>
public partial class GoldCounter : PanelContainer
{
    [Export] private Label _label = null!;

    // Шаблон надписи из .tscn («Золото: {0}»), код подставляет число.
    private string _format = "";

    /// <summary>Надпись сейчас. Для проверок скриптом.</summary>
    public string Text => _label.Text;

    public override void _Ready()
    {
        _format = _label.Text;
        Visible = false;
    }

    /// <summary>Показывает золото захода.</summary>
    public void ShowGold(int total)
    {
        _label.Text = string.Format(_format, total);
        Visible = true;
    }
}
