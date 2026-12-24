using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Abilities;
using Game.Core.Items;
using Game.Enemies;
using Game.Hud;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Админка данных: просмотр и правка предметов, способностей и врагов прямо в файлах <c>.tres</c>. Открывается
/// из главного меню кнопкой «Админка», которая есть только в отладочной сборке (<c>OS.IsDebugBuild()</c>);
/// сцену грузит и показывает автозагрузка <c>SceneRouter</c>, путь к сцене знает только она. Назад в меню —
/// «Назад» или Esc: экран шлёт <see cref="MenuRequested"/>, роутер переходит.
/// <para>
/// Презентер по MVP (CLAUDE.md, «Интерфейс»): модель — <see cref="AdminData"/> (копии файлов данных, запись,
/// копии ресурсов), вид — сцена и виджеты <c>widgets/</c> (список, карточка, превью, окно копии). Виджеты только
/// показывают и сообщают сигналами; модель меняет этот скрипт и по её событию <see cref="AdminData.Changed"/>
/// обновляет список, заголовок и превью.
/// </para>
/// </summary>
public partial class DataAdminScreen : Control
{
    /// <summary>Игрок уходит из админки: «Назад» или Esc. Переход в меню делает роутер.</summary>
    [Signal] public delegate void MenuRequestedEventHandler();

    [ExportGroup("Узлы")]
    [Export] private TabContainer _tabs = null!;
    [Export] private AdminList _itemsList = null!;
    [Export] private AdminList _abilitiesList = null!;
    [Export] private AdminList _enemiesList = null!;
    [Export] private AdminCard _card = null!;
    [Export] private Label _entryTitle = null!;
    [Export] private Label _entryInfo = null!;
    [Export] private Label _notes = null!;
    [Export] private Label _status = null!;
    [Export] private Label _writeHint = null!;
    /// <summary>Когда записанное подействует в игре: видна с первой записи до выхода из админки.</summary>
    [Export] private Label _applyNotice = null!;
    [Export] private Button _saveButton = null!;
    [Export] private Button _revertButton = null!;
    [Export] private Button _copyButton = null!;
    [Export] private Button _backButton = null!;
    [Export] private Label _previewTitle = null!;
    [Export] private AdminItemPreview _itemPreview = null!;
    [Export] private AbilityCard _abilityCard = null!;
    [Export] private AdminEnemyPreview _enemyPreview = null!;
    [Export] private AdminCopyDialog _copyDialog = null!;

    [ExportGroup("Тексты")]
    [Export] private string[] _tabTitles = [];
    [Export] private string _saveFormat = "";
    [Export] private string _dirtyMark = "";
    [Export] private string _leaveWarning = "";
    [Export] private string _savedText = "";
    [Export] private string _restartNotice = "";
    [Export] private string _nextRunNotice = "";
    [Export] private string _checkingText = "";

    private static readonly Color ErrorColor = new(1f, 0.5f, 0.45f);
    private static readonly Color OkColor = new(0.6f, 0.9f, 0.6f);

    private readonly AdminData _data = new();
    private readonly Dictionary<AdminTab, AdminEntry?> _selected = new();
    private List<AdminField> _fields = new();
    // Ресурс, чьи строки сейчас в карточке: правка из карточки идёт к нему, даже если вкладка уже сменилась.
    private AdminEntry? _cardEntry;
    private bool _leaveArmed;
    // Идёт «Проверка данных…»: повторное нажатие до конца работы ничего не делает.
    private bool _busy;
    // Что уже записано за этот вход в админку: ресурсы, которые игра подхватит только после перезапуска
    // (предметы, карта добычи), и те, что действуют со следующего захода (враги, способности).
    private bool _restartPending;
    private bool _nextRunPending;

    private AdminTab CurrentTab => (AdminTab)_tabs.CurrentTab;

    private AdminEntry? Selected => _selected.GetValueOrDefault(CurrentTab);

    // ---------- Для проверок скриптом ----------

    /// <summary>Модель запрещает запись (запуск не из проекта).</summary>
    public bool CanWrite => _data.CanWrite;

    /// <summary>Id ресурсов вкладки по порядку списка.</summary>
    public string[] EntryIds(int tab) => _data.EntriesOf((AdminTab)tab).Select(e => e.Id).ToArray();

    /// <summary>Пометки ресурса через «\n»; пусто — пометок нет.</summary>
    public string NotesOf(int tab, string id) => string.Join("\n", _data.Find((AdminTab)tab, id)?.Notes ?? []);

    /// <summary>Отмечен ли ресурс изменённым.</summary>
    public bool IsDirty(int tab, string id) => _data.Find((AdminTab)tab, id)?.Dirty ?? false;

    /// <summary>Копия ресурса в админке (только читать).</summary>
    public Resource? ResourceOf(int tab, string id) => _data.Find((AdminTab)tab, id)?.Resource;

    /// <summary>Id выбранного ресурса текущей вкладки; пусто — не выбран.</summary>
    public string SelectedId => Selected?.Id ?? "";

    /// <summary>Строки карточки: имя свойства, подпись, вид числом и можно ли править (через «|»).</summary>
    public string[] FieldDescriptions() =>
        _fields.Select(f => $"{f.Property}|{f.Label}|{(int)f.Kind}|{f.Editable}|{f.Depth}").ToArray();

    public string StatusText => _status.Text;

    public string EntryTitleText => _entryTitle.Text;

    /// <summary>Строка «когда подействует»; пусто — ещё ничего не записано.</summary>
    public string ApplyNoticeText => _applyNotice.Visible ? _applyNotice.Text : "";

    public AdminCard Card => _card;

    public AdminCopyDialog CopyDialog => _copyDialog;

    public AdminItemPreview ItemPreview => _itemPreview;

    public AdminEnemyPreview EnemyPreview => _enemyPreview;

    public AbilityCard AbilityPreview => _abilityCard;

    public AdminList ListOf(int tab) => ListFor((AdminTab)tab);

    public Button SaveButton => _saveButton;

    public Button RevertButton => _revertButton;

    public Button CopyButton => _copyButton;

    public Button BackButton => _backButton;

    /// <summary>Выбирает вкладку и ресурс так же, как щелчок по строке списка.</summary>
    public bool Select(int tab, string id)
    {
        AdminEntry? entry = _data.Find((AdminTab)tab, id);
        if (entry == null)
            return false;
        _tabs.CurrentTab = tab;
        OnRowSelected(entry.Tab, entry.Key);
        return true;
    }

    /// <summary>Правит первую строку карточки с этим свойством так же, как виджет (сигнал правки).</summary>
    public bool EditField(string property, Variant value)
    {
        int index = _fields.FindIndex(f => f.Property == property && f.Editable);
        if (index < 0)
            return false;
        OnFieldEdited(index, value);
        return true;
    }

    /// <summary>Записывает ресурс, даже если он не изменён: проверка «повторная запись не даёт диффа».</summary>
    public bool Resave(int tab, string id)
    {
        AdminEntry? entry = _data.Find((AdminTab)tab, id);
        return entry != null && Save([entry]);
    }

    /// <summary>Записывает все ресурсы всех вкладок одной проверкой: «запись без правок не даёт диффа» по всем файлам.</summary>
    public bool ResaveAll() => Save(_data.All.ToList());

    /// <summary>«Сохранить»: все изменённые ресурсы. true — записано без ошибок.</summary>
    public bool SaveAll() => Save(_data.All.Where(e => e.Dirty).ToList());

    /// <summary>«Создать копию» выбранного с Id; пусто — создана, иначе текст ошибки.</summary>
    public string RequestCopy(string id)
    {
        OnCopyConfirmed(id);
        return _copyDialog.IsOpen ? _copyDialog.ErrorText : "";
    }

    // ---------- Жизненный цикл ----------

    public override void _Ready()
    {
        _data.Load();
        _data.Changed += OnDataChanged;

        _itemsList.SetKinds(AdminData.ItemKinds);
        _abilitiesList.SetKinds(AdminData.AbilityKinds);
        _enemiesList.SetKinds(_data.EnemyKinds);
        for (int i = 0; i < _tabTitles.Length && i < _tabs.GetTabCount(); i++)
            _tabs.SetTabTitle(i, _tabTitles[i]);

        // Виджеты — дети экрана и живут столько же: отписка не нужна. Лямбда с захватом вкладки — как [tab]{…} в C++.
        _itemsList.RowSelected += key => OnRowSelected(AdminTab.Items, key);
        _abilitiesList.RowSelected += key => OnRowSelected(AdminTab.Abilities, key);
        _enemiesList.RowSelected += key => OnRowSelected(AdminTab.Enemies, key);
        _tabs.TabChanged += _ => OnTabChanged();
        _card.FieldEdited += OnFieldEdited;
        _saveButton.Pressed += OnSavePressed;
        _revertButton.Pressed += OnRevertPressed;
        _copyButton.Pressed += OnCopyPressed;
        _backButton.Pressed += RequestLeave;
        _itemPreview.LevelChanged += _ => ShowPreview();
        _copyDialog.Confirmed += OnCopyDialogConfirmed;
        _copyDialog.Cancelled += OnCopyCancelled;

        // Карточка выбора способности — кнопка HUD: в превью она только показывает.
        _abilityCard.FocusMode = FocusModeEnum.None;
        _abilityCard.MouseFilter = MouseFilterEnum.Ignore;

        _writeHint.Text = _data.WriteBlockedReason;
        _writeHint.Visible = !_data.CanWrite;

        foreach (AdminTab tab in new[] { AdminTab.Items, AdminTab.Abilities, AdminTab.Enemies })
            _selected[tab] = _data.EntriesOf(tab).FirstOrDefault();
        RefreshLists();
        ShowSelected();
        // Фокус — после входа детей в дерево (CLAUDE.md, «Проверено на шаге 3»).
        Callable.From(() => ListFor(CurrentTab).FocusSearch()).CallDeferred();
    }

    public override void _ExitTree()
    {
        // Модель живёт столько же, сколько экран, но подписка на событие C# держит экран: снимаем явно.
        _data.Changed -= OnDataChanged;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Окно копии стоит после экрана и закрывается по Esc само раньше этого места.
        if (!@event.IsActionPressed(InputActions.UiCancel))
            return;
        GetViewport().SetInputAsHandled();
        RequestLeave();
    }

    // ---------- Обработчики виджетов ----------

    private void OnRowSelected(AdminTab tab, string key)
    {
        _selected[tab] = _data.EntriesOf(tab).FirstOrDefault(e => e.Key == key);
        if (tab == CurrentTab)
            ShowSelected();
    }

    private void OnTabChanged()
    {
        ShowSelected();
        ListFor(CurrentTab).FocusSearch();
    }

    private void OnFieldEdited(int index, Variant value)
    {
        if (_cardEntry is not { } entry || index < 0 || index >= _fields.Count || !_fields[index].Editable)
            return;
        _leaveArmed = false;
        // Карточка уже показывает новое значение; её не перестраиваем, чтобы фокус остался в поле.
        _data.SetValue(entry, _fields[index], value);
    }

    // Проверка перед записью идёт синхронно и с предметами занимает секунды (тысячи бросков ItemDataCheck):
    // без надписи экран просто замер бы. Поэтому сначала «Проверка данных…», кадр с ней, потом работа.
    // async void — как обработчик события: исключение уйдёт в журнал Godot, ждать результата некому.
    private async void OnSavePressed()
    {
        if (!await ShowChecking())
            return;
        SaveAll();
        _busy = false;
        UpdateButtons();
    }

    private async void OnCopyDialogConfirmed(string id)
    {
        if (!await ShowChecking())
            return;
        OnCopyConfirmed(id);
        _busy = false;
        UpdateButtons();
    }

    // Показывает «Проверка данных…» и ждёт, пока кадр с ней нарисуется. false — экран занят или уже закрыт.
    private async Task<bool> ShowChecking()
    {
        if (_busy)
            return false;
        _busy = true;
        _saveButton.Disabled = true;
        _copyButton.Disabled = true;
        SetStatus(_checkingText, OkColor);
        // Кадр: ввод → process_frame → отрисовка. Первый process_frame — ещё до отрисовки этого кадра, второй —
        // уже в следующем, после неё. FramePostDraw не годится: без окна (--headless) кадры не рисуются.
        // await ToSignal — как co_await в C++20: метод продолжится, когда придёт сигнал.
        for (int i = 0; i < 2; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        // Экран могли закрыть за эти два кадра: тогда объект уже освобождён (IsInstanceValid — как проверка weak_ptr).
        return IsInstanceValid(this) && IsInsideTree();
    }

    private void OnRevertPressed()
    {
        if (Selected is not { } entry)
            return;
        _data.Revert(entry);
        ShowSelected();
        SetStatus("Значения возвращены из файла.", OkColor);
    }

    private void OnCopyPressed()
    {
        if (Selected is not { } entry)
            return;
        _copyDialog.Open(entry.Id, entry.Path.GetBaseDir(), entry.Id + "_copy");
        if (_data.CopyBlocker(entry) is { } problem)
            _copyDialog.ShowError(problem);
    }

    private void OnCopyConfirmed(string id)
    {
        if (Selected is not { } entry)
            return;
        if (!_copyDialog.IsOpen)
            _copyDialog.Open(entry.Id, entry.Path.GetBaseDir(), id);

        (AdminEntry? copy, List<string> errors) = _data.CreateCopy(entry, id);
        if (copy == null)
        {
            _copyDialog.ShowError(string.Join("\n", errors.Take(6)));
            return;
        }

        _copyDialog.Close();
        _selected[copy.Tab] = copy;
        RefreshLists();
        ShowSelected();
        // Копия предмета пишет item_database, копия врага — loot_map (кеш не обновляется), копия способности —
        // ability_pool (обновляется).
        MarkApplied(restart: copy.Tab != AdminTab.Abilities, nextRun: copy.Tab == AdminTab.Abilities);
        SetStatus($"Создана копия {copy.Path}, она записана в свой список.{SnapshotSuffix()}", OkColor);
        ListFor(CurrentTab).FocusSearch();
    }

    private void OnCopyCancelled()
    {
        _copyDialog.Close();
        _copyButton.GrabFocus();
    }

    // «Назад» и Esc. С несохранёнными правками первый раз только предупреждает: копии админки пропадут.
    private void RequestLeave()
    {
        if (_data.HasUnsaved && !_leaveArmed)
        {
            _leaveArmed = true;
            SetStatus(_leaveWarning, ErrorColor);
            return;
        }

        EmitSignalMenuRequested();
    }

    // ---------- Модель → вид ----------

    private void OnDataChanged(AdminEntry entry)
    {
        RefreshLists();
        if (ReferenceEquals(entry, Selected))
        {
            ShowHeader(entry);
            ShowPreview();
        }

        UpdateButtons();
    }

    private bool Save(List<AdminEntry> entries)
    {
        List<string> errors = _data.Save(entries);
        if (errors.Count > 0)
        {
            SetStatus("Не записано:\n" + string.Join("\n", errors.Take(8)) + (errors.Count > 8 ? $"\n… и ещё {errors.Count - 8}" : ""),
                ErrorColor);
            return false;
        }

        _leaveArmed = false;
        // Записи Core предметов игра строит при запуске (справочник Session, списки базы): новые числа предметов
        // в заходе — после перезапуска. Враги и способности читаются из ресурсов и меняются со следующего захода.
        MarkApplied(restart: entries.Any(e => !AdminData.RefreshesCache(e.Resource)),
            nextRun: entries.Any(e => AdminData.RefreshesCache(e.Resource)));
        SetStatus(_savedText + SnapshotSuffix(), _data.SnapshotProblem == "" ? OkColor : ErrorColor);
        UpdateButtons();
        return true;
    }

    // Строка «когда подействует» только копит: однажды показанная часть не пропадает до выхода из админки.
    private void MarkApplied(bool restart, bool nextRun)
    {
        _restartPending |= restart;
        _nextRunPending |= nextRun;
        var lines = new List<string>();
        if (_restartPending)
            lines.Add(_restartNotice);
        if (_nextRunPending)
            lines.Add(_nextRunNotice);
        _applyNotice.Text = string.Join("\n", lines);
        _applyNotice.Visible = lines.Count > 0;
    }

    private string SnapshotSuffix() => _data.SnapshotProblem == "" ? "" : "\n" + _data.SnapshotProblem;

    private void RefreshLists()
    {
        foreach (AdminTab tab in new[] { AdminTab.Items, AdminTab.Abilities, AdminTab.Enemies })
        {
            var rows = _data.EntriesOf(tab).Select(e => new AdminRow(
                e.Key,
                $"{(e.Dirty ? _dirtyMark : "")}{e.Title} — {e.Id}{(e.Notes.Count > 0 ? "  (!)" : "")}",
                e.Kind,
                $"{e.Title} {e.Id}")).ToList();
            ListFor(tab).ShowRows(rows, _selected.GetValueOrDefault(tab)?.Key);
        }
    }

    private void ShowSelected()
    {
        // Ввод, ещё не подтверждённый в поле карточки, уходит к прежнему ресурсу до смены строк.
        _card.CommitPending();
        AdminEntry? entry = Selected;
        _cardEntry = entry;
        _fields = entry == null ? new List<AdminField>() : BuildFields(entry);
        _card.ShowFields(_fields);
        if (entry != null)
            ShowHeader(entry);
        else
        {
            _entryTitle.Text = "";
            _entryInfo.Text = "";
            _notes.Visible = false;
        }

        ShowPreview();
        UpdateButtons();
    }

    // Строки карточки: все сохраняемые поля ресурса; у врага ниже — его таблица добычи из карты (только чтение).
    private List<AdminField> BuildFields(AdminEntry entry)
    {
        List<AdminField> fields = AdminFields.Build(entry.Resource, editable: true);
        if (entry.Resource is EnemyDef enemy && _data.TableOf(enemy) is { } table)
        {
            string source = _data.HasLootRow(enemy) ? "строка карты добычи" : "таблица по умолчанию";
            fields.Add(new AdminField
            {
                Kind = AdminFieldKind.Header, Label = "Добыча и опыт",
                Text = $"{AdminFields.NameOf(table)} — {source} (loot_map.tres), только чтение",
            });
            fields.AddRange(AdminFields.Build(table, editable: false).Select(f => new AdminField
            {
                Kind = f.Kind is AdminFieldKind.Header ? f.Kind : AdminFieldKind.ReadOnly,
                Label = f.Label, Property = f.Property, Depth = f.Depth + 1, Value = f.Value,
                Text = f.Kind is AdminFieldKind.Header or AdminFieldKind.ReadOnly ? f.Text : ValueText(f),
            }));
        }

        return fields;
    }

    private static string ValueText(AdminField field) => field.Kind switch
    {
        AdminFieldKind.Float => AdminCard.Format((float)field.Value.AsDouble()),
        AdminFieldKind.Bool => field.Value.AsBool() ? "да" : "нет",
        AdminFieldKind.Enum => field.EnumItems.FirstOrDefault(i => i.Value == field.Value.AsInt64()).Label ?? field.Value.ToString(),
        _ => field.Value.ToString(),
    };

    private void ShowHeader(AdminEntry entry)
    {
        _entryTitle.Text = entry.Title;
        _entryInfo.Text = $"{entry.KindText} · {entry.Path}{(entry.Dirty ? "  ·  " + _dirtyMark.Trim() : "")}";
        _notes.Text = string.Join("\n", entry.Notes);
        _notes.Visible = entry.Notes.Count > 0;
    }

    private void ShowPreview()
    {
        AdminEntry? entry = Selected;
        _itemPreview.Visible = entry?.Tab == AdminTab.Items;
        _abilityCard.Visible = entry?.Tab == AdminTab.Abilities;
        _enemyPreview.Visible = entry?.Tab == AdminTab.Enemies;
        _previewTitle.Visible = entry != null;
        switch (entry?.Resource)
        {
            case null:
                return;
            case AbilityDef ability:
                _abilityCard.Display(ability, 0, _data.UpgradeTargetTitle(ability));
                return;
            case EnemyDef:
                ShowEnemyModel(entry);
                return;
            default:
                (ItemInstance? item, string problem) = _data.PreviewItem(entry, _itemPreview.Level);
                _itemPreview.ShowItem(item, _data.Texts(), problem);
                return;
        }
    }

    // Модель врага — узел Model его сцены: сцена создаётся вне дерева (без _Ready: ИИ и физика не запускаются),
    // модель вынимается, остальное удаляется. Один и тот же враг модель повторно не перестраивает.
    private void ShowEnemyModel(AdminEntry entry)
    {
        string caption = entry.Id;
        if (_enemyPreview.ModelName == ModelNameFor(entry))
            return;

        PackedScene? scene = _data.EnemyScene(entry);
        if (scene == null)
        {
            _enemyPreview.ShowModel(null, "Модели нет: враг не стоит ни в одной волне, и сцены с ним не найдено.");
            return;
        }

        Node root = scene.Instantiate();
        Node3D? model = root.GetNodeOrNull<Node3D>("Model");
        if (model != null)
        {
            root.RemoveChild(model);
            model.Owner = null;
            model.Name = ModelNameFor(entry);
        }

        root.Free();
        _enemyPreview.ShowModel(model, model == null ? $"{scene.ResourcePath}: нет узла Model." : $"{caption} · {scene.ResourcePath.GetFile()}");
    }

    private static string ModelNameFor(AdminEntry entry) => "Model_" + entry.Id;

    private void UpdateButtons()
    {
        int dirty = _data.All.Count(e => e.Dirty);
        _saveButton.Text = string.Format(_saveFormat, dirty);
        _saveButton.Disabled = !_data.CanWrite || dirty == 0;
        _saveButton.TooltipText = _data.CanWrite ? "" : _data.WriteBlockedReason;
        _revertButton.Disabled = Selected is not { Dirty: true };
        _copyButton.Disabled = !_data.CanWrite || Selected == null || _data.HasUnsaved;
        _copyButton.TooltipText = !_data.CanWrite ? _data.WriteBlockedReason
            : _data.HasUnsaved ? AdminData.UnsavedCopyHint : "";
    }

    private void SetStatus(string text, Color color)
    {
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", color);
    }

    private AdminList ListFor(AdminTab tab) => tab switch
    {
        AdminTab.Items => _itemsList,
        AdminTab.Abilities => _abilitiesList,
        _ => _enemiesList,
    };
}
