using System;
using System.Collections.Generic;
using System.IO;
using Game.App;
using Game.Core.Items;
using Game.Core.Save;
using Game.Shared;
using Godot;

namespace Game.Menu;

/// <summary>
/// Главное меню (PLAN.md, шаг 10): «Продолжить», «Новая игра», «Выход» и сообщение о файле сохранения.
/// Шаг 12: «Настройки» (<see cref="SettingsScreen"/>) и «Управление» (<see cref="ControlsHint"/>) поверх меню;
/// при первом показе меню читаются настройки игры (<see cref="GameSettings.EnsureLoaded"/>).
/// Корневой скрипт экрана и его презентер (CLAUDE.md, «Интерфейс»): модель — автозагрузка <see cref="Session"/>,
/// вид — кнопки и надписи сцены, переходы — через автозагрузку <see cref="SceneRouter"/>.
/// <para>
/// Профиль к этому моменту уже прочитан: <c>Session</c> загружает файл при запуске игры. «Продолжить» читает файл
/// ещё раз (<see cref="Session.Load"/>), как после перезапуска, и ведёт в лагерь. «Новая игра» при существующем
/// файле сначала спрашивает подтверждение. Сохраняет лагерь при входе, меню на диск не пишет.
/// </para>
/// <para>
/// Шаг 13: после подтверждения «Новая игра» показывает выбор класса (DESIGN.md, 6.6) — по кнопке на каждый класс
/// из правил профиля (<see cref="Session.Classes"/>) и «Назад». Новая игра начинается выбранным классом.
/// </para>
/// <para>Шаг 12: включает фоновую музыку меню через автозагрузку <see cref="Sound"/> (тот же трек звучит в лагере).</para>
/// </summary>
public partial class MainMenu : Control
{
    // Итог загрузки, о котором игрок уже знает: с ним он ушёл из меню («Продолжить» или «Новая игра»).
    // static — одно значение на всю программу, как статическое поле класса в C++: сцена меню создаётся заново
    // при каждом возврате, а это значение переживает её. По нему сообщение о загрузке показывается до первого
    // ухода из меню, а не при каждом возврате из лагеря.
    private static SessionLoadResult? _acknowledgedLoad;

    // Неудачная загрузка, после которой файл остался на месте (отложить его не удалось), и время записи файла
    // в тот момент. Пока файл тот же, «Продолжить» лишь повторила бы ту же ошибку, поэтому она скрыта.
    private static SessionLoadResult? _stuckLoad;
    private static DateTime _stuckFileTime;

    [ExportGroup("Узлы")]
    [Export] private Button _continueButton = null!;
    [Export] private Button _newGameButton = null!;
    [Export] private Button _quitButton = null!;
    [Export] private Label _message = null!;
    [Export] private Control _confirmPanel = null!;
    [Export] private Button _confirmButton = null!;
    [Export] private Button _cancelButton = null!;
    [Export] private Button _settingsButton = null!;
    [Export] private Button _controlsButton = null!;
    /// <summary>Админка данных: кнопка видна только в отладочной сборке (<see cref="SceneRouter.HasDataAdmin"/>).</summary>
    [Export] private Button _adminButton = null!;
    [Export] private SettingsScreen _settings = null!;
    [Export] private ControlsHint _controls = null!;
    /// <summary>Заголовок, сообщение и кнопки меню: скрываются, пока открыт подэкран, чтобы Tab не уводил на них фокус.</summary>
    [Export] private Control _center = null!;
    /// <summary>Выбор класса новой игры: затемнение с панелью.</summary>
    [Export] private Control _classPanel = null!;
    /// <summary>Куда кладутся кнопки классов: по одной на класс из данных, создаются в <c>_Ready</c>.</summary>
    [Export] private Container _classButtons = null!;
    [Export] private Button _classBackButton = null!;

    // Тексты сообщений. Значения записаны в main_menu.tscn; {0} — подстановка string.Format.
    [ExportGroup("Тексты")]
    /// <summary>Файл повреждён и отложен: {0} — куда.</summary>
    [Export] private string _corruptedFormat = "";
    /// <summary>Файл не загрузился, отложить не удалось: {0} — текст ошибки.</summary>
    [Export] private string _notMovedFormat = "";
    /// <summary>Файл сделан более новой версией игры: запись запрещена.</summary>
    [Export] private string _newerVersionText = "";
    /// <summary>Загружено, часть данных отброшена или поправлена: {0} — сколько таких предупреждений.</summary>
    [Export] private string _warningsFormat = "";
    /// <summary>Сохранение до классов героя переведено на классы (шаг 13), ничего не потеряно: {0} — название класса,
    /// который загрузка вывела из надетого оружия или щита (без них — <c>ProfileRulesDef.DefaultClass</c>).</summary>
    [Export] private string _classConvertedText = "";
    /// <summary>Класса из сохранения нет в данных (<c>UnknownClass</c>): {0} — название класса, который загрузка
    /// вывела из надетого, как при переводе старого сохранения.</summary>
    [Export] private string _classUnknownText = "";
    /// <summary>Чужое для класса оружие или щит при загрузке сняты в рюкзак.</summary>
    [Export] private string _foreignMovedText = "";
    /// <summary>Рюкзак после загрузки больше вместимости: предметы целы, класть в рюкзак нельзя.</summary>
    [Export] private string _backpackOverflowText = "";

    private Session _session = null!;
    private SceneRouter _router = null!;

    /// <summary>Текст сообщения о файле сохранения; пусто — сообщения нет. Для проверок скриптом.</summary>
    public string MessageText => _message.Visible ? _message.Text : "";

    /// <summary>Показан ли вопрос «перезаписать сохранение?». Для проверок скриптом.</summary>
    public bool IsConfirmVisible => _confirmPanel.Visible;

    /// <summary>Показан ли выбор класса новой игры. Для проверок скриптом.</summary>
    public bool IsClassChoiceVisible => _classPanel.Visible;

    /// <summary>
    /// Кнопка класса в выборе новой игры; <c>null</c> — такой нет. Имя узла — Id класса. Для проверок скриптом:
    /// <c>EmitSignal(Button.SignalName.Pressed)</c> нажимает её так же, как игрок.
    /// </summary>
    public Button? ClassButton(string classId) => _classButtons.GetNodeOrNull<Button>(classId);

    public override void _Ready()
    {
        // Настройки читаются один раз за запуск: меню — стартовая сцена, обычно это первый вызов.
        GameSettings.EnsureLoaded();

        // Автозагрузки — дети корня дерева, путь к ним абсолютный и не зависит от того, где стоит меню.
        _session = GetNode<Session>(Session.AutoloadPath);
        _router = GetNode<SceneRouter>(SceneRouter.AutoloadPath);
        // Музыка меню и лагеря одна: из лагеря в меню трек не перезапускается. Щелчки кнопок автозагрузка слушает сама.
        GetNodeOrNull<Sound>(Sound.AutoloadPath)?.PlayMusic(SoundIds.MusicMenu);

        // Кнопки — дети меню и живут столько же: отписка не нужна.
        _continueButton.Pressed += OnContinuePressed;
        _newGameButton.Pressed += OnNewGamePressed;
        _quitButton.Pressed += OnQuitPressed;
        _confirmButton.Pressed += OnConfirmPressed;
        _cancelButton.Pressed += OnCancelPressed;
        _settingsButton.Pressed += OnSettingsPressed;
        _controlsButton.Pressed += OnControlsPressed;
        _adminButton.Pressed += OnAdminPressed;
        _adminButton.Visible = SceneRouter.HasDataAdmin;
        // Экраны закрываются сами (Esc, «Назад»): меню снова видно, фокус на кнопке, которой их открыли.
        // Лямбда с захватом кнопки — как [btn]{…} в C++.
        _settings.Closed += () => OnSubscreenClosed(_settingsButton);
        _controls.Closed += () => OnSubscreenClosed(_controlsButton);
        _classBackButton.Pressed += OnClassBackPressed;
        BuildClassButtons();

        _confirmPanel.Visible = false;
        _classPanel.Visible = false;
        Refresh();
    }

    // Рисует меню по состоянию Session: кнопки, сообщение, фокус.
    private void Refresh()
    {
        // Файл есть и эта версия его прочитает. Файл новее этой сборки лежит, но «Продолжить» его не откроет.
        // Файл, который уже не загрузился и с тех пор не менялся, тоже не откроет.
        _continueButton.Visible = _session.HasSave && !_session.IsSaveBlocked && !LastLoadFailedOnSameFile();

        string message = LoadMessage();
        _message.Text = message;
        _message.Visible = message.Length > 0;

        // Кнопка в фокусе нажимается с клавиатуры (Enter, пробел).
        (_continueButton.Visible ? _continueButton : _newGameButton).GrabFocus();
    }

    // Последняя загрузка не удалась, файл не отложен и с тех пор не перезаписан (время записи то же).
    private bool LastLoadFailedOnSameFile()
    {
        SessionLoadResult? load = _session.LastLoad;
        if (load is null || load.IsSuccess || load.FileMissing || load.CorruptCopyPath is not null)
            return false;

        // GlobalizePath переводит user:// в путь системы. Время записи берётся из System.IO: у него точность
        // выше секунды, и сохранение лагеря в ту же секунду тоже считается изменением файла.
        DateTime fileTime = File.GetLastWriteTimeUtc(ProjectSettings.GlobalizePath(_session.SavePath));
        if (!ReferenceEquals(load, _stuckLoad))
        {
            _stuckLoad = load;
            _stuckFileTime = fileTime;
        }

        return fileTime == _stuckFileTime;
    }

    private string LoadMessage()
    {
        // Запрет записи действует, пока игрок не начнёт новую игру: о нём говорим всегда.
        if (_session.IsSaveBlocked)
            return _newerVersionText;

        SessionLoadResult? load = _session.LastLoad;
        // ReferenceEquals — сравнение ссылок, как сравнение указателей в C++.
        if (load is null || ReferenceEquals(load, _acknowledgedLoad) || load.FileMissing)
            return "";

        if (load.IsSuccess)
            return WarningsMessage(load);

        // Файл новее этой сборки без запрета записи не бывает (запрет снимает только новая игра): молчим.
        if (load.Error == SaveError.UnsupportedVersion)
            return "";

        return load.CorruptCopyPath is { } copy
            ? string.Format(_corruptedFormat, copy)
            : string.Format(_notMovedFormat, load.ErrorMessage);
    }

    // Предупреждения загрузки по смыслу: перевод на классы, нераспознанный класс и переполненный рюкзак ничего
    // не теряют и говорятся своими словами; «пропущено» — только про остальные предупреждения, где данные отброшены
    // или поправлены.
    private string WarningsMessage(SessionLoadResult load)
    {
        bool classConverted = false, classUnknown = false, foreignMoved = false, overflow = false;
        int other = 0;
        foreach (SaveWarning warning in load.Warnings)
        {
            switch (warning.Kind)
            {
                case SaveWarningKind.ClassMissing: classConverted = true; break;
                case SaveWarningKind.UnknownClass: classUnknown = true; break;
                case SaveWarningKind.ForeignItemUnequipped: foreignMoved = true; break;
                case SaveWarningKind.BackpackOverflow: overflow = true; break;
                default: other++; break;
            }
        }

        var parts = new List<string>();
        if (classConverted || classUnknown)
        {
            // Класс профиля после загрузки и есть класс, который загрузка вывела из надетого: название — из данных.
            HeroClass heroClass = _session.Profile.Class;
            string title = _session.FindClass(heroClass)?.Title ?? heroClass.ToString();
            parts.Add(string.Format(classConverted ? _classConvertedText : _classUnknownText, title));
        }
        if (foreignMoved)
            parts.Add(_foreignMovedText);
        if (overflow)
            parts.Add(_backpackOverflowText);
        if (other > 0)
            parts.Add(string.Format(_warningsFormat, other));
        return string.Join(" ", parts);
    }

    private void OnContinuePressed()
    {
        // Переход уже запрошен (двойное нажатие): второй раз файл не читаем.
        if (_router.IsChanging)
            return;

        // Профиль читается из файла заново, как после перезапуска игры: в памяти могло остаться то,
        // что не сохранено. Не загрузился — Session уже отложил файл и начал новый профиль, меню это покажет.
        SessionLoadResult result = _session.Load();
        if (!result.IsSuccess)
        {
            Refresh();
            return;
        }

        _acknowledgedLoad = result;
        _router.GoToCamp();
    }

    // Пока открыт подэкран, кнопки меню скрыты: Tab ходит только по подэкрану, а Enter не нажмёт кнопку под ним.
    private void OnSettingsPressed()
    {
        _center.Visible = false;
        _settings.Open();
    }

    private void OnControlsPressed()
    {
        _center.Visible = false;
        _controls.Open();
    }

    private void OnAdminPressed()
    {
        if (_router.IsChanging)
            return;
        _router.GoToDataAdmin();
    }

    private void OnSubscreenClosed(Button opener)
    {
        _center.Visible = true;
        opener.GrabFocus();
    }

    private void OnNewGamePressed()
    {
        if (_router.IsChanging)
            return;

        // Есть файл (в том числе новой версии) — новая игра его заменит: сначала спросить.
        if (_session.HasSave)
        {
            _confirmPanel.Visible = true;
            _cancelButton.GrabFocus();
            return;
        }

        ShowClassChoice();
    }

    private void OnConfirmPressed()
    {
        _confirmPanel.Visible = false;
        ShowClassChoice();
    }

    // Кнопки классов в порядке данных; подпись — имя класса из ресурса, а не строка в коде.
    private void BuildClassButtons()
    {
        foreach (HeroClassDef def in _session.Classes)
        {
            if (def == null)
                continue;
            var button = new Button
            {
                Name = def.Id,
                Text = def.Title,
                CustomMinimumSize = new Vector2(0, 52),
            };
            button.AddThemeFontSizeOverride("font_size", 22);
            HeroClass heroClass = def.Class;
            // Кнопка — ребёнок меню и живёт столько же: отписка не нужна.
            button.Pressed += () => StartNewGame(heroClass);
            _classButtons.AddChild(button);
        }
    }

    private void ShowClassChoice()
    {
        _classPanel.Visible = true;
        if (_classButtons.GetChildCount() > 0)
            _classButtons.GetChild<Button>(0).GrabFocus();
        else
            _classBackButton.GrabFocus();
    }

    private void OnClassBackPressed()
    {
        _classPanel.Visible = false;
        Refresh();
    }

    private void OnCancelPressed()
    {
        _confirmPanel.Visible = false;
        Refresh();
    }

    private void StartNewGame(HeroClass heroClass)
    {
        if (_router.IsChanging)
            return;

        // Новый профиль в памяти; файл перепишет лагерь, сохраняя при входе.
        // Файл новой версии Session при этом откладывает рядом и снимает запрет записи.
        _classPanel.Visible = false;
        _session.NewGame(heroClass);
        _acknowledgedLoad = _session.LastLoad;
        _router.GoToCamp();
    }

    private void OnQuitPressed() => GetTree().Quit();
}
