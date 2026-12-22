using Game.Shared;
using Godot;

namespace Game.Menu;

/// <summary>
/// Строка «действие — клавиша» (виджет, CLAUDE.md, «Интерфейс»). В экране настроек клавиша — кнопка: щелчок по ней
/// сообщает сигналом <see cref="ChangeClickedEventHandler">ChangeClicked</see>, что игрок хочет её сменить.
/// В подсказке управления (<see cref="Editable"/> = false) клавиша — просто надпись.
/// Привязку строке передаёт экран (<see cref="ShowBinding"/>); сама строка InputMap не читает и не меняет.
/// Подпись клавиши — по общим правилам <see cref="InputHints.Describe"/> (те же, что у подсказки в бою).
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
        string text = InputHints.Describe(binding);
        _keyButton.Text = text;
        _keyLabel.Text = text;
    }

    /// <summary>Показывает, что строка ждёт новую клавишу.</summary>
    public void ShowWaiting() => _keyButton.Text = _waitingText;

    private void OnKeyPressed() => EmitSignal(SignalName.ChangeClicked, Action);
}
