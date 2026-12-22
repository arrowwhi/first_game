using Godot;

namespace Game.Menu;

/// <summary>
/// Строка «действие — клавиша» (виджет, CLAUDE.md, «Интерфейс»). В экране настроек клавиша — кнопка: щелчок по ней
/// сообщает сигналом <see cref="ChangeClickedEventHandler">ChangeClicked</see>, что игрок хочет её сменить.
/// В подсказке управления (<see cref="Editable"/> = false) клавиша — просто надпись.
/// Привязку строке передаёт экран (<see cref="ShowBinding"/>); сама строка InputMap не читает и не меняет.
/// </summary>
public partial class BindingRow : HBoxContainer
{
    /// <summary>Игрок нажал на клавишу строки: хочет назначить действию другую.</summary>
    [Signal] public delegate void ChangeClickedEventHandler(StringName action);

    /// <summary>Действие из <c>InputActions</c>, которое показывает строка.</summary>
    [Export] public StringName Action { get; set; } = "";

    /// <summary>Название действия для игрока.</summary>
    [Export] public string Title { get; set; } = "";

    /// <summary>Клавиша — кнопка (настройки) или надпись (подсказка управления).</summary>
    [Export] public bool Editable { get; set; } = true;

    [ExportGroup("Узлы")]
    [Export] private Label _titleLabel = null!;
    [Export] private Button _keyButton = null!;
    [Export] private Label _keyLabel = null!;

    // Тексты записаны в binding_row.tscn.
    [ExportGroup("Тексты")]
    [Export] private string _waitingText = "";
    [Export] private string _unboundText = "";
    [Export] private string _mouseLeftText = "";
    [Export] private string _mouseRightText = "";
    [Export] private string _mouseMiddleText = "";
    /// <summary>Другая кнопка мыши: {0} — номер.</summary>
    [Export] private string _mouseOtherFormat = "";

    /// <summary>Текст клавиши сейчас. Для проверок скриптом.</summary>
    public string KeyText => Editable ? _keyButton.Text : _keyLabel.Text;

    /// <summary>Кнопка смены клавиши: экран ставит на неё фокус. Для проверок скриптом.</summary>
    public Button KeyButton => _keyButton;

    public override void _Ready()
    {
        _titleLabel.Text = Title;
        _keyButton.Visible = Editable;
        _keyLabel.Visible = !Editable;
        // Кнопка — дочерний узел строки и живёт столько же: отписка не нужна.
        _keyButton.Pressed += OnKeyPressed;
    }

    /// <summary>Показывает привязку; <c>null</c> — действию ничего не назначено.</summary>
    public void ShowBinding(InputEvent? binding)
    {
        string text = Describe(binding);
        _keyButton.Text = text;
        _keyLabel.Text = text;
    }

    /// <summary>Показывает, что строка ждёт новую клавишу.</summary>
    public void ShowWaiting() => _keyButton.Text = _waitingText;

    /// <summary>Название клавиши или кнопки мыши для игрока.</summary>
    public string Describe(InputEvent? binding)
    {
        switch (binding)
        {
            case InputEventKey key:
                // Клавиша по физическому положению называется по латинской раскладке (W, A, S, D), как на
                // большинстве клавиатур; OS.GetKeycodeString даёт имя движка: «Escape», «Space», «Shift».
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                return OS.GetKeycodeString(code);
            case InputEventMouseButton mouse:
                return mouse.ButtonIndex switch
                {
                    MouseButton.Left => _mouseLeftText,
                    MouseButton.Right => _mouseRightText,
                    MouseButton.Middle => _mouseMiddleText,
                    _ => string.Format(_mouseOtherFormat, (int)mouse.ButtonIndex),
                };
            default:
                return _unboundText;
        }
    }

    private void OnKeyPressed() => EmitSignal(SignalName.ChangeClicked, Action);
}
