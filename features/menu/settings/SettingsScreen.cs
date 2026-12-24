using System;
using Game.Shared;
using Godot;

namespace Game.Menu;

/// <summary>
/// Экран настроек (PLAN.md, шаг 12) и его презентер (CLAUDE.md, «Интерфейс»). Модель — <see cref="GameSettings"/>,
/// вид — ползунки громкости, режим и размер окна, вертикальная синхронизация, галочки раздела «Игра» (отклик на
/// попадание, полоски здоровья врагов, подсказки управления), строки клавиш (<see cref="BindingRow"/>).
/// Открывается поверх главного меню, меню паузы и лагеря.
/// <para>
/// Изменение применяется сразу (громкость слышна, окно меняется, клавиша действует), а в файл всё пишется одним
/// разом при закрытии экрана («Назад» или Esc), если игрок что-то менял. Отмены изменений нет.
/// </para>
/// <para>
/// Смена клавиши: щелчок по клавише строки — экран ждёт следующую клавишу или кнопку мыши и забирает её в
/// <c>_Input</c>, раньше интерфейса и игры. Esc отменяет ожидание. Клавиша другого действия, отладочной панели или
/// кнопок интерфейса (Enter, пробел, Tab) не принимается: экран пишет, кому она назначена, и ждёт дальше.
/// Экран, вынутый из дерева открытым, тоже записывает изменения (<c>_ExitTree</c>).
/// </para>
/// </summary>
public partial class SettingsScreen : Control
{
    /// <summary>Экран закрыт (настройки уже записаны, если менялись). Слушает тот, кто открыл.</summary>
    [Signal] public delegate void ClosedEventHandler();

    /// <summary>
    /// Игрок изменил то, что экран сам применить не может: галочку раздела «Игра» (цифры урона, вспышки, тряска,
    /// полоски здоровья врагов, подсказки управления) или клавишу действия (её показывают подсказки управления). Значения уже в
    /// <see cref="GameSettings"/> и <see cref="InputMap"/>; применить их к HUD, камере и лагерю могут только корни
    /// захода и лагеря, поэтому экран о них сообщает.
    /// </summary>
    [Signal] public delegate void GameplaySettingsChangedEventHandler();

    [ExportGroup("Узлы")]
    [Export] private HSlider _masterSlider = null!;
    [Export] private HSlider _musicSlider = null!;
    [Export] private HSlider _sfxSlider = null!;
    [Export] private Label _masterValue = null!;
    [Export] private Label _musicValue = null!;
    [Export] private Label _sfxValue = null!;
    [Export] private OptionButton _windowMode = null!;
    [Export] private OptionButton _windowSize = null!;
    [Export] private CheckBox _vsync = null!;
    [Export] private CheckBox _damageNumbers = null!;
    [Export] private CheckBox _hitEffects = null!;
    [Export] private CheckBox _enemyHealthBars = null!;
    [Export] private CheckBox _cameraShake = null!;
    [Export] private CheckBox _controlHints = null!;
    [Export] private Godot.Collections.Array<BindingRow> _rows = new();
    [Export] private Button _resetBindingsButton = null!;
    [Export] private Button _backButton = null!;
    [Export] private Label _message = null!;

    // Тексты записаны в settings_screen.tscn; {0}, {1} — подстановки string.Format.
    [ExportGroup("Тексты")]
    /// <summary>Громкость в процентах: {0} — число.</summary>
    [Export] private string _percentFormat = "";
    /// <summary>Размер окна: {0} — ширина, {1} — высота.</summary>
    [Export] private string _sizeFormat = "";
    /// <summary>Подсказка, пока экран ждёт клавишу: {0} — действие.</summary>
    [Export] private string _waitingFormat = "";
    /// <summary>Клавиша занята: {0} — клавиша, {1} — действие, которому она назначена.</summary>
    [Export] private string _conflictFormat = "";
    /// <summary>Название отладочной панели для сообщения о занятой клавише.</summary>
    [Export] private string _debugActionTitle = "";
    /// <summary>Название встроенного ui_accept (нажать кнопку в фокусе) для сообщения о занятой клавише.</summary>
    [Export] private string _uiAcceptTitle = "";
    /// <summary>Название встроенных ui_focus_next и ui_focus_prev (переход по кнопкам) для того же сообщения.</summary>
    [Export] private string _uiFocusTitle = "";
    [Export] private string _resetDoneText = "";
    /// <summary>Настройки не записались: {0} — текст ошибки.</summary>
    [Export] private string _saveFailedFormat = "";

    // Индексы пунктов режима окна: порядок задан в settings_screen.tscn.
    private const int WindowedItem = 0;
    private const int FullscreenItem = 1;

    // Действие, для которого ждём клавишу; null — не ждём.
    private StringName? _waitingAction;

    /// <summary>Игрок менял что-то с открытия экрана: при закрытии настройки записываются.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Экран ждёт новую клавишу. Для проверок скриптом.</summary>
    public bool IsWaiting => _waitingAction is not null;

    /// <summary>Сообщение под настройками; пусто — его нет. Для проверок скриптом.</summary>
    public string MessageText => _message.Text;

    /// <summary>Текст клавиши в строке действия; пусто — строки нет. Для проверок скриптом.</summary>
    public string KeyTextOf(StringName action) => FindRow(action)?.KeyText ?? "";

    /// <summary>Строка действия; для проверок скриптом (щелчок по её кнопке).</summary>
    public BindingRow? GetRow(StringName action) => FindRow(action);

    public override void _Ready()
    {
        Visible = false;

        _windowSize.Clear();
        foreach (Vector2I size in GameSettings.WindowSizes)
            _windowSize.AddItem(string.Format(_sizeFormat, size.X, size.Y));

        // Виджеты — дети экрана и живут столько же: отписка не нужна.
        // Лямбда с захватом bus — как [bus](double v){…} в C++: один обработчик на три ползунка.
        _masterSlider.ValueChanged += v => OnVolumeChanged(GameSettings.MasterBus, v, _masterValue);
        _musicSlider.ValueChanged += v => OnVolumeChanged(GameSettings.MusicBus, v, _musicValue);
        _sfxSlider.ValueChanged += v => OnVolumeChanged(GameSettings.SfxBus, v, _sfxValue);
        _windowMode.ItemSelected += OnWindowModeSelected;
        _windowSize.ItemSelected += OnWindowSizeSelected;
        _vsync.Toggled += OnVSyncToggled;
        _damageNumbers.Toggled += on => OnGameplayToggled(GameSettings.SetDamageNumbers, on);
        _hitEffects.Toggled += on => OnGameplayToggled(GameSettings.SetHitEffects, on);
        _enemyHealthBars.Toggled += on => OnGameplayToggled(GameSettings.SetEnemyHealthBars, on);
        _cameraShake.Toggled += on => OnGameplayToggled(GameSettings.SetCameraShake, on);
        _controlHints.Toggled += on => OnGameplayToggled(GameSettings.SetControlHints, on);
        foreach (BindingRow row in _rows)
            row.ChangeClicked += OnChangeClicked;
        _resetBindingsButton.Pressed += OnResetBindingsPressed;
        _backButton.Pressed += Close;
    }

    /// <summary>Показывает экран с текущими настройками.</summary>
    public void Open()
    {
        IsDirty = false;
        _waitingAction = null;
        ShowMessage("");
        Refresh();
        Visible = true;
        _masterSlider.GrabFocus();
    }

    /// <summary>Закрывает экран; если игрок что-то менял, пишет настройки в файл.</summary>
    public void Close()
    {
        if (!Visible)
            return;
        CancelWaiting();
        if (IsDirty && !GameSettings.Save())
            GD.PushWarning(string.Format(_saveFailedFormat, GameSettings.LastSaveError));
        IsDirty = false;
        Visible = false;
        EmitSignal(SignalName.Closed);
    }

    // _Input, а не _UnhandledInput: клавишу ждём раньше интерфейса, иначе Enter, пробел и стрелки забрала бы
    // кнопка в фокусе, а щелчок мыши нажал бы кнопку под курсором. Пока не ждём, ввод не трогаем.
    public override void _Input(InputEvent @event)
    {
        if (_waitingAction is not { } action || !Visible)
            return;

        // Движение мыши и отпускания пропускаем, не забирая: они не привязки.
        if (@event is not (InputEventKey or InputEventMouseButton))
            return;
        GetViewport().SetInputAsHandled();

        if (@event is InputEventKey { Pressed: true, Echo: false } key
            && (key.PhysicalKeycode == Key.Escape || key.Keycode == Key.Escape))
        {
            CancelWaiting();
            ShowMessage("");
            return;
        }

        InputEvent? binding = GameSettings.CreateBinding(@event);
        if (binding == null)
            return;

        if (GameSettings.FindConflict(action, binding) is { } other)
        {
            string owner = OwnerTitle(other);
            ShowMessage(string.Format(_conflictFormat, InputHints.Describe(binding), owner));
            return;
        }

        if (GameSettings.GetBinding(action) is not { } current || !GameSettings.SameInput(current, binding))
        {
            GameSettings.SetBinding(action, binding);
            IsDirty = true;
            EmitSignal(SignalName.GameplaySettingsChanged);
        }
        _waitingAction = null;
        ShowMessage("");
        RefreshRows();
        FindRow(action)?.KeyButton.GrabFocus();
    }

    // Экран вынимают из дерева открытым (закрыли окно игры, сменилась сцена): изменения не должны пропасть.
    public override void _ExitTree()
    {
        if (IsDirty && !GameSettings.Save())
            GD.PushWarning(string.Format(_saveFailedFormat, GameSettings.LastSaveError));
        IsDirty = false;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || IsWaiting)
            return;
        if (@event.IsActionPressed(InputActions.Pause) || @event.IsActionPressed(InputActions.UiCancel))
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    private void Refresh()
    {
        // SetValueNoSignal — без ValueChanged: чтение модели не должно считаться изменением.
        SetSlider(_masterSlider, _masterValue, GameSettings.MasterVolume);
        SetSlider(_musicSlider, _musicValue, GameSettings.MusicVolume);
        SetSlider(_sfxSlider, _sfxValue, GameSettings.SfxVolume);

        _windowMode.Select(GameSettings.Fullscreen ? FullscreenItem : WindowedItem);
        _windowSize.Select(Array.IndexOf(GameSettings.WindowSizes, GameSettings.WindowSize));
        _windowSize.Disabled = GameSettings.Fullscreen;
        _vsync.SetPressedNoSignal(GameSettings.VSync);
        _damageNumbers.SetPressedNoSignal(GameSettings.DamageNumbers);
        _hitEffects.SetPressedNoSignal(GameSettings.HitEffects);
        _enemyHealthBars.SetPressedNoSignal(GameSettings.EnemyHealthBars);
        _cameraShake.SetPressedNoSignal(GameSettings.CameraShake);
        _controlHints.SetPressedNoSignal(GameSettings.ControlHints);

        RefreshRows();
    }

    private void RefreshRows()
    {
        foreach (BindingRow row in _rows)
            row.ShowBinding(GameSettings.GetBinding(row.Action));
    }

    private void SetSlider(HSlider slider, Label value, float linear)
    {
        slider.SetValueNoSignal(Mathf.Round(linear * 100f));
        value.Text = string.Format(_percentFormat, Mathf.RoundToInt(linear * 100f));
    }

    private void OnVolumeChanged(StringName bus, double percent, Label value)
    {
        GameSettings.SetVolume(bus, (float)(percent / 100.0));
        value.Text = string.Format(_percentFormat, Mathf.RoundToInt((float)percent));
        IsDirty = true;
    }

    private void OnWindowModeSelected(long index)
    {
        GameSettings.SetFullscreen(index == FullscreenItem);
        _windowSize.Disabled = GameSettings.Fullscreen;
        IsDirty = true;
    }

    private void OnWindowSizeSelected(long index)
    {
        if (index < 0 || index >= GameSettings.WindowSizes.Length)
            return;
        GameSettings.SetWindowSize(GameSettings.WindowSizes[index]);
        IsDirty = true;
    }

    private void OnVSyncToggled(bool enabled)
    {
        GameSettings.SetVSync(enabled);
        IsDirty = true;
    }

    // Action<bool> — ссылка на метод, как std::function<void(bool)> в C++: один обработчик на пять галочек.
    private void OnGameplayToggled(Action<bool> set, bool enabled)
    {
        set(enabled);
        IsDirty = true;
        EmitSignal(SignalName.GameplaySettingsChanged);
    }

    private void OnChangeClicked(StringName action)
    {
        CancelWaiting();
        _waitingAction = action;
        BindingRow? row = FindRow(action);
        row?.ShowWaiting();
        ShowMessage(string.Format(_waitingFormat, row?.Title ?? action));
    }

    private void OnResetBindingsPressed()
    {
        CancelWaiting();
        GameSettings.ResetBindings();
        IsDirty = true;
        RefreshRows();
        EmitSignal(SignalName.GameplaySettingsChanged);
        ShowMessage(_resetDoneText);
    }

    private void CancelWaiting()
    {
        if (_waitingAction is null)
            return;
        _waitingAction = null;
        RefreshRows();
    }

    // Кому принадлежит занятая клавиша — для сообщения игроку.
    private string OwnerTitle(StringName other)
    {
        if (other == InputActions.ToggleDebugPanel)
            return _debugActionTitle;
        if (other == InputActions.UiAccept)
            return _uiAcceptTitle;
        if (other == InputActions.UiFocusNext || other == InputActions.UiFocusPrev)
            return _uiFocusTitle;
        return FindRow(other)?.Title ?? other;
    }

    private BindingRow? FindRow(StringName action)
    {
        foreach (BindingRow row in _rows)
        {
            if (row.Action == action)
                return row;
        }
        return null;
    }

    // Строка сообщения всегда на месте (пустая — без текста), чтобы экран не прыгал при появлении текста.
    private void ShowMessage(string text) => _message.Text = text;
}
