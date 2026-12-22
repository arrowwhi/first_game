using Game.Shared;
using Godot;

namespace Game.Menu;

/// <summary>
/// Подсказка управления (PLAN.md, шаг 12): действия и их текущие клавиши. Открывается из главного меню и из паузы.
/// Клавиши читаются из <see cref="GameSettings"/> (то есть из InputMap) при каждом открытии, поэтому после
/// переназначения в настройках подсказка показывает новые. Ничего не меняет; о закрытии сообщает сигналом.
/// </summary>
public partial class ControlsHint : Control
{
    /// <summary>Подсказка закрыта. Слушает тот, кто открыл.</summary>
    [Signal] public delegate void ClosedEventHandler();

    [Export] private Godot.Collections.Array<BindingRow> _rows = new();
    [Export] private Button _closeButton = null!;

    /// <summary>Текст клавиши в строке действия; пусто — строки нет. Для проверок скриптом.</summary>
    public string KeyTextOf(StringName action)
    {
        foreach (BindingRow row in _rows)
        {
            if (row.Action == action)
                return row.KeyText;
        }
        return "";
    }

    public override void _Ready()
    {
        Visible = false;
        // Кнопка — дочерний узел и живёт столько же: отписка не нужна.
        _closeButton.Pressed += Close;
    }

    public void Open()
    {
        foreach (BindingRow row in _rows)
            row.ShowBinding(GameSettings.GetBinding(row.Action));
        Visible = true;
        _closeButton.GrabFocus();
    }

    public void Close()
    {
        if (!Visible)
            return;
        Visible = false;
        EmitSignal(SignalName.Closed);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible)
            return;
        if (@event.IsActionPressed(InputActions.Pause) || @event.IsActionPressed(InputActions.UiCancel))
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }
}
