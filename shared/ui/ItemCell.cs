using System;
using Game.Core.Items;
using Godot;

namespace Game.Shared;

/// <summary>
/// Ячейка предмета: рюкзак, снаряжение, магазин. Виджет (CLAUDE.md, «Интерфейс», правила 3 и 5): показывает предмет
/// и сообщает о действиях игрока сигналами, модель не меняет и предметы у себя не переставляет.
/// <para>
/// Показывает: значок, подкрашенный цветом предмета (<see cref="UiColors.IconTint"/>; без значка — букву по типу,
/// <see cref="ItemTextFormat.SlotLetter"/>), рамку цвета редкости (<see cref="UiColors"/>; у именного предмета — цвет
/// «именной»), уровень в правом нижнем углу поверх значка (белый с чёрной обводкой). Пустая ячейка — серая рамка и подпись <see cref="EmptyHint"/>
/// («Шлем» у места снаряжения). Ещё два состояния задаёт экран: выделение (<see cref="Selected"/>) и недоступность
/// (<see cref="Disabled"/>: затемнена, не нажимается, не отдаёт и не принимает перетаскивание; наведение работает).
/// </para>
/// <para>
/// <see cref="Address"/> — «адрес» ячейки, который задаёт экран (например, контейнер и номер). Для ячейки он
/// непрозрачен: она только возвращает его в сигналах. Перетаскивание — средствами Godot: данные — <see cref="ItemDragData"/>,
/// при отпускании над другой ячейкой та шлёт <see cref="DroppedEventHandler"/> с адресами источника и цели.
/// Что значит перенос, решает экран: он вызывает модель (<c>ItemTransfer</c>) и перерисовывает ячейки.
/// </para>
/// </summary>
public partial class ItemCell : PanelContainer
{
    /// <summary>
    /// Щелчок левой кнопкой по доступной ячейке, пустой или с предметом: кнопку нажали и отпустили над этой ячейкой,
    /// и перетаскивание не началось. Второй щелчок двойного щелчка <c>Clicked</c> не даёт, вместо него <see cref="DoubleClickedEventHandler"/>.
    /// </summary>
    [Signal] public delegate void ClickedEventHandler(Variant address);

    /// <summary>Двойной щелчок левой кнопкой по доступной ячейке. Приходит после <c>Clicked</c> первого щелчка.</summary>
    [Signal] public delegate void DoubleClickedEventHandler(Variant address);

    /// <summary>На эту ячейку отпустили предмет из ячейки <paramref name="from"/>. Шлёт ячейка-цель.</summary>
    [Signal] public delegate void DroppedEventHandler(Variant from, Variant to);

    /// <summary>Курсор вошёл в ячейку: экран может показать подсказку.</summary>
    [Signal] public delegate void HoverStartedEventHandler(Variant address);

    /// <summary>Курсор вышел из ячейки.</summary>
    [Signal] public delegate void HoverEndedEventHandler(Variant address);

    [Export] private TextureRect _icon = null!;
    [Export] private Label _letter = null!;
    [Export] private Label _level = null!;
    [Export] private Label _emptyHint = null!;
    [Export] private Control _selection = null!;
    [Export] private Control _shade = null!;

    private ItemInstance? _item;
    private Texture2D? _iconTexture;
    private string _emptyHintText = "";
    private bool _selected;
    private bool _disabled;

    // Кнопку нажали над этой ячейкой обычным (не двойным) нажатием, и перетаскивание с тех пор не начиналось:
    // отпускание над ячейкой будет щелчком.
    private bool _clickArmed;

    // Своя копия рамки из темы: у каждой ячейки свой цвет, а ресурс темы общий для всех (CLAUDE.md, «Данные», п. 3).
    private StyleBoxFlat? _frame;

    /// <summary>Адрес ячейки, который задаёт экран. Ячейка его не читает, только отдаёт в сигналах и данных перетаскивания.</summary>
    // Variant — значение любого типа движка (число, вектор, строка, объект), как std::variant или QVariant.
    public Variant Address { get; set; }

    /// <summary>Предмет в ячейке; <c>null</c> — пусто. Только для чтения: ячейка его не меняет.</summary>
    public ItemInstance? Item => _item;

    /// <summary>Есть ли предмет. Для проверок скриптом: <see cref="Item"/> из GDScript не виден.</summary>
    public bool HasItem => _item != null;

    /// <summary>Текущий цвет рамки: цвет редкости (у именного — цвет «именной») или цвет пустой ячейки. Для проверок скриптом.</summary>
    public Color BorderColor => _frame?.BorderColor ?? Colors.Transparent;

    /// <summary>Подпись пустой ячейки («Шлем»). Пустая строка — без подписи.</summary>
    public string EmptyHint
    {
        get => _emptyHintText;
        set
        {
            _emptyHintText = value;
            Refresh();
        }
    }

    /// <summary>Выделена ли ячейка (рамка выделения). Задаёт экран, сама ячейка выделение не переключает.</summary>
    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            Refresh();
        }
    }

    /// <summary>Недоступна ли ячейка: затемнена, не нажимается, не отдаёт и не принимает перетаскивание.</summary>
    public bool Disabled
    {
        get => _disabled;
        set
        {
            _disabled = value;
            Refresh();
        }
    }

    /// <summary>
    /// Дополнительное условие экрана для приёма перетаскивания (например, подходит ли тип предмета к месту).
    /// Курсор над ячейкой, которая не примет предмет, показывает запрет. <c>null</c> — принимать всё.
    /// Само условие — правило экрана: ячейка только спрашивает его.
    /// </summary>
    // Func<ItemDragData, bool> — делегат «функция от данных, возвращает bool», как std::function<bool(const ItemDragData&)>.
    public Func<ItemDragData, bool>? DropFilter { get; set; }

    /// <summary>Показывает предмет (или пустую ячейку при <c>null</c>). Можно звать до добавления в дерево.</summary>
    /// <param name="icon">
    /// Значок (обычно <c>IItemTextSource.Icon</c>): белый рисунок на прозрачном фоне, ячейка подкрашивает его сама.
    /// Без него — буква по типу предмета.
    /// </param>
    public void ShowItem(ItemInstance? item, Texture2D? icon = null)
    {
        _item = item;
        _iconTexture = item == null ? null : icon;
        Refresh();
    }

    public override void _Ready()
    {
        // Рамка темы (тип ItemCell) копируется один раз: дальше ячейка меняет только цвет своей копии.
        if (GetThemeStylebox("panel").Duplicate() is StyleBoxFlat frame)
        {
            _frame = frame;
            AddThemeStyleboxOverride("panel", _frame);
        }

        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
        Refresh();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_disabled)
            return;

        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
            return;

        if (button.Pressed)
        {
            // Нажатие только «взводит» щелчок: если дальше начнётся перетаскивание, щелчка не будет.
            _clickArmed = !button.DoubleClick;
            if (button.DoubleClick)
                EmitSignal(SignalName.DoubleClicked, Address);
        }
        else
        {
            // Отпускание приходит той ячейке, где кнопку нажали, даже если курсор уже ушёл: проверяем, что он над ней.
            bool inside = new Rect2(Vector2.Zero, Size).HasPoint(button.Position);
            if (_clickArmed && inside)
                EmitSignal(SignalName.Clicked, Address);
            _clickArmed = false;
        }

        AcceptEvent();
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (_disabled || _item == null)
            return default; // пустой Variant: перетаскивание не начинается

        _clickArmed = false; // это перетаскивание, а не щелчок
        SetDragPreview(MakePreview());
        return new ItemDragData(Address, _item, this);
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        if (_disabled || data.VariantType != Variant.Type.Object || data.AsGodotObject() is not ItemDragData drag)
            return false;
        if (drag.Source == this)
            return false;
        return DropFilter?.Invoke(drag) ?? true;
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        // Godot зовёт _DropData, только если _CanDropData вернул true: данные здесь уже проверены.
        if (data.AsGodotObject() is ItemDragData drag)
            EmitSignal(SignalName.Dropped, drag.From, Address);
    }

    private void OnMouseEntered() => EmitSignal(SignalName.HoverStarted, Address);

    private void OnMouseExited() => EmitSignal(SignalName.HoverEnded, Address);

    public override void _Notification(int what)
    {
        // Перетаскивание, начатое любой ячейкой, отменяет взведённый щелчок и у этой.
        if (what == NotificationDragBegin)
            _clickArmed = false;
    }

    // Состояние → узлы. Свойства могут меняться до _Ready (экран настраивает ячейку сразу после Instantiate),
    // тогда картинку соберёт сам _Ready.
    private void Refresh()
    {
        if (!IsNodeReady())
            return;

        bool hasItem = _item != null;
        _icon.Texture = _iconTexture;
        _icon.Visible = hasItem && _iconTexture != null;
        _icon.SelfModulate = hasItem ? UiColors.IconTint(this, _item!) : Colors.White;
        _letter.Visible = hasItem && _iconTexture == null;
        _letter.Text = hasItem ? ItemTextFormat.SlotLetter(_item!) : "";
        _level.Visible = hasItem;
        _level.Text = hasItem ? _item!.Level.ToString() : "";
        _emptyHint.Visible = !hasItem && _emptyHintText.Length > 0;
        _emptyHint.Text = _emptyHintText;
        _selection.Visible = _selected;
        _shade.Visible = _disabled;
        MouseDefaultCursorShape = _disabled ? CursorShape.Forbidden : CursorShape.Arrow;

        if (_frame != null)
            _frame.BorderColor = hasItem ? UiColors.OfItem(this, _item!) : UiColors.EmptyBorder(this);
    }

    // Превью под курсором — такая же ячейка с тем же предметом, полупрозрачная. Godot ставит превью левым верхним
    // углом в курсор, поэтому ячейка сдвинута внутри пустого держателя на половину размера.
    private Control MakePreview()
    {
        var holder = new Control { MouseFilter = MouseFilterEnum.Ignore };
        Control copy;
        if (!string.IsNullOrEmpty(SceneFilePath) && GD.Load<PackedScene>(SceneFilePath).Instantiate() is ItemCell cell)
        {
            cell.ShowItem(_item, _iconTexture);
            copy = cell;
        }
        else
        {
            copy = new ColorRect { Color = new Color(1f, 1f, 1f, 0.3f) };
        }

        copy.MouseFilter = MouseFilterEnum.Ignore;
        copy.Size = Size;
        copy.Position = -Size / 2f;
        copy.Modulate = new Color(1f, 1f, 1f, 0.75f);
        holder.AddChild(copy);
        return holder;
    }
}
