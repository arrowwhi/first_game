using Game.Core.Talents;
using Godot;

namespace Game.Shared;

/// <summary>Как выглядит узел дерева талантов. Числа читают проверки скриптом.</summary>
public enum TalentNodeLook
{
    /// <summary>Закрыт условиями ветки: не взят корень, мало очков в ветке.</summary>
    Locked = 0,

    /// <summary>Условия выполнены, но свободных очков меньше цены ранга.</summary>
    Unaffordable = 1,

    /// <summary>Ранг можно купить прямо сейчас.</summary>
    Available = 2,

    /// <summary>Взяты все ранги.</summary>
    Maxed = 3,
}

/// <summary>
/// Узел дерева талантов: название, «ранг / максимум» и цена ранга. Это вид (CLAUDE.md,
/// «Интерфейс»): показывает то, что задала колонка ветки (<see cref="TalentBranchPanel"/>), и сообщает о нажатии
/// и наведении обычными сигналами кнопки. Недоступный узел кнопкой остаётся: по щелчку и наведению описание пишет причину.
/// <para>Цвета и рамки — варианты темы <c>Talent&lt;вид&gt;</c> в ui_theme.tres, по одному на <see cref="TalentNodeLook"/>.</para>
/// </summary>
public partial class TalentNodeButton : Button
{
    [Export] private Label _nameLabel = null!;
    [Export] private Label _rankLabel = null!;

    [ExportGroup("Тексты")]
    /// <summary>{0} — взято рангов (у захода — «постоянные+временные»), {1} — всего, {2} — цена ранга в очках.</summary>
    [Export] private string _rankFormat = "";

    /// <summary>Узел взят полностью: {0} — взято рангов, {1} — всего.</summary>
    [Export] private string _maxedFormat = "";

    /// <summary>Чем подставить взятые ранги, когда среди них есть временные: {0} — постоянные, {1} — временные.</summary>
    [Export] private string _runRankFormat = "";

    /// <summary>Id узла: адрес для дерева, сам виджет его не толкует.</summary>
    public string NodeId { get; private set; } = "";

    /// <summary>Вид узла: число <see cref="TalentNodeLook"/>. Для проверок скриптом.</summary>
    public int Look { get; private set; }

    /// <summary>Название и строка ранга, как на экране. Для проверок скриптом.</summary>
    public string NameText => _nameLabel.Text;

    public string RankText => _rankLabel.Text;

    /// <summary>Какой узел показывать.</summary>
    public void Setup(TalentNodeDef node)
    {
        NodeId = node.Id;
        _nameLabel.Text = node.Title;
    }

    /// <summary>Ранг и вид узла. Кнопка уже в дереве: цвета подписей берутся из темы.</summary>
    /// <param name="node">Узел: число рангов и цена.</param>
    /// <param name="rank">Взято рангов всего.</param>
    /// <param name="runRank">Сколько из них временных, очками захода; в лагере 0.</param>
    /// <param name="refusal">Можно ли купить следующий ранг.</param>
    public void ShowState(TalentNodeSpec node, int rank, int runRank, TalentRefusal refusal)
    {
        TalentNodeLook look = refusal switch
        {
            TalentRefusal.None => TalentNodeLook.Available,
            TalentRefusal.MaxRank => TalentNodeLook.Maxed,
            TalentRefusal.NotEnoughPoints => TalentNodeLook.Unaffordable,
            _ => TalentNodeLook.Locked,
        };
        Look = (int)look;
        ThemeTypeVariation = $"Talent{look}";
        string taken = runRank > 0 ? string.Format(_runRankFormat, rank - runRank, runRank) : rank.ToString();
        _rankLabel.Text = string.Format(look == TalentNodeLook.Maxed ? _maxedFormat : _rankFormat, taken, node.Ranks, node.RankCost);
        // Подписи — дети кнопки и цвета её варианта темы сами не наследуют.
        Color font = GetThemeColor("font_color");
        _nameLabel.AddThemeColorOverride("font_color", font);
        _rankLabel.AddThemeColorOverride("font_color", rank > 0 ? UiColors.Gold(this) : font);
    }
}
