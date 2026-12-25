using System.Collections.Generic;
using System.Linq;
using Game.Core.Talents;
using Godot;

namespace Game.Shared;

/// <summary>
/// Колонка одной ветки дерева талантов (вкладка лагеря и панель захода): заголовок с очками ветки, корень, два узла второго яруса, ключевой узел
/// и линии между ними. Это вид (CLAUDE.md, «Интерфейс»): ранги только читает, о щелчке и наведении на узел
/// сообщает сигналами с его Id. Стоит внутри <see cref="TalentTreeView"/>.
/// </summary>
public partial class TalentBranchPanel : MarginContainer
{
    /// <summary>Щелчок по узлу, в том числе недоступному.</summary>
    [Signal]
    public delegate void NodePressedEventHandler(string nodeId);

    /// <summary>Мышь навели на узел.</summary>
    [Signal]
    public delegate void NodeHoveredEventHandler(string nodeId);

    [Export] private TitledPanel _panel = null!;
    /// <summary>Слой линий под узлами.</summary>
    [Export] private Control _links = null!;
    /// <summary>Столбец ярусов и строка второго яруса: расставляют узлы.</summary>
    [Export] private Container _tiers = null!;
    [Export] private Container _middle = null!;
    [Export] private TalentNodeButton _root = null!;
    [Export] private TalentNodeButton _middleA = null!;
    [Export] private TalentNodeButton _middleB = null!;
    [Export] private TalentNodeButton _keystone = null!;

    /// <summary>Заголовок: {0} — название ветки, {1} — вложено очков, {2} — сколько стоит вся ветка.</summary>
    [Export] private string _titleFormat = "";
    [Export] private float _linkWidth = 3f;

    private TalentBranchDef? _def;

    // Взяты ли узлы, от которых идут линии: такая линия подсвечена.
    private bool _rootTaken;
    private bool _middleATaken;
    private bool _middleBTaken;

    /// <summary>Id ветки.</summary>
    public string BranchId => _def?.Id ?? "";

    /// <summary>Заголовок, как на экране. Для проверок скриптом.</summary>
    public string TitleText => _panel.Title;

    /// <summary>Кнопки узлов по ярусам.</summary>
    public IEnumerable<TalentNodeButton> Buttons => [_root, _middleA, _middleB, _keystone];

    public override void _Ready()
    {
        // Кнопки и слой линий — дети колонки и живут столько же: отписка не нужна.
        foreach (TalentNodeButton button in Buttons)
        {
            button.Pressed += () => EmitSignal(SignalName.NodePressed, button.NodeId);
            button.MouseEntered += () => EmitSignal(SignalName.NodeHovered, button.NodeId);
        }

        _links.Draw += DrawLinks;
        // Контейнеры расставляют узлы отложенно, и слой линий после смены размера может нарисоваться раньше них:
        // линии остались бы на прежних местах узлов. Поэтому после каждой расстановки они рисуются заново.
        _tiers.SortChildren += _links.QueueRedraw;
        _middle.SortChildren += _links.QueueRedraw;
    }

    /// <summary>Какую ветку показывать. Все четыре узла заданы: дерево уже прошло <c>ToSpec</c>.</summary>
    public void Setup(TalentBranchDef branch)
    {
        _def = branch;
        _root.Setup(branch.Root!);
        _middleA.Setup(branch.MiddleA!);
        _middleB.Setup(branch.MiddleB!);
        _keystone.Setup(branch.Keystone!);
    }

    /// <summary>Показывает ранги и доступность узлов из раскладки или захода. Колонка уже в дереве.</summary>
    public void ShowState(ITalentState state)
    {
        if (_def is null || state.Tree.FindBranch(_def.Id) is not { } branch)
            return;

        _panel.Title = string.Format(_titleFormat, _def.Title, state.PointsIn(branch.Id), branch.TotalCost);
        // Zip — пары «кнопка, узел» по порядку ярусов: он одинаков у кнопок и у записи ветки.
        foreach ((TalentNodeButton button, TalentNodeSpec node) in Buttons.Zip(branch.Nodes))
            button.ShowState(node, state.Rank(node.Id), state.RunRank(node.Id), state.CheckBuy(node.Id));
        _rootTaken = state.Rank(branch.Root.Id) > 0;
        _middleATaken = state.Rank(branch.MiddleA.Id) > 0;
        _middleBTaken = state.Rank(branch.MiddleB.Id) > 0;
        _links.QueueRedraw();
    }

    // Рисование — в сигнале Draw слоя линий: рисовать узлу можно только в нём.
    private void DrawLinks()
    {
        DrawLink(_root, _middleA, _rootTaken);
        DrawLink(_root, _middleB, _rootTaken);
        DrawLink(_middleA, _keystone, _middleATaken);
        DrawLink(_middleB, _keystone, _middleBTaken);
    }

    // От середины нижнего края верхнего узла к середине верхнего края нижнего.
    private void DrawLink(Control from, Control to, bool taken)
    {
        Rect2 upper = from.GetGlobalRect();
        Rect2 lower = to.GetGlobalRect();
        Vector2 origin = _links.GetGlobalRect().Position;
        var start = new Vector2(upper.GetCenter().X, upper.End.Y) - origin;
        var end = new Vector2(lower.GetCenter().X, lower.Position.Y) - origin;
        Color color = taken ? UiColors.Gold(this) : UiColors.EmptyBorder(this);
        _links.DrawLine(start, end, color, _linkWidth, true);
    }
}
