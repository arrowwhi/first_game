using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Talents;
using Godot;

namespace Game.Shared;

/// <summary>
/// Дерево талантов целиком (DESIGN.md, 6.7): колонка на каждую видимую ветку и описание узла под мышью. Общий вид
/// вкладки лагеря и панели захода, которые друг друга не видят: лагерь показывает постоянную раскладку, заход —
/// постоянные ранги вместе с временными, и оба отдают её интерфейсом <see cref="ITalentState"/>.
/// <para>
/// Это вид (CLAUDE.md, «Интерфейс»): модель только читает. Наведение обрабатывает сам (описание справа), о щелчке по
/// узлу и по ветке на выбор сообщает сигналами; покупает и выбирает экран, а потом снова зовёт <see cref="Display"/>.
/// Описание к моменту сигнала уже показывает нажатый узел, поэтому причину отказа писать отдельно не нужно.
/// </para>
/// <para>
/// Пока ветка группы (стихия мага) не выбрана, на её месте колонка выбора <see cref="TalentChoicePanel"/>.
/// </para>
/// Нужна тема ui_theme.tres у предка: варианты кнопок узлов и цвета лежат в ней.
/// </summary>
public partial class TalentTreeView : HBoxContainer
{
    /// <summary>Щелчок по узлу, в том числе недоступному.</summary>
    [Signal]
    public delegate void NodePressedEventHandler(string nodeId);

    /// <summary>Щелчок по ветке в колонке выбора.</summary>
    [Signal]
    public delegate void BranchPressedEventHandler(string branchId);

    [Export] private PackedScene _branchScene = null!;
    [Export] private PackedScene _choiceScene = null!;

    [ExportGroup("Узлы")]
    /// <summary>Сюда встают колонки веток.</summary>
    [Export] private Container _columns = null!;
    [Export] private Label _detailsTitle = null!;
    [Export] private Label _detailsPlace = null!;
    [Export] private Label _detailsText = null!;
    [Export] private Label _detailsStatus = null!;

    // Тексты. Значения записаны в talent_tree_view.tscn; {0} — подстановка string.Format.
    [ExportGroup("Тексты")]
    /// <summary>Колонка выбора: ветки ещё нет.</summary>
    [Export] private string _chooseText = "";
    /// <summary>Колонка выбора при смене: {0} — нынешняя ветка, {1} — сколько очков вернётся.</summary>
    [Export] private string _changeFormat = "";

    [ExportSubgroup("Описание")]
    [Export] private string _emptyDetailsTitle = "";
    [Export] private string _emptyDetailsText = "";
    /// <summary>{0} — ветка, {1} — ярус словами, {2} — взято рангов, {3} — всего, {4} — цена ранга.</summary>
    [Export] private string _placeFormat = "";
    /// <summary>То же, когда среди рангов есть временные: {5} — сколько временных.</summary>
    [Export] private string _runPlaceFormat = "";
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

    // Узел дерева → его ветка и описание.
    private readonly Dictionary<string, (TalentBranchDef Branch, TalentNodeDef Node)> _nodes = new(StringComparer.Ordinal);

    private TalentTreeDef? _tree;
    private ITalentState? _state;
    private TalentChoicePanel? _choicePanel;

    // Какие колонки стоят: Id веток, у колонки выбора — пустая строка. null — строить заново.
    private string[]? _columnIds;

    // Что в описании: узел, ветка на выбор или (обе null) общая подсказка.
    private string? _shownNode;
    private string? _shownBranch;

    /// <summary>Колонка выбора ветки; <c>null</c> — её нет. Для проверок скриптом.</summary>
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
    /// Какое дерево показывать: названия и описания узлов. Прежнее описание сбрасывается, колонки строятся заново при
    /// следующем <see cref="Display"/>. <c>null</c> — дерева нет.
    /// </summary>
    public void Setup(TalentTreeDef? tree)
    {
        _tree = tree;
        _state = null;
        _nodes.Clear();
        foreach (TalentBranchDef branch in tree?.Branches ?? [])
        {
            foreach (TalentNodeDef node in NodesOf(branch))
                _nodes[node.Id] = (branch, node);
        }

        _columnIds = null;
        ShowHint();
    }

    /// <summary>
    /// Рисует состояние дерева; звать после каждого изменения модели, вид уже в дереве сцены (кнопки берут цвета темы).
    /// </summary>
    /// <param name="state">Раскладка или заход; <c>null</c> — показывать нечего, колонки убираются.</param>
    /// <param name="changing">На месте выбранной ветки группы снова поставить колонку выбора.</param>
    public void Display(ITalentState? state, bool changing = false)
    {
        _state = state;
        BuildColumns(changing);
        if (state is null || _tree is null)
            return;

        foreach (TalentBranchPanel panel in _branchPanels)
            panel.ShowState(state);
        _choicePanel?.ShowMessage(state.ChosenBranch is { } chosen
            ? string.Format(_changeFormat, BranchName(chosen), state.PointsIn(chosen))
            : _chooseText);
        RefreshDetails();
    }

    /// <summary>Вместо описания узла — общая подсказка.</summary>
    public void ShowHint()
    {
        _shownNode = null;
        _shownBranch = null;
        RefreshDetails();
    }

    // Узлы ветки по ярусам. Пустых нет: такое дерево не прошло бы ToSpec, и у класса не было бы раскладки.
    private static TalentNodeDef[] NodesOf(TalentBranchDef branch) =>
        [branch.Root!, branch.MiddleA!, branch.MiddleB!, branch.Keystone!];

    private void OnNodePressed(string nodeId)
    {
        ShowNode(nodeId);
        EmitSignal(SignalName.NodePressed, nodeId);
    }

    private void OnBranchPressed(string branchId)
    {
        // Колонка выбора сейчас уйдёт, описание ветки — вместе с ней.
        ShowHint();
        EmitSignal(SignalName.BranchPressed, branchId);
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

    // Колонки слева направо в порядке данных; ветки группы занимают одно место — первой из них. Тот же набор
    // не перестраивается: после покупки кнопка остаётся под мышью.
    private void BuildColumns(bool changing)
    {
        var wanted = new List<string>();
        string choiceColumn = changing ? "" : _state?.ChosenBranch ?? "";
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
        // Колонки — дети дерева: отписка не нужна.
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
        if (_state is null || _tree is null)
            return;
        if (_shownNode is { } nodeId && _nodes.TryGetValue(nodeId, out var found))
            FillNodeDetails(_state, found.Branch, found.Node);
        else if (_tree.Branches.FirstOrDefault(branch => branch.Id == _shownBranch) is { } shown)
            FillBranchDetails(_state, shown);
        else
            SetDetails(_emptyDetailsTitle, "", _emptyDetailsText, "", 0);
    }

    private void FillNodeDetails(ITalentState state, TalentBranchDef branch, TalentNodeDef node)
    {
        int rank = state.Rank(node.Id);
        string tier = node.Tier switch
        {
            TalentNodeSpec.RootTier => _rootTierText,
            TalentNodeSpec.MiddleTier => _middleTierText,
            _ => _keystoneTierText,
        };
        // Пока есть что покупать — числа всех рангов через « / » (какой взят, пишет строка места), у взятого
        // полностью — только его числа. Второй текст «сейчас» не влезает: длинное описание занимает шесть строк.
        string text = node.DescriptionText(rank < node.Ranks ? 0 : rank);
        TalentRefusal refusal = state.CheckBuy(node.Id);
        int sign = refusal switch { TalentRefusal.None => 1, TalentRefusal.MaxRank => 0, _ => -1 };
        int runRank = state.RunRank(node.Id);
        string place = string.Format(runRank > 0 ? _runPlaceFormat : _placeFormat, branch.Title, tier, rank, node.Ranks, node.RankCost, runRank);
        SetDetails(node.Title, place, text,
            StatusText(refusal, state, branch, node), sign);
    }

    private void FillBranchDetails(ITalentState state, TalentBranchDef branch)
    {
        TalentNodeDef[] nodes = NodesOf(branch);
        string rest = string.Join(", ", nodes.Skip(1).Select(node => $"«{node.Title}»"));
        bool current = state.ChosenBranch == branch.Id;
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

    private string StatusText(TalentRefusal refusal, ITalentState state, TalentBranchDef branch, TalentNodeDef node) => refusal switch
    {
        TalentRefusal.None => string.Format(_buyFormat, node.RankCost),
        TalentRefusal.BranchNotChosen => _branchNotChosenText,
        TalentRefusal.OtherBranchChosen => _otherBranchText,
        TalentRefusal.MaxRank => _maxRankText,
        TalentRefusal.RootRequired => string.Format(_rootRequiredFormat, branch.Root!.Title),
        TalentRefusal.MiddleRequired => string.Format(_middleRequiredFormat, branch.MiddleA!.Title, branch.MiddleB!.Title),
        TalentRefusal.BranchPointsRequired => string.Format(_branchPointsFormat, branch.Title,
            state.Tree.KeystoneBranchPoints, state.PointsIn(branch.Id)),
        TalentRefusal.NotEnoughPoints => string.Format(_notEnoughFormat, node.RankCost, state.FreePoints),
        _ => _unknownNodeText,
    };
}
