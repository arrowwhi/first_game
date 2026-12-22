using Godot;

namespace Game.Shared;

/// <summary>
/// Панель с заголовком: фон и рамка из темы, заголовок сверху, под ним содержимое. Содержимое — обычные дочерние
/// узлы, их добавляют прямо в сцене экрана: панель растягивает каждого на всю область под заголовком,
/// как <c>PanelContainer</c>, поэтому обычно внутри один <c>VBoxContainer</c> или <c>GridContainer</c>.
/// <para>
/// Оформление — тип темы <c>TitledPanel</c>: рамка <c>panel</c>, цвет <c>title_color</c>, размер шрифта
/// <c>title_font_size</c>, отступ под заголовком <c>title_separation</c>.
/// </para>
/// </summary>
// [Tool] — скрипт работает и в редакторе: там панель тоже раскладывает детей и рисует заголовок.
[Tool]
public partial class TitledPanel : Container
{
    private const string ThemeType = "TitledPanel";

    private string _title = "";

    /// <summary>Текст заголовка.</summary>
    [Export]
    public string Title
    {
        get => _title;
        set
        {
            _title = value;
            UpdateMinimumSize();
            QueueSort();
            QueueRedraw();
        }
    }

    public override Vector2 _GetMinimumSize()
    {
        StyleBox panel = GetThemeStylebox("panel", ThemeType);
        Vector2 content = Vector2.Zero;
        foreach (Node node in GetChildren())
        {
            if (node is Control { Visible: true, TopLevel: false } child)
                content = content.Max(child.GetCombinedMinimumSize());
        }

        Vector2 title = TitleSize();
        return panel.GetMinimumSize() + new Vector2(Mathf.Max(content.X, title.X), content.Y + TitleHeight());
    }

    public override void _Notification(int what)
    {
        if (what == NotificationSortChildren)
        {
            Rect2 area = ContentRect();
            foreach (Node node in GetChildren())
            {
                if (node is Control { Visible: true, TopLevel: false } child)
                    FitChildInRect(child, area);
            }
        }
        else if (what == NotificationDraw)
        {
            StyleBox panel = GetThemeStylebox("panel", ThemeType);
            DrawStyleBox(panel, new Rect2(Vector2.Zero, Size));
            if (_title.Length == 0)
                return;

            Font font = GetThemeFont("font", "Label");
            int fontSize = GetThemeFontSize("title_font_size", ThemeType);
            var origin = new Vector2(panel.GetMargin(Side.Left), panel.GetMargin(Side.Top) + font.GetAscent(fontSize));
            float width = Size.X - panel.GetMinimumSize().X;
            DrawString(font, origin, _title, HorizontalAlignment.Left, width, fontSize, GetThemeColor("title_color", ThemeType));
        }
        else if (what == NotificationThemeChanged)
        {
            UpdateMinimumSize();
            QueueSort();
            QueueRedraw();
        }
    }

    // Область под заголовком внутри полей рамки: сюда встают дочерние узлы.
    private Rect2 ContentRect()
    {
        StyleBox panel = GetThemeStylebox("panel", ThemeType);
        float top = panel.GetMargin(Side.Top) + TitleHeight();
        var position = new Vector2(panel.GetMargin(Side.Left), top);
        var size = new Vector2(
            Size.X - panel.GetMargin(Side.Left) - panel.GetMargin(Side.Right),
            Size.Y - top - panel.GetMargin(Side.Bottom));
        return new Rect2(position, size.Max(Vector2.Zero));
    }

    private float TitleHeight() =>
        _title.Length == 0 ? 0f : TitleSize().Y + GetThemeConstant("title_separation", ThemeType);

    private Vector2 TitleSize()
    {
        if (_title.Length == 0)
            return Vector2.Zero;
        Font font = GetThemeFont("font", "Label");
        int fontSize = GetThemeFontSize("title_font_size", ThemeType);
        return font.GetStringSize(_title, HorizontalAlignment.Left, -1, fontSize);
    }
}
