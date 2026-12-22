using System;
using Game.Shared;
using Godot;

namespace Game.Menu;

/// <summary>
/// Меню паузы захода (PLAN.md, шаг 12) и его презентер: «Продолжить», «Настройки», «Управление», «В лагерь»,
/// «В главное меню». Открывается действием <c>pause</c> (Esc) и ставит дерево на паузу (<c>GetTree().Paused</c>):
/// герой, враги, снаряды, призыв, таймеры способностей и усилений стоят. Само меню работает и на паузе
/// (<c>process_mode = Always</c> в сцене), как HUD и отладочная панель.
/// <para>
/// Можно ли открыть паузу сейчас, решает корень захода (<c>Main</c>) через <see cref="Setup"/>: не на панели исхода
/// и не во время смены сцены. Уход из захода меню не делает само: просит сигналами
/// <see cref="CampRequestedEventHandler">CampRequested</see> и <see cref="MainMenuRequestedEventHandler">MainMenuRequested</see>.
/// Паузу снимают «Продолжить», повторное нажатие паузы или Esc и выход меню из дерева (уход со сцены захода).
/// </para>
/// <para>
/// Фокус клавиатуры, который был до паузы (карточка выбора способности, кнопка «Дальше»), возвращается при закрытии:
/// выбор способности продолжается, как был.
/// </para>
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    /// <summary>Игрок выбрал «В лагерь». Слушает корень захода.</summary>
    [Signal] public delegate void CampRequestedEventHandler();

    /// <summary>Игрок подтвердил выход в главное меню. Слушает корень захода.</summary>
    [Signal] public delegate void MainMenuRequestedEventHandler();

    /// <summary>
    /// В настройках из паузы переключили галочку отклика на попадание. Пробрасывает сигнал экрана настроек наверх:
    /// значения в <see cref="GameSettings"/>, применяет их корень захода (HUD и камера — его узлы).
    /// </summary>
    [Signal] public delegate void GameplaySettingsChangedEventHandler();

    [ExportGroup("Узлы")]
    [Export] private Control _root = null!;
    [Export] private Control _menuPanel = null!;
    [Export] private Button _resumeButton = null!;
    [Export] private Button _settingsButton = null!;
    [Export] private Button _controlsButton = null!;
    [Export] private Button _campButton = null!;
    [Export] private Button _mainMenuButton = null!;
    [Export] private Control _confirmPanel = null!;
    [Export] private Label _confirmText = null!;
    [Export] private Button _confirmButton = null!;
    [Export] private Button _cancelButton = null!;
    [Export] private SettingsScreen _settings = null!;
    [Export] private ControlsHint _controls = null!;

    // Тексты записаны в pause_menu.tscn.
    [ExportGroup("Тексты")]
    /// <summary>Вопрос перед выходом в меню, когда заход начат из лагеря: добыча не сохранится.</summary>
    [Export] private string _confirmFromCampText = "";
    /// <summary>Вопрос перед выходом в меню при прямом запуске захода.</summary>
    [Export] private string _confirmDirectText = "";

    private Func<bool>? _canOpen;

    // Фокус до паузы: вернуть его при закрытии.
    private Control? _focusBeforePause;

    // Пауза дерева поставлена этим меню: снимать её на выходе из дерева.
    private bool _pausedTree;

    // Уход из захода уже запрошен: кнопки больше ничего не делают.
    private bool _leaving;

    /// <summary>Меню открыто (и дерево на паузе).</summary>
    public bool IsOpen => _root.Visible;

    /// <summary>Видна ли кнопка «В лагерь». Для проверок скриптом.</summary>
    public bool IsCampAvailable => _campButton.Visible;

    /// <summary>Открыт ли вопрос «выйти в главное меню?». Для проверок скриптом.</summary>
    public bool IsConfirmVisible => _confirmPanel.Visible;

    /// <summary>
    /// Подключает меню к заходу. <paramref name="canOpen"/> — можно ли открыть паузу сейчас (зовётся при каждом
    /// нажатии); <paramref name="campAvailable"/> — показывать ли «В лагерь» (заход начат из лагеря).
    /// </summary>
    // Func<bool> — как std::function<bool()> в C++. Метод с таким параметром Godot для GDScript не регистрирует:
    // зовёт его только Main из C#.
    public void Setup(Func<bool> canOpen, bool campAvailable)
    {
        _canOpen = canOpen;
        _campButton.Visible = campAvailable;
        _confirmText.Text = campAvailable ? _confirmFromCampText : _confirmDirectText;
    }

    public override void _Ready()
    {
        _root.Visible = false;
        _confirmPanel.Visible = false;
        _campButton.Visible = false;
        _confirmText.Text = _confirmDirectText;

        // Кнопки и вложенные экраны — дети меню и живут столько же: отписка не нужна.
        _resumeButton.Pressed += () => Close();
        _settingsButton.Pressed += OnSettingsPressed;
        _controlsButton.Pressed += OnControlsPressed;
        _campButton.Pressed += OnCampPressed;
        _mainMenuButton.Pressed += OnMainMenuPressed;
        _confirmButton.Pressed += OnConfirmPressed;
        _cancelButton.Pressed += CloseConfirm;
        _settings.Closed += () => OnSubscreenClosed(_settingsButton);
        _settings.GameplaySettingsChanged += () => EmitSignal(SignalName.GameplaySettingsChanged);
        _controls.Closed += () => OnSubscreenClosed(_controlsButton);
    }

    public override void _ExitTree()
    {
        // Сцену захода убирают (лагерь, меню, перезапуск, закрытие игры): следующий экран не должен начаться на паузе.
        if (_pausedTree)
        {
            GetTree().Paused = false;
            _pausedTree = false;
        }
    }

    /// <summary>Открывает меню и ставит дерево на паузу. <c>false</c> — уже открыто или сейчас нельзя.</summary>
    public bool Open()
    {
        if (IsOpen || _leaving || (_canOpen != null && !_canOpen()))
            return false;

        _focusBeforePause = GetViewport().GuiGetFocusOwner();
        GetTree().Paused = true;
        _pausedTree = true;
        _root.Visible = true;
        _menuPanel.Visible = true;
        _confirmPanel.Visible = false;
        _resumeButton.GrabFocus();
        return true;
    }

    /// <summary>Закрывает меню (и открытые из него экраны) и снимает паузу. <c>false</c> — меню не было открыто.</summary>
    public bool Close()
    {
        if (!IsOpen || _leaving)
            return false;

        // Сначала скрыть меню: тогда сигналы Closed подэкранов (OnSubscreenClosed) панель меню не показывают.
        _root.Visible = false;
        // Экран настроек закрывается своим методом: он запишет изменения.
        _settings.Close();
        _controls.Close();
        _confirmPanel.Visible = false;
        GetTree().Paused = false;
        _pausedTree = false;

        // Прежний фокус — если его узел жив и виден (карточки выбора способности могли не меняться, а могли и уйти).
        if (_focusBeforePause != null && IsInstanceValid(_focusBeforePause) && _focusBeforePause.IsVisibleInTree())
            _focusBeforePause.GrabFocus();
        else
            GetViewport().GuiReleaseFocus();
        _focusBeforePause = null;
        return true;
    }

    // Экраны настроек и подсказки — дети меню: Esc они получают раньше (дети стоят в дереве позже родителя)
    // и закрываются сами. Сюда Esc доходит, только когда открыто само меню или вопрос о выходе.
    public override void _UnhandledInput(InputEvent @event)
    {
        bool pause = @event.IsActionPressed(InputActions.Pause);
        if (!IsOpen)
        {
            if (pause && Open())
                GetViewport().SetInputAsHandled();
            return;
        }

        if (!pause && !@event.IsActionPressed(InputActions.UiCancel))
            return;
        GetViewport().SetInputAsHandled();
        if (_confirmPanel.Visible)
            CloseConfirm();
        else
            Close();
    }

    private void OnSettingsPressed()
    {
        _menuPanel.Visible = false;
        _settings.Open();
    }

    private void OnControlsPressed()
    {
        _menuPanel.Visible = false;
        _controls.Open();
    }

    // Фокус возвращается на кнопку, которой экран открыли.
    private void OnSubscreenClosed(Button opener)
    {
        // Close меню сам закрывает подэкраны: тогда панель меню уже не нужна.
        if (!IsOpen)
            return;
        _menuPanel.Visible = true;
        opener.GrabFocus();
    }

    private void OnCampPressed()
    {
        if (_leaving)
            return;
        _leaving = true;
        // Пауза остаётся до ухода со сцены: снимет её _ExitTree. Добычу перенесёт корень захода.
        EmitSignal(SignalName.CampRequested);
    }

    private void OnMainMenuPressed()
    {
        _confirmPanel.Visible = true;
        _menuPanel.Visible = false;
        _cancelButton.GrabFocus();
    }

    private void CloseConfirm()
    {
        _confirmPanel.Visible = false;
        _menuPanel.Visible = true;
        _mainMenuButton.GrabFocus();
    }

    private void OnConfirmPressed()
    {
        if (_leaving)
            return;
        _leaving = true;
        EmitSignal(SignalName.MainMenuRequested);
    }
}
