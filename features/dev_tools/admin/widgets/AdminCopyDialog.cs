using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Окно «Создать копию» админки: поле нового Id, текст ошибки и кнопки. Виджет: проверять Id и создавать копию
/// он не умеет, только сообщает сигналами <see cref="Confirmed"/> (Enter или «Создать») и <see cref="Cancelled"/>
/// («Отмена» или Esc). Ошибку показывает экран через <see cref="ShowError"/>.
/// </summary>
public partial class AdminCopyDialog : Control
{
    [Signal] public delegate void ConfirmedEventHandler(string id);

    [Signal] public delegate void CancelledEventHandler();

    [Export] private Label _prompt = null!;
    [Export] private LineEdit _id = null!;
    [Export] private Label _error = null!;
    [Export] private Button _create = null!;
    [Export] private Button _cancel = null!;

    /// <summary>Шаблон подсказки: {0} — Id исходного ресурса, {1} — папка, куда ляжет файл.</summary>
    [Export] private string _promptFormat = "";

    /// <summary>Открыто ли окно. Для проверок скриптом.</summary>
    public bool IsOpen => Visible;

    /// <summary>Текст ошибки; пусто — ошибки нет. Для проверок скриптом.</summary>
    public string ErrorText => _error.Visible ? _error.Text : "";

    /// <summary>Поле нового Id. Для проверок скриптом.</summary>
    public LineEdit IdEdit => _id;

    public override void _Ready()
    {
        Visible = false;
        _id.TextSubmitted += text => EmitSignalConfirmed(text.Trim());
        _create.Pressed += () => EmitSignalConfirmed(_id.Text.Trim());
        _cancel.Pressed += () => EmitSignalCancelled();
    }

    public void Open(string sourceId, string folder, string suggested)
    {
        _prompt.Text = string.Format(_promptFormat, sourceId, folder);
        _id.Text = suggested;
        _error.Visible = false;
        Visible = true;
        _id.GrabFocus();
        _id.SelectAll();
    }

    public void ShowError(string text)
    {
        _error.Text = text;
        _error.Visible = text != "";
        _id.GrabFocus();
    }

    public void Close() => Visible = false;

    // Окно стоит в сцене после остального экрана, поэтому Esc приходит сюда первым (CLAUDE.md, «Проверено на шаге 12»).
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || !@event.IsActionPressed(InputActions.UiCancel))
            return;
        GetViewport().SetInputAsHandled();
        EmitSignalCancelled();
    }
}
