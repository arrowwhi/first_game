using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Progression;
using Game.Core.Talents;
using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Вкладка лагеря «Таланты» (DESIGN.md, 6.7): постоянные очки талантов текущего класса. Колонка на каждую видимую
/// ветку, справа описание узла под мышью, сверху счётчики очков, «Сменить стихию» и «Сбросить».
/// <para>
/// Это презентер (CLAUDE.md, «Интерфейс»). Модель — раскладка класса <see cref="HeroProfile.Talents"/>; имена и
/// описания — из ресурсов классов (<see cref="HeroClassDef.Talents"/>). Вид — колонки <see cref="TalentBranchPanel"/>
/// и <see cref="TalentChoicePanel"/>. По сигналам колонок экран зовёт раскладку, по <see cref="TalentLoadout.Changed"/>
/// и <see cref="HeroLevel.LeveledUp"/> перерисовывает всё, по <see cref="HeroProfile.ClassChanged"/> берёт раскладку
/// и ветки нового класса. Класс без дерева видит заглушку.
/// </para>
/// <para>
/// Покупка действует сразу, черновика нет: сброс бесплатный. Пока ветка группы (стихия мага) не выбрана, на её месте
/// колонка выбора; «Сменить стихию» ставит её туда же снова.
/// </para>
/// <para>
/// Контракт для лагеря: модель приходит через <see cref="Setup"/>, <c>Session</c> экран не читает и не сохраняет:
/// после каждого изменения игрока шлёт <see cref="LoadoutChangedEventHandler"/>, и сохраняет игру корень лагеря.
/// </para>
/// </summary>
public partial class TalentsScreen : Control
{
    /// <summary>Игрок изменил раскладку: купил ранг, сбросил очки, выбрал или сменил стихию.</summary>
    [Signal]
    public delegate void LoadoutChangedEventHandler();

    [Export] private PackedScene _branchScene = null!;
    [Export] private PackedScene _choiceScene = null!;

    [ExportGroup("Узлы")]
    /// <summary>Всё, кроме заглушки: скрыто у класса без дерева.</summary>
    [Export] private Control _content = null!;
    [Export] private Control _stub = null!;
    [Export] private Label _freeLabel = null!;
    [Export] private Label _spentLabel = null!;
    [Export] private Button _changeButton = null!;
    [Export] private Button _resetButton = null!;
    /// <summary>Сюда встают колонки веток.</summary>
    [Export] private Container _columns = null!;
    [Export] private Label _detailsTitle = null!;
    [Export] private Label _detailsPlace = null!;
    [Export] private Label _detailsText = null!;
    [Export] private Label _detailsStatus = null!;

    // Тексты. Значения записаны в talents_screen.tscn; {0} — подстановка string.Format.
    [ExportGroup("Тексты")]
    [Export] private string _freeFormat = "";
    /// <summary>{0} — вложено очков, {1} — всего очков у героя.</summary>
    [Export] private string _spentFormat = "";
    [Export] private string _changeText = "";
    [Export] private string _keepText = "";
    /// <summary>Колонка выбора: стихии ещё нет.</summary>
    [Export] private string _chooseText = "";
    /// <summary>Колонка выбора при смене: {0} — нынешняя стихия, {1} — сколько очков вернётся.</summary>
    [Export] private string _changeFormat = "";

    [ExportSubgroup("Описание")]
    [Export] private string _emptyDetailsTitle = "";
    [Export] private string _emptyDetailsText = "";
    /// <summary>{0} — ветка, {1} — ярус словами, {2} — взято рангов, {3} — всего, {4} — цена ранга.</summary>
    [Export] private string _placeFormat = "";
    [Export] private string _rootTierText = "";
    [Export] private string _middleTierText = "";
    [Export] private string _keystoneTierText = "";
    [Export] private string _buyFormat = "";
    /// <summary>Описание ветки на выбор: {0} — корень, {1} — его описание, {2} — остальные узлы через запятую.</summary>
    [Export] private string _branchFormat = "";
    [Export] private string _branchPlaceText = "";
    [Export] private string _branchPickText = "";
    [Export] private string _branchCurrentText = "";

    [ExportSubgroup("Почему нельзя купить")]
    [Export] private string _unknownNodeText = "";
    [Export] private string _branchNotChosenText = "";
    [Export] private string _otherBranchText = "";
    [Export] private string _maxRankText = "";
    /// <summary>{0} — корень ветки.</summary>
    [Export] private string _rootRequiredFormat = "";
    /// <summary>{0} и {1} — узлы второго яруса.</summary>
    [Export] private string _middleRequiredFormat = "";
    /// <summary>{0} — ветка, {1} — сколько очков в ней нужно, {2} — сколько есть.</summary>
    [Export] private string _branchPointsFormat = "";
    /// <summary>{0} — цена ранга, {1} — свободные очки.</summary>
    [Export] private string _notEnoughFormat = "";

    private readonly List<TalentBranchPanel> _branchPanels = new();

    // Узел дерева → его ветка и описание, для текущего класса.
    private readonly Dictionary<string, (TalentBranchDef Branch, TalentNodeDef Node)> _nodes = new(StringComparer.Ordinal);

    private HeroProfile? _profile;
    private IReadOnlyList<HeroClassDef> _classes = [];

    // Раскладка и дерево текущего класса; null — у класса дерева нет.
    private TalentLoadout? _loadout;
    private TalentTreeDef? _tree;

    private TalentChoicePanel? _choicePanel;

    // Какие колонки стоят: Id веток, у колонки выбора — пустая строка. null — строить заново.
    private string[]? _columnIds;

    // Игрок нажал «Сменить стихию»: на месте выбранной ветки колонка выбора.
    private bool _changing;

    // Что в описании: узел, ветка на выбор или (обе null) общая подсказка.
    private string? _shownNode;
    private string? _shownBranch;

    // Подписан ли экран на события модели: подписка живёт, пока экран в дереве (CLAUDE.md, «Имена», правило 7).
    private bool _subscribed;

    /// <summary>Есть ли у класса дерево (иначе видна заглушка). Для проверок скриптом.</summary>
    public bool HasTree => _content.Visible && !_stub.Visible;

    public string FreeText => _freeLabel.Text;

    public string SpentText => _spentLabel.Text;

    public Button ResetButton => _resetButton;

    /// <summary>«Сменить стихию», она же «Оставить»; скрыта, пока менять нечего. Для проверок скриптом.</summary>
    public Button ChangeButton => _changeButton;

    /// <summary>Колонка выбора стихии; <c>null</c> — её нет. Для проверок скриптом.</summary>
    public TalentChoicePanel? ChoicePanel => _choicePanel;

    /// <summary>Id колонок слева направо, у колонки выбора — пустая строка. Для проверок скриптом.</summary>
    public string[] ColumnIds => _columnIds ?? [];

    /// <summary>Описание справа целиком: заголовок, место, текст и состояние через перевод строки. Для проверок скриптом.</summary>
    public string DetailsText => string.Join("\n", new[] { _detailsTitle, _detailsPlace, _detailsText, _detailsStatus }
        .Where(label => label.Visible).Select(label => label.Text));

    /// <summary>Последняя строка описания: можно ли купить ранг или почему нет. Для проверок скриптом.</summary>
    public string DetailsStatus => _detailsStatus.Visible ? _detailsStatus.Text : "";

    /// <summary>Кнопка узла; <c>null</c> — узла нет на экране. Для проверок скриптом.</summary>
    public TalentNodeButton? NodeButton(string nodeId) =>
        _branchPanels.SelectMany(panel => panel.Buttons).FirstOrDefault(button => button.NodeId == nodeId);

    /// <summary>Заголовок колонки ветки; пусто — её нет на экране. Для проверок скриптом.</summary>
    public string BranchTitle(string branchId) =>
        _branchPanels.FirstOrDefault(panel => panel.BranchId == branchId)?.TitleText ?? "";

    /// <summary>
    /// Отдаёт экрану профиль героя и ресурсы классов (названия и описания узлов). Можно вызвать до входа в дерево
    /// и после; повторный вызов с другим профилем отписывается от старого.
    /// </summary>
    /// <exception cref="ArgumentNullException">Профиль или список классов равны <c>null</c>.</exception>
    public void Setup(HeroProfile profile, IReadOnlyList<HeroClassDef> classes)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(classes);
        Unsubscribe();
        _profile = profile;
        _classes = classes;
        TakeClass();
        if (IsInsideTree() && IsNodeReady())
        {
            Subscribe();
            Refresh();
        }
    }

    public override void _Ready()
    {
        // Кнопки — дети экрана и живут столько же: отписка не нужна.
        _changeButton.Pressed += OnChangePressed;
        _resetButton.Pressed += OnResetPressed;
        Subscribe();
        Refresh();
    }

    public override void _EnterTree()
    {
        // Первый вход: узлов ещё нет, подписку сделает _Ready. Повторный вход (экран убрали и вернули) — здесь.
        if (!IsNodeReady())
            return;
        // Пока экрана не было в дереве, класс могли сменить.
        TakeClass();
        Subscribe();
        // Дети войдут в дерево после этого вызова (CLAUDE.md, шаг 3): кнопки узлов берут цвета темы только в дереве.
        Callable.From(RefreshInTree).CallDeferred();
    }

    private void RefreshInTree()
    {
        if (IsInstanceValid(this) && IsInsideTree())
            Refresh();
    }

    public override void _ExitTree() => Unsubscribe();

    // Раскладка и описания текущего класса. Показанное описание и начатая смена стихии относились к прежнему.
    private void TakeClass()
    {
        _loadout = _profile?.Talents;
        _tree = _loadout is null ? null : _classes.FirstOrDefault(def => def?.Id == _profile!.Class)?.Talents;
        _nodes.Clear();
        foreach (TalentBranchDef branch in _tree?.Branches ?? [])
        {
            foreach (TalentNodeDef node in NodesOf(branch))
                _nodes[node.Id] = (branch, node);
        }

        _columnIds = null;
        _changing = false;
        _shownNode = null;
        _shownBranch = null;
    }

    // Узлы ветки по ярусам. Пустых нет: такое дерево не прошло бы ToSpec, и у класса не было бы раскладки.
    private static TalentNodeDef[] NodesOf(TalentBranchDef branch) =>
        [branch.Root!, branch.MiddleA!, branch.MiddleB!, branch.Keystone!];

    // Профиль живёт в Session дольше экрана: подписки Core снимаются в _ExitTree, иначе события профиля
    // вызывали бы удалённый экран.
    private void Subscribe()
    {
        if (_subscribed || _profile is null)
            return;
        _profile.ClassChanged += OnClassChanged;
        _profile.HeroLevel.LeveledUp += OnLeveledUp;
        if (_loadout is not null)
            _loadout.Changed += Refresh;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _profile is null)
            return;
        _profile.ClassChanged -= OnClassChanged;
        _profile.HeroLevel.LeveledUp -= OnLeveledUp;
        if (_loadout is not null)
            _loadout.Changed -= Refresh;
        _subscribed = false;
    }

    // Раскладка у каждого класса своя: подписка переезжает на новую.
    private void OnClassChanged(string heroClass)
    {
        Unsubscribe();
        TakeClass();
        Subscribe();
        Refresh();
    }

    private void OnLeveledUp(int level) => Refresh();

    // ---------- Действия игрока ----------

    private void OnNodePressed(string nodeId)
    {
        ShowNode(nodeId);
        // Отказ ничего не меняет, причина уже в описании.
        if (_loadout?.TryBuy(nodeId) == TalentRefusal.None)
            EmitSignal(SignalName.LoadoutChanged);
    }

    private void OnResetPressed()
    {
        if (_loadout?.Reset() > 0)
            EmitSignal(SignalName.LoadoutChanged);
    }

    private void OnChangePressed()
    {
        _changing = !_changing;
        _shownNode = null;
        _shownBranch = null;
        Refresh();
    }

    private void OnBranchPressed(string branchId)
    {
        if (_loadout is null)
            return;
        bool same = _loadout.ChosenBranch == branchId;
        _changing = false;
        _shownBranch = null;
        // Та же стихия — просто закрыть выбор: раскладка не меняется и события не шлёт.
        if (same)
        {
            Refresh();
            return;
        }

        _loadout.ChooseBranch(branchId);
        EmitSignal(SignalName.LoadoutChanged);
    }

    private void ShowNode(string nodeId)
    {
        _shownNode = nodeId;
        _shownBranch = null;
        RefreshDetails();
    }

    private void ShowBranch(string branchId)
    {
        _shownNode = null;
        _shownBranch = branchId;
        RefreshDetails();
    }

    // ---------- Показ ----------

    private void Refresh()
    {
        bool hasTree = _loadout is not null && _tree is not null;
        _content.Visible = hasTree;
        _stub.Visible = !hasTree;
        BuildColumns();
        if (_loadout is null || _tree is null)
            return;

        _freeLabel.Text = string.Format(_freeFormat, _loadout.FreePoints);
        _spentLabel.Text = string.Format(_spentFormat, _loadout.SpentPoints, _loadout.TotalPoints);
        _resetButton.Disabled = _loadout.SpentPoints == 0;
        _changeButton.Visible = _loadout.ChosenBranch is not null;
        _changeButton.Text = _changing ? _keepText : _changeText;
        foreach (TalentBranchPanel panel in _branchPanels)
            panel.ShowState(_loadout);
        _choicePanel?.ShowMessage(_loadout.ChosenBranch is { } chosen
            ? string.Format(_changeFormat, BranchName(chosen), _loadout.PointsIn(chosen))
            : _chooseText);
        RefreshDetails();
    }

    // Колонки слева направо в порядке данных; ветки группы занимают одно место — первой из них. Тот же набор
    // не перестраивается: после покупки кнопка остаётся под мышью.
    private void BuildColumns()
    {
        var wanted = new List<string>();
        string choiceColumn = _changing ? "" : _loadout?.ChosenBranch ?? "";
        foreach (TalentBranchDef branch in _tree?.Branches ?? [])
        {
            string id = IsChoice(branch) ? choiceColumn : branch.Id;
            if (!wanted.Contains(id))
                wanted.Add(id);
        }

        if (_columnIds is not null && wanted.SequenceEqual(_columnIds))
            return;

        // Прежние колонки удаляются в конце кадра: сюда приходят и из сигнала кнопки такой колонки.
        foreach (Node old in _columns.GetChildren())
        {
            ((Control)old).Visible = false;
            old.QueueFree();
        }

        _branchPanels.Clear();
        _choicePanel = null;
        foreach (string id in wanted)
        {
            if (id.Length == 0)
                AddChoicePanel();
            else
                AddBranchPanel(_tree!.Branches.First(branch => branch.Id == id));
        }

        _columnIds = wanted.ToArray();
    }

    private void AddBranchPanel(TalentBranchDef branch)
    {
        var panel = _branchScene.Instantiate<TalentBranchPanel>();
        _columns.AddChild(panel);
        panel.Setup(branch);
        // Колонки — дети экрана: отписка не нужна.
        panel.NodePressed += OnNodePressed;
        panel.NodeHovered += ShowNode;
        _branchPanels.Add(panel);
    }

    private void AddChoicePanel()
    {
        _choicePanel = _choiceScene.Instantiate<TalentChoicePanel>();
        _columns.AddChild(_choicePanel);
        _choicePanel.Setup(_tree!.Branches.Where(IsChoice));
        _choicePanel.BranchPressed += OnBranchPressed;
        _choicePanel.BranchHovered += ShowBranch;
    }

    private static bool IsChoice(TalentBranchDef branch) => !string.IsNullOrWhiteSpace(branch.ChoiceGroup);

    private string BranchName(string branchId) =>
        _tree?.Branches.FirstOrDefault(branch => branch.Id == branchId)?.Title ?? branchId;

    private void RefreshDetails()
    {
        if (_loadout is null || _tree is null)
            return;
        if (_shownNode is { } nodeId && _nodes.TryGetValue(nodeId, out var found))
            FillNodeDetails(_loadout, found.Branch, found.Node);
        else if (_tree.Branches.FirstOrDefault(branch => branch.Id == _shownBranch) is { } shown)
            FillBranchDetails(_loadout, shown);
        else
            SetDetails(_emptyDetailsTitle, "", _emptyDetailsText, "", 0);
    }

    private void FillNodeDetails(TalentLoadout loadout, TalentBranchDef branch, TalentNodeDef node)
    {
        int rank = loadout.Rank(node.Id);
        string tier = node.Tier switch
        {
            TalentNodeSpec.RootTier => _rootTierText,
            TalentNodeSpec.MiddleTier => _middleTierText,
            _ => _keystoneTierText,
        };
        // Пока есть что покупать — числа всех рангов через « / » (какой взят, пишет строка места), у взятого
        // полностью — только его числа. Второй текст «сейчас» не влезает: длинное описание занимает шесть строк.
        string text = node.DescriptionText(rank < node.Ranks ? 0 : rank);
        TalentRefusal refusal = loadout.CheckBuy(node.Id);
        int sign = refusal switch { TalentRefusal.None => 1, TalentRefusal.MaxRank => 0, _ => -1 };
        SetDetails(node.Title, string.Format(_placeFormat, branch.Title, tier, rank, node.Ranks, node.RankCost), text,
            StatusText(refusal, loadout, branch, node), sign);
    }

    private void FillBranchDetails(TalentLoadout loadout, TalentBranchDef branch)
    {
        TalentNodeDef[] nodes = NodesOf(branch);
        string rest = string.Join(", ", nodes.Skip(1).Select(node => $"«{node.Title}»"));
        bool current = loadout.ChosenBranch == branch.Id;
        SetDetails(branch.Title, _branchPlaceText, string.Format(_branchFormat, nodes[0].Title, nodes[0].DescriptionText(0), rest),
            current ? _branchCurrentText : _branchPickText, current ? 0 : 1);
    }

    // Пустые строки прячутся; цвет состояния по знаку, как у сравнения предметов: можно, нельзя, взято.
    private void SetDetails(string title, string place, string text, string status, int sign)
    {
        _detailsTitle.Text = title;
        _detailsPlace.Text = place;
        _detailsPlace.Visible = place.Length > 0;
        _detailsText.Text = text;
        _detailsStatus.Text = status;
        _detailsStatus.Visible = status.Length > 0;
        _detailsStatus.AddThemeColorOverride("font_color", sign == 0 ? UiColors.Gold(this) : UiColors.Delta(this, sign));
    }

    private string StatusText(TalentRefusal refusal, TalentLoadout loadout, TalentBranchDef branch, TalentNodeDef node) => refusal switch
    {
        TalentRefusal.None => string.Format(_buyFormat, node.RankCost),
        TalentRefusal.BranchNotChosen => _branchNotChosenText,
        TalentRefusal.OtherBranchChosen => _otherBranchText,
        TalentRefusal.MaxRank => _maxRankText,
        TalentRefusal.RootRequired => string.Format(_rootRequiredFormat, branch.Root!.Title),
        TalentRefusal.MiddleRequired => string.Format(_middleRequiredFormat, branch.MiddleA!.Title, branch.MiddleB!.Title),
        TalentRefusal.BranchPointsRequired => string.Format(_branchPointsFormat, branch.Title,
            loadout.Tree.KeystoneBranchPoints, loadout.PointsIn(branch.Id)),
        TalentRefusal.NotEnoughPoints => string.Format(_notEnoughFormat, node.RankCost, loadout.FreePoints),
        _ => _unknownNodeText,
    };
}
