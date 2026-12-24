using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Экран магазина для лагеря (DESIGN.md, 9): ассортимент магазина, рюкзак героя, золото, покупка и продажа.
/// <para>
/// Это презентер (CLAUDE.md, «Интерфейс»). Модель — объекты Core из профиля героя: <see cref="HeroProfile.Shop"/>,
/// <see cref="HeroProfile.Wallet"/>, <see cref="HeroProfile.Backpack"/>, <see cref="HeroProfile.Equipment"/> (только для
/// сравнения в подсказке). Вид — сцена экрана: ячейки <see cref="ItemCell"/>, <see cref="GoldLabel"/>,
/// <see cref="ItemTooltip"/>, строка сообщения. По сигналам ячеек экран зовёт <see cref="Shop.TryBuy"/> и
/// <see cref="Shop.Sell"/>, по событиям модели (<see cref="Wallet.Changed"/>, <see cref="Backpack.Changed"/>,
/// <see cref="Shop.StockChanged"/>, <see cref="Equipment.SlotChanged"/>) перерисовывает ячейки. Цены считает Core.
/// </para>
/// <para>
/// Покупка — двойной щелчок по товару или перетаскивание товара на любую ячейку рюкзака. Продажа — двойной щелчок по
/// предмету рюкзака или перетаскивание его на любую ячейку магазина. Надетые предметы магазин не продаёт: их на этом
/// экране нет. Отказ покупки (<see cref="PurchaseResult"/>) экран пишет строкой сообщения, модель при этом не меняется.
/// </para>
/// <para>
/// Контракт для лагеря: модель приходит через <see cref="Setup"/>. <c>Session</c> экран не читает и не сохраняет,
/// ассортимент не обновляет: после покупки и продажи он шлёт <see cref="ItemBoughtEventHandler"/> и
/// <see cref="ItemSoldEventHandler"/>, а сохраняет и обновляет ассортимент корень лагеря.
/// </para>
/// </summary>
public partial class ShopScreen : Control
{
    /// <summary>Контейнер ячейки в её адресе (<see cref="ItemCell.Address"/>, X): ассортимент магазина.</summary>
    public const int StockContainer = 0;

    /// <summary>Контейнер ячейки в её адресе (X): рюкзак.</summary>
    public const int BackpackContainer = 1;

    /// <summary>Предмет куплен: золото списано, предмет в рюкзаке. Аргумент — цена покупки.</summary>
    [Signal]
    public delegate void ItemBoughtEventHandler(int price);

    /// <summary>Предмет продан: золото начислено, предмет ушёл из рюкзака. Аргумент — сколько золота получено.</summary>
    [Signal]
    public delegate void ItemSoldEventHandler(int price);

    [Export] private PackedScene _cellScene = null!;

    [ExportGroup("Узлы")]
    [Export] private GridContainer _stockGrid = null!;
    [Export] private GridContainer _backpackGrid = null!;
    [Export] private GoldLabel _gold = null!;
    [Export] private Label _backpackCount = null!;
    [Export] private Label _message = null!;
    [Export] private ItemTooltip _tooltip = null!;

    private readonly List<ItemCell> _stockCells = new();
    private readonly List<ItemCell> _backpackCells = new();

    private HeroProfile? _profile;
    private Shop? _shop;
    private IItemTextSource? _texts;

    // Подписан ли экран на события модели: подписка живёт, пока экран в дереве (CLAUDE.md, «Имена», правило 7).
    private bool _subscribed;

    // Ячейка под курсором: после изменения модели подсказка показывает то, что в ней теперь лежит.
    // Vector2I? — адрес, которого может не быть, как std::optional<Vector2I>.
    private Vector2I? _hovered;

    /// <summary>Текст строки сообщения: итог последней покупки или продажи. Для проверок скриптом.</summary>
    public string MessageText => _message.Text;

    /// <summary>
    /// Итог последней попытки покупки числом <see cref="PurchaseResult"/>; 0 — покупок не было. Для проверок скриптом.
    /// </summary>
    public int LastPurchaseResult { get; private set; }

    /// <summary>Подсказка экрана. Для проверок скриптом.</summary>
    public ItemTooltip Tooltip => _tooltip;

    /// <summary>Строка золота. Для проверок скриптом.</summary>
    public GoldLabel Gold => _gold;

    /// <summary>Сколько ячеек магазина на экране (= <see cref="ShopRules.StockSize"/>). Для проверок скриптом.</summary>
    public int StockCellCount => _stockCells.Count;

    /// <summary>
    /// Сколько ячеек рюкзака на экране: <see cref="Backpack.Capacity"/>, а у переполненного рюкзака — по числу предметов.
    /// Для проверок скриптом.
    /// </summary>
    public int BackpackCellCount => _backpackCells.Count;

    /// <summary>Ячейка магазина с номером <paramref name="index"/>; <c>null</c> — нет такой. Для проверок скриптом.</summary>
    public ItemCell? StockCell(int index) => index >= 0 && index < _stockCells.Count ? _stockCells[index] : null;

    /// <summary>Ячейка рюкзака с номером <paramref name="index"/>; <c>null</c> — нет такой. Для проверок скриптом.</summary>
    public ItemCell? BackpackCell(int index) => index >= 0 && index < _backpackCells.Count ? _backpackCells[index] : null;

    /// <summary>Цена покупки товара с номером <paramref name="index"/>; −1 — товара нет. Для проверок скриптом.</summary>
    public int StockPrice(int index) =>
        _shop is not null && index >= 0 && index < _shop.Stock.Count ? _shop.BuyPrice(_shop.Stock[index]) : -1;

    /// <summary>Цена продажи предмета рюкзака с номером <paramref name="index"/>; −1 — предмета нет. Для проверок скриптом.</summary>
    public int BackpackSellPrice(int index) =>
        _shop is not null && _profile is not null && index >= 0 && index < _profile.Backpack.Count
            ? _shop.SellPrice(_profile.Backpack.Items[index])
            : -1;

    /// <summary>
    /// Отдаёт экрану профиль героя: магазин, кошелёк, рюкзак и экипировка берутся из него, цены — из его магазина.
    /// Можно вызвать до входа в дерево и после; повторный вызов с другим профилем (после <c>Session.ProfileReplaced</c>)
    /// отписывается от старого и пересобирает ячейки.
    /// </summary>
    /// <param name="profile">Профиль героя. У него должен быть магазин (<see cref="HeroProfile.Shop"/>).</param>
    /// <param name="texts">Названия баз и бонусов для подсказки и значки предметов; <c>null</c> — вместо названий Id, вместо значков буквы.</param>
    /// <exception cref="ArgumentNullException">Профиль равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">У профиля нет магазина.</exception>
    public void Setup(HeroProfile profile, IItemTextSource? texts = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Shop is null)
            throw new ArgumentException("У профиля нет магазина: в правилах профиля не заданы ShopRules и PriceRules.", nameof(profile));

        Unsubscribe();
        _profile = profile;
        _shop = profile.Shop;
        _texts = texts;
        _hovered = null;
        LastPurchaseResult = 0;
        if (IsNodeReady())
        {
            _tooltip.Setup(_texts);
            _message.Text = "";
            BuildCells();
            if (IsInsideTree())
                Subscribe();
            Refresh();
        }
    }

    public override void _Ready()
    {
        _tooltip.Setup(_texts);
        _message.Text = "";
        BuildCells();
        Subscribe();
        Refresh();
    }

    public override void _EnterTree()
    {
        // Первый вход: ячеек ещё нет, подписку сделает _Ready. Повторный вход (экран убрали и вернули) — здесь.
        if (!IsNodeReady())
            return;
        Subscribe();
        Refresh();
    }

    public override void _ExitTree()
    {
        Unsubscribe();
        _hovered = null;
        _tooltip.Hide();
    }

    /// <summary>
    /// Покупает товар с номером <paramref name="index"/>, как двойной щелчок по нему. Возвращает итог числом
    /// <see cref="PurchaseResult"/>; 0 — товара с таким номером нет или экран без модели.
    /// </summary>
    public int BuyAt(int index)
    {
        if (_shop is null || _profile is null || index < 0 || index >= _shop.Stock.Count)
            return 0;
        return (int)Buy(_shop.Stock[index]);
    }

    /// <summary>Продаёт предмет рюкзака с номером <paramref name="index"/>, как двойной щелчок по нему.</summary>
    /// <returns><c>true</c> — продан.</returns>
    public bool SellAt(int index)
    {
        if (_shop is null || _profile is null || index < 0 || index >= _profile.Backpack.Count)
            return false;
        return Sell(_profile.Backpack.Items[index]);
    }

    /// <summary>
    /// Показывает подсказку предмета по адресу рядом с его ячейкой: у товара цена покупки, у предмета рюкзака цена
    /// продажи; у обоих сравнение с надетым. Пустая ячейка подсказку прячет. Так же работает наведение мыши.
    /// </summary>
    public void ShowTooltipFor(Vector2I address)
    {
        if (_shop is null || _profile is null || ModelItem(address) is not { } item || CellAt(address) is not { } cell)
        {
            _tooltip.Hide();
            _gold.Short = false;
            return;
        }

        bool inStock = address.X == StockContainer;
        int price = inStock ? _shop.BuyPrice(item) : _shop.SellPrice(item);
        ItemComparison comparison = ItemComparison.Compare(item, _profile.Equipment.Get(ComparisonSlot(item)));
        _tooltip.ShowFor(item, comparison, price, inStock ? "Покупка" : "Продажа");
        _tooltip.PlaceNear(cell.GetGlobalRect());
        // Золото красное, пока под курсором товар, на который его не хватает.
        _gold.Short = inStock && !_profile.Wallet.CanAfford(price);
    }

    private PurchaseResult Buy(ItemInstance item)
    {
        // Профиль и магазин проверены вызывающим; ! снимает предупреждение компилятора.
        Shop shop = _shop!;
        HeroProfile profile = _profile!;
        int price = shop.BuyPrice(item);
        PurchaseResult result = shop.TryBuy(item, profile.Wallet, profile.Backpack);
        LastPurchaseResult = (int)result;

        bool ok = result == PurchaseResult.Bought;
        ShowMessage(result switch
        {
            PurchaseResult.Bought => $"Куплено: {Describe(item)} за {ItemTextFormat.Gold(price)}.",
            PurchaseResult.NotEnoughGold =>
                $"Не хватает золота: {Describe(item)} стоит {ItemTextFormat.Gold(price)}, а есть {ItemTextFormat.Gold(profile.Wallet.Amount)}.",
            PurchaseResult.BackpackFull => "Рюкзак полон: продайте что-нибудь, чтобы освободить место.",
            PurchaseResult.NotInStock => "Этого товара уже нет в магазине.",
            _ => $"Покупка не удалась: {result}.",
        }, ok);

        if (ok)
            EmitSignal(SignalName.ItemBought, price);
        return result;
    }

    private bool Sell(ItemInstance item)
    {
        Shop shop = _shop!;
        HeroProfile profile = _profile!;
        int price = shop.SellPrice(item);
        if (!shop.Sell(item, profile.Wallet, profile.Backpack))
        {
            ShowMessage($"Продать не удалось: {Describe(item)} нет в рюкзаке.", false);
            return false;
        }

        ShowMessage($"Продано: {Describe(item)} за {ItemTextFormat.Gold(price)}.", true);
        EmitSignal(SignalName.ItemSold, price);
        return true;
    }

    private void ShowMessage(string text, bool ok)
    {
        _message.Text = text;
        // Цвета «лучше» и «хуже» из темы: успех зелёный, отказ красный.
        _message.AddThemeColorOverride("font_color", UiColors.Delta(this, ok ? 1 : -1));
    }

    // Ячейки по числу мест в модели: StockSize товаров и Capacity рюкзака. Пересобираются при новом профиле.
    private void BuildCells()
    {
        ClearCells(_stockGrid, _stockCells);
        ClearCells(_backpackGrid, _backpackCells);
        if (_shop is null || _profile is null)
            return;

        for (int i = 0; i < _shop.Rules.StockSize; i++)
        {
            ItemCell cell = AddCell(_stockGrid, new Vector2I(StockContainer, i));
            // Пустой товар бывает только после покупки: обновление заполняет все места.
            cell.EmptyHint = "Продано";
            // Правило экрана, а не ячейки: на магазин бросают только предметы рюкзака — это продажа.
            cell.DropFilter = drag => IsOwnDrag(drag, BackpackContainer);
            _stockCells.Add(cell);
        }

        for (int i = 0; i < _profile.Backpack.Capacity; i++)
            AddBackpackCell();
    }

    private void AddBackpackCell()
    {
        ItemCell cell = AddCell(_backpackGrid, new Vector2I(BackpackContainer, _backpackCells.Count));
        // В рюкзак — только товары магазина: это покупка. Порядок внутри рюкзака здесь не меняется.
        cell.DropFilter = drag => IsOwnDrag(drag, StockContainer);
        _backpackCells.Add(cell);
    }

    private ItemCell AddCell(Container parent, Vector2I address)
    {
        var cell = _cellScene.Instantiate<ItemCell>();
        cell.Address = address;
        parent.AddChild(cell);
        // Ячейки — дети экрана и живут не дольше его: отписка не нужна.
        cell.DoubleClicked += OnCellDoubleClicked;
        cell.Dropped += OnCellDropped;
        cell.HoverStarted += OnCellHoverStarted;
        cell.HoverEnded += OnCellHoverEnded;
        return cell;
    }

    // RemoveChild сразу, а QueueFree удалит в конце кадра: иначе старые ячейки ещё стояли бы в сетке.
    private static void ClearCells(Container grid, List<ItemCell> cells)
    {
        foreach (ItemCell cell in cells)
        {
            grid.RemoveChild(cell);
            cell.QueueFree();
        }

        cells.Clear();
    }

    // Профиль живёт в Session дольше экрана: подписки Core снимаются в _ExitTree, иначе события профиля
    // вызывали бы удалённый экран.
    private void Subscribe()
    {
        if (_subscribed || _profile is null || _shop is null)
            return;

        _profile.Wallet.Changed += OnGoldChanged;
        _profile.Backpack.Changed += Refresh;
        _profile.Equipment.SlotChanged += OnEquipmentChanged;
        _profile.ClassChanged += OnClassChanged;
        _shop.StockChanged += Refresh;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _profile is null || _shop is null)
            return;

        _profile.Wallet.Changed -= OnGoldChanged;
        _profile.Backpack.Changed -= Refresh;
        _profile.Equipment.SlotChanged -= OnEquipmentChanged;
        _profile.ClassChanged -= OnClassChanged;
        _shop.StockChanged -= Refresh;
        _subscribed = false;
    }

    private void OnGoldChanged(int amount) => Refresh();

    private void OnEquipmentChanged(EquipSlot slot, ItemInstance? item) => Refresh();

    // Класс влияет на подсветку чужих предметов в подсказке. Ассортимент при смене класса не обновляется:
    // класс берётся на момент обновления (DESIGN.md, 6.6), а обновление — после захода.
    private void OnClassChanged(HeroClass heroClass) => Refresh();

    private void OnCellDoubleClicked(Variant address)
    {
        Vector2I clicked = address.AsVector2I();
        if (ModelItem(clicked) is not { } item)
            return;

        _tooltip.Hide();
        if (clicked.X == StockContainer)
            Buy(item);
        else if (clicked.X == BackpackContainer)
            Sell(item);
    }

    // Перенос по сигналу ячейки-цели: из магазина в рюкзак — покупка, из рюкзака в магазин — продажа.
    private void OnCellDropped(Variant fromVariant, Variant toVariant)
    {
        Vector2I from = fromVariant.AsVector2I();
        Vector2I to = toVariant.AsVector2I();
        _tooltip.Hide();

        if (ModelItem(from) is not { } item)
        {
            ShowMessage("Этого предмета уже нет на прежнем месте.", false);
            return;
        }

        if (from.X == StockContainer && to.X == BackpackContainer)
            Buy(item);
        else if (from.X == BackpackContainer && to.X == StockContainer)
            Sell(item);
    }

    private void OnCellHoverStarted(Variant address)
    {
        _hovered = address.AsVector2I();
        // Пока тащат предмет, подсказка закрывала бы ячейки, на которые его можно бросить.
        if (GetViewport().GuiIsDragging())
            _tooltip.Hide();
        else
            ShowTooltipFor(_hovered.Value);
    }

    private void OnCellHoverEnded(Variant address)
    {
        if (_hovered == address.AsVector2I())
            _hovered = null;
        _tooltip.Hide();
        _gold.Short = false;
    }

    // Значок предмета от поставщика: свой у именного, иначе значок базы. Без поставщика или значка ячейка покажет букву.
    private Texture2D? IconOf(ItemInstance? item) => item is null ? null : _texts?.Icon(item);

    // Перерисовка целиком: ячеек меньше тридцати, а одно место для всех случаев проще держать верным.
    private void Refresh()
    {
        if (!IsNodeReady() || _profile is null || _shop is null)
            return;

        for (int i = 0; i < _stockCells.Count; i++)
        {
            ItemInstance? item = i < _shop.Stock.Count ? _shop.Stock[i] : null;
            _stockCells[i].ShowItem(item, IconOf(item));
        }

        Backpack backpack = _profile.Backpack;
        // Рюкзак после загрузки старого сохранения может быть переполнен: лишние предметы видны, их можно продать.
        while (_backpackCells.Count < backpack.Count)
            AddBackpackCell();
        for (int i = 0; i < _backpackCells.Count; i++)
        {
            ItemInstance? item = i < backpack.Count ? backpack.Items[i] : null;
            _backpackCells[i].ShowItem(item, IconOf(item));
        }
        _tooltip.HeroClass = _profile.Class;

        _gold.Amount = _profile.Wallet.Amount;
        _backpackCount.Text = $"{backpack.Count} / {backpack.Capacity}";

        // Под курсором мог смениться предмет (куплен, продан, ячейки сдвинулись): подсказка не должна устаревать.
        // Вне дерева вьюпорта нет: экран, убранный из дерева, подсказку не показывает.
        if (_hovered is { } hovered && IsInsideTree() && !GetViewport().GuiIsDragging())
            ShowTooltipFor(hovered);
        else
        {
            _tooltip.Hide();
            _gold.Short = false;
        }
    }

    private ItemCell? CellAt(Vector2I address) => address.X switch
    {
        StockContainer => StockCell(address.Y),
        BackpackContainer => BackpackCell(address.Y),
        _ => null,
    };

    /// <summary>
    /// Перетаскивание начато в ячейке этого экрана из панели <paramref name="container"/>, и предмет по адресу
    /// источника в модели — тот же объект, что тащат. Адреса у разных экранов пересекаются (у экрана экипировки
    /// контейнер 0 — места экипировки), поэтому одного адреса мало: чужая ячейка с адресом (0, 4) иначе купила бы
    /// пятый товар. Сверка предмета по ссылке ловит и модель, изменившуюся во время перетаскивания.
    /// </summary>
    private bool IsOwnDrag(ItemDragData drag, int container)
    {
        List<ItemCell> cells = container == StockContainer ? _stockCells : _backpackCells;
        if (drag.Source is not { } source || !cells.Contains(source))
            return false;

        Vector2I from = drag.From.AsVector2I();
        return from.X == container && ReferenceEquals(ModelItem(from), drag.Item);
    }

    // Предмет по адресу — из модели, а не из ячейки: ячейка только показывает.
    private ItemInstance? ModelItem(Vector2I address)
    {
        if (_shop is null || _profile is null || address.Y < 0)
            return null;

        return address.X switch
        {
            StockContainer when address.Y < _shop.Stock.Count => _shop.Stock[address.Y],
            BackpackContainer when address.Y < _profile.Backpack.Count => _profile.Backpack.Items[address.Y],
            _ => null,
        };
    }

    // С каким надетым сравнивать: у оружия — с тем, что в руках, у остального — с единственным своим местом.
    private EquipSlot ComparisonSlot(ItemInstance item) =>
        item.Slot == ItemSlot.Weapon
            ? _profile!.Equipment.ActiveWeapon
            : Enum.GetValues<EquipSlot>().First(slot => slot.Accepts(item.Slot));

    private string Describe(ItemInstance item) =>
        $"{ItemTextFormat.ItemName(item, _texts)} ({ItemTextFormat.RarityName(item.Rarity)}, ур. {item.Level})";
}
