using Game.Core.Items;
using Godot;

namespace Game.Shared;

/// <summary>
/// Подсказка предмета: значок в углу, название цветом редкости (у именного — цветом «именной» и строкой «Именной» под редкостью),
/// тип, редкость и уровень, главные свойства, бонусы, цена
/// и сравнение с надетым. Бонусы и в описании, и в сравнении идут под подзаголовком «Бонусы», отдельно от главных свойств. Виджет: только показывает то, что ему передали, и ничего не считает сам —
/// цену считает экран (<c>PriceRules</c>), сравнение — Core (<see cref="ItemComparison"/>).
/// <para>
/// Одна подсказка на экран: экран ставит её в свою сцену, подключает поставщика названий (<see cref="Setup"/>)
/// и по сигналу наведения ячейки (<see cref="ItemCell.HoverStartedEventHandler"/>) зовёт <see cref="ShowFor"/>
/// и <see cref="PlaceNear"/>, по <see cref="ItemCell.HoverEndedEventHandler"/> — <c>Hide()</c>.
/// Подсказка стоит поверх всего (<c>top_level</c>), мышь её не замечает (<c>mouse_filter = Ignore</c>).
/// </para>
/// </summary>
public partial class ItemTooltip : PanelContainer
{
    /// <summary>Значок предмета в правом верхнем углу: от поставщика (<see cref="IItemTextSource.Icon"/>). Нет значка — скрыт.</summary>
    [Export] private TextureRect _icon = null!;

    [Export] private Label _name = null!;
    [Export] private Label _info = null!;

    /// <summary>Строка «Именной» под типом и редкостью: видна только у именного предмета.</summary>
    [Export] private Label _named = null!;

    /// <summary>
    /// Строка класса героя (DESIGN.md, 6.6): видна только у оружия и щита. Чужой класс — цветом «хуже».
    /// Текст — формат <see cref="_heroClassFormat"/>, {0} — название класса.
    /// </summary>
    [Export] private Label _heroClass = null!;
    [Export] private string _heroClassFormat = "";
    [Export] private Container _properties = null!;
    [Export] private Label _affixesTitle = null!;
    [Export] private Container _affixes = null!;
    [Export] private StatRow _price = null!;
    [Export] private Control _compare = null!;
    [Export] private Label _compareTitle = null!;
    [Export] private Container _compareRows = null!;
    [Export] private Label _compareStatsTitle = null!;
    [Export] private Container _compareStats = null!;

    /// <summary>Сцена строки свойства, бонуса и сравнения (<c>stat_row.tscn</c>).</summary>
    [Export] private PackedScene _rowScene = null!;

    /// <summary>Отступ от ячейки, рядом с которой стоит подсказка, px.</summary>
    [Export] private float _gap = 8f;

    private IItemTextSource? _texts;

    /// <summary>Какой предмет показан; <c>null</c> — ещё ни одного. Только для чтения.</summary>
    public ItemInstance? Item { get; private set; }

    /// <summary>Подключает поставщика названий баз и бонусов. Без него вместо названий видны Id.</summary>
    public void Setup(IItemTextSource? texts) => _texts = texts;

    /// <summary>
    /// Класс героя, для которого показывается подсказка: предмет другого класса подсвечивается. Ставит экран
    /// (по профилю и по <c>HeroProfile.ClassChanged</c>). <see cref="HeroClassId.None"/> — без подсветки.
    /// </summary>
    public string HeroClass { get; set; } = HeroClassId.None;

    /// <summary>Текст строки класса; пусто — строки нет. Для проверок скриптом.</summary>
    public string HeroClassText => _heroClass.Visible ? _heroClass.Text : "";

    /// <summary>
    /// Заполняет подсказку и показывает её. Место на экране задаёт <see cref="PlaceNear"/>.
    /// </summary>
    /// <param name="item">Предмет.</param>
    /// <param name="comparison">Сравнение этого предмета с надетым; <c>null</c> — блока сравнения нет.</param>
    /// <param name="price">Цена; <c>null</c> — строки цены нет.</param>
    /// <param name="priceCaption">Подпись цены: «Цена», «Продажа».</param>
    public void ShowFor(ItemInstance item, ItemComparison? comparison = null, int? price = null, string priceCaption = "Цена")
    {
        Item = item;
        _name.Text = ItemTextFormat.ItemName(item, _texts);
        _name.AddThemeColorOverride("font_color", UiColors.OfItem(this, item));
        _info.Text = ItemTextFormat.ItemInfo(item);
        _icon.Texture = _texts?.Icon(item);
        _icon.Visible = _icon.Texture != null;
        _icon.SelfModulate = UiColors.IconTint(this, item);
        _named.Visible = item.IsNamed;
        _named.Text = ItemTextFormat.NamedCaption;
        _named.AddThemeColorOverride("font_color", UiColors.Named(this));
        ShowHeroClass(item);

        Clear(_properties);
        foreach (ItemProperty property in item.Slot.MainProperties())
            AddRow(_properties, ItemTextFormat.PropertyName(property), ItemTextFormat.PropertyValue(property, item.ValueOf(property)));

        Clear(_affixes);
        foreach (AffixRoll affix in item.Affixes)
            AddRow(_affixes, ItemTextFormat.AffixName(affix, _texts), ItemTextFormat.StatBonus(affix.Stat, affix.Kind, affix.Value));
        // Бонус может менять ту же характеристику, что главное свойство (броня 4 и бонус «Броня +3»):
        // подзаголовок «Бонусы» отделяет одно от другого.
        _affixes.Visible = item.Affixes.Count > 0;
        _affixesTitle.Visible = _affixes.Visible;

        _price.Visible = price is not null;
        if (price is { } amount)
            _price.Set(priceCaption, ItemTextFormat.Gold(amount), UiColors.Gold(this));

        ShowComparison(comparison);

        Show();
        // Строки только что заменены: размер панели пересчитывается по новому содержимому сразу, а не в следующем кадре.
        ResetSize();
    }

    /// <summary>
    /// Ставит подсказку рядом с прямоугольником (обычно <c>cell.GetGlobalRect()</c>): справа, а если не влезает — слева;
    /// по вертикали вровень с верхом и внутри окна.
    /// </summary>
    public void PlaceNear(Rect2 anchor)
    {
        Rect2 screen = GetViewportRect();
        Vector2 size = Size;
        float x = anchor.End.X + _gap;
        if (x + size.X > screen.End.X)
            x = anchor.Position.X - _gap - size.X;
        float y = anchor.Position.Y;
        // Clamp — как std::clamp: верх не выше окна, низ не ниже.
        x = Mathf.Clamp(x, screen.Position.X, Mathf.Max(screen.Position.X, screen.End.X - size.X));
        y = Mathf.Clamp(y, screen.Position.Y, Mathf.Max(screen.Position.Y, screen.End.Y - size.Y));
        GlobalPosition = new Vector2(x, y);
    }

    public override void _Ready()
    {
        // Подсказка появляется только по ShowFor.
        Hide();
    }

    // Класс есть только у оружия и щита. Свой — обычным цветом подписи, чужой — цветом «хуже».
    private void ShowHeroClass(ItemInstance item)
    {
        _heroClass.Visible = item.HeroClass != HeroClassId.None;
        if (!_heroClass.Visible)
            return;

        _heroClass.Text = string.Format(_heroClassFormat, ItemTextFormat.ClassName(item.HeroClass, _texts));
        if (HeroClass != HeroClassId.None && item.HeroClass != HeroClass)
            _heroClass.AddThemeColorOverride("font_color", UiColors.Delta(this, -1));
        else
            _heroClass.RemoveThemeColorOverride("font_color");
    }

    private void ShowComparison(ItemComparison? comparison)
    {
        Clear(_compareRows);
        Clear(_compareStats);
        _compare.Visible = comparison is not null;
        if (comparison is null)
            return;

        _compareTitle.Text = comparison.Equipped is { } equipped
            ? $"Против надетого: {ItemTextFormat.ItemName(equipped, _texts)}"
            : "Против надетого: место пусто";

        foreach (PropertyDelta delta in comparison.Properties)
        {
            int sign = ItemTextFormat.PropertyDeltaSign(delta.Delta);
            AddRow(_compareRows, ItemTextFormat.PropertyName(delta.Property),
                ItemTextFormat.PropertyDelta(delta.Property, delta.Delta), UiColors.Delta(this, sign));
        }

        foreach (StatDelta delta in comparison.Stats)
        {
            int sign = ItemTextFormat.StatBonusSign(delta.Stat, delta.Kind, delta.Delta);
            AddRow(_compareStats, ItemTextFormat.StatName(delta.Stat),
                ItemTextFormat.StatBonus(delta.Stat, delta.Kind, delta.Delta), UiColors.Delta(this, sign));
        }

        // Как в описании предмета: главные свойства сверху, бонусы под своим подзаголовком.
        _compareRows.Visible = comparison.Properties.Count > 0;
        _compareStats.Visible = comparison.Stats.Count > 0;
        _compareStatsTitle.Visible = _compareStats.Visible;
    }

    private void AddRow(Container box, string caption, string value, Color? color = null)
    {
        var row = _rowScene.Instantiate<StatRow>();
        row.Set(caption, value, color);
        box.AddChild(row);
    }

    // RemoveChild сразу, а QueueFree удалит в конце кадра: иначе старые строки ещё входили бы в размер панели.
    private static void Clear(Container box)
    {
        foreach (Node child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }
}
