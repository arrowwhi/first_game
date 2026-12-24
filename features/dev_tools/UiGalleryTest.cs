using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Галерея общих виджетов интерфейса (shared/ui) и образец их подключения для экранов лагеря. Это презентер
/// (CLAUDE.md, «Интерфейс»): держит модель — рюкзак, экипировку, характеристики и кошелёк из Core, —
/// по сигналам ячеек зовёт <see cref="ItemTransfer"/>, а по событиям модели перерисовывает ячейки.
/// <para>
/// Адрес ячейки — <see cref="Vector2I"/>: X — контейнер (<see cref="EquipmentContainer"/>, <see cref="BackpackContainer"/>,
/// <see cref="DemoContainer"/>), Y — номер ячейки рюкзака или число <see cref="EquipSlot"/>.
/// Предметы собирает <see cref="ItemGenerator"/> с фиксированным зерном по настоящим данным data/items/.
/// </para>
/// В игру не входит. Запуск: godot-mono --path . res://features/dev_tools/ui_gallery_test.tscn
/// </summary>
public partial class UiGalleryTest : Control
{
    public const int EquipmentContainer = 0;
    public const int BackpackContainer = 1;
    public const int DemoContainer = 2;

    // Какие характеристики показывает столбец снаряжения: то, что меняют предметы из data/items/.
    private static readonly StatId[] ShownStats =
    [
        StatId.Strength, StatId.Agility, StatId.Intelligence, StatId.Endurance, StatId.MaxHealth, StatId.MaxMana,
        StatId.Armor, StatId.MoveSpeed, StatId.AttackSpeed, StatId.CritChance, StatId.ShieldDurability,
    ];

    [Export] private ItemDatabaseDef _database = null!;
    [Export] private StatRulesDef _heroStatRules = null!;
    [Export] private PackedScene _cellScene = null!;
    [Export] private PackedScene _statRowScene = null!;

    [ExportGroup("Узлы")]
    [Export] private GridContainer _equipmentGrid = null!;
    [Export] private GridContainer _backpackGrid = null!;
    [Export] private Container _statsBox = null!;
    [Export] private GoldLabel _gold = null!;
    [Export] private Button _addItemButton = null!;
    [Export] private Button _sellButton = null!;
    [Export] private Label _status = null!;
    [Export] private ItemTooltip _tooltip = null!;
    [Export] private ItemCell _demoEmpty = null!;
    [Export] private ItemCell _demoSelected = null!;
    [Export] private ItemCell _demoDisabled = null!;
    [Export] private ItemCell _demoDisabledEmpty = null!;

    [ExportGroup("Модель")]
    [Export] private int _seed = 2026;

    /// <summary>Сколько предметов положить в рюкзак при запуске (вместимость — 20).</summary>
    [Export] private int _startItems = 16;

    /// <summary>Наибольший уровень предметов галереи.</summary>
    [Export] private int _maxLevel = 5;

    /// <summary>База каждой основной характеристики героя: чтобы итоги в столбце были похожи на игровые.</summary>
    [Export] private float _primaryBase = 5f;

    [Export] private int _startGold = 1250;

    // Числа цен — черновик из заметки «Магазин и цены»: своего ресурса у PriceRules ещё нет.
    [ExportGroup("Цены (черновик)")]
    [Export] private int _basePrice = 100;
    [Export] private float _priceLevelGrowth = 0.5f;
    [Export] private float _commonPrice = 1f;
    [Export] private float _uncommonPrice = 1.5f;
    [Export] private float _rarePrice = 2.5f;
    [Export] private float _epicPrice = 4f;
    [Export] private float _sellFraction = 0.25f;

    /// <summary>Размер ассортимента магазина. Ассортимента в галерее нет: магазин нужен только для продажи.</summary>
    [Export] private int _shopStockSize = 6;

    private readonly Dictionary<EquipSlot, ItemCell> _equipmentCells = new();
    private readonly List<ItemCell> _backpackCells = new();
    private readonly Dictionary<StatId, StatRow> _statRows = new();
    private readonly Dictionary<ItemCell, ItemInstance?> _demoItems = new();

    private StatBlock _stats = null!;
    private Equipment _equipment = null!;
    private Backpack _backpack = null!;
    private Wallet _wallet = null!;
    private Shop _shop = null!;
    private ItemDatabaseTexts _texts = null!;
    private Random _rng = null!;

    // Vector2I? — адрес, которого может не быть, как std::optional<Vector2I>.
    private Vector2I? _selected;

    // Ячейка под курсором: после изменения модели подсказка показывает то, что в ней теперь лежит.
    private Vector2I? _hovered;

    /// <summary>Итог последнего действия, как в строке состояния. Для проверок скриптом.</summary>
    public string LastResult => _status.Text;

    public int BackpackCount => _backpack.Count;

    public int GoldAmount => _wallet.Amount;

    /// <summary>Ячейка по адресу; <c>null</c> — такой нет.</summary>
    public ItemCell? CellAt(Vector2I address) => address.X switch
    {
        EquipmentContainer => _equipmentCells.GetValueOrDefault((EquipSlot)address.Y),
        BackpackContainer => address.Y >= 0 && address.Y < _backpackCells.Count ? _backpackCells[address.Y] : null,
        DemoContainer => DemoCells().ElementAtOrDefault(address.Y),
        _ => null,
    };

    public override void _Ready()
    {
        _texts = new ItemDatabaseTexts(_database);
        _tooltip.Setup(_texts);

        _stats = new StatBlock(_heroStatRules.ToSpec());
        foreach (StatId primary in Enum.GetValues<StatId>().Where(s => s.IsPrimary()))
            _stats.SetBase(primary, _primaryBase);
        _equipment = new Equipment(_stats);
        _backpack = new Backpack();
        _wallet = new Wallet(_startGold);
        var prices = new PriceRules(
            _basePrice,
            _priceLevelGrowth,
            new Dictionary<Rarity, float>
            {
                [Rarity.Common] = _commonPrice,
                [Rarity.Uncommon] = _uncommonPrice,
                [Rarity.Rare] = _rarePrice,
                [Rarity.Epic] = _epicPrice,
            },
            _sellFraction);
        // Веса редкостей ассортимента ни на что не влияют: в галерее ассортимент пуст.
        var shopRules = new ShopRules(_shopStockSize, Enum.GetValues<Rarity>().ToDictionary(r => r, _ => 1f));
        _shop = new Shop(shopRules, prices, Array.Empty<ItemInstance>());
        _rng = new Random(_seed);

        BuildCells();
        BuildStatRows();
        FillModel();
        SetupDemo();

        // Модель живёт столько же, сколько галерея: отписываться от её событий не нужно.
        _backpack.Changed += RefreshCells;
        _equipment.SlotChanged += (_, _) => RefreshCells();
        _stats.Changed += RefreshStat;
        _wallet.Changed += amount => _gold.Amount = amount;

        _addItemButton.Pressed += () => AddRandomItem();
        _sellButton.Pressed += () => SellSelected();

        _gold.Amount = _wallet.Amount;
        RefreshCells();
        foreach (StatId stat in ShownStats)
            RefreshStat(stat);
        _status.Text = "Наведите на предмет, перетащите его между рюкзаком и снаряжением.";
    }

    /// <summary>Кладёт в рюкзак случайный предмет. Возвращает false, если рюкзак полон.</summary>
    public bool AddRandomItem()
    {
        ItemInstance item = RandomItem();
        if (!_backpack.TryAdd(item))
        {
            _status.Text = "Отказ: рюкзак полон.";
            return false;
        }

        _status.Text = $"В рюкзак: {Describe(item)}.";
        return true;
    }

    /// <summary>Продаёт выделенный предмет рюкзака. Возвращает false, если выделен не предмет рюкзака.</summary>
    public bool SellSelected()
    {
        if (_selected is not { X: BackpackContainer } address || ModelItem(address) is not { } item)
        {
            _status.Text = "Отказ: выделите предмет в рюкзаке.";
            return false;
        }

        // Продажу делает модель магазина: сначала золото, затем предмет уходит из рюкзака (события в том же порядке).
        int price = _shop.SellPrice(item);
        _selected = null;
        if (!_shop.Sell(item, _wallet, _backpack))
        {
            _status.Text = $"Отказ: {Describe(item)} нет в рюкзаке.";
            return false;
        }

        _status.Text = $"Продан {Describe(item)} за {ItemTextFormat.Gold(price)}.";
        return true;
    }

    /// <summary>
    /// Показывает подсказку предмета по адресу рядом с его ячейкой: цена продажи, сравнение с надетым для предметов
    /// не из снаряжения. Пустая ячейка подсказку прячет. Так же работает наведение мыши.
    /// </summary>
    public void ShowTooltipFor(Vector2I address)
    {
        if (ModelItem(address) is not { } item || CellAt(address) is not { } cell)
        {
            _tooltip.Hide();
            return;
        }

        ItemComparison? comparison = address.X == EquipmentContainer
            ? null
            : ItemComparison.Compare(item, _equipment.Get(ComparisonSlot(item)));
        _tooltip.ShowFor(item, comparison, _shop.SellPrice(item), "Продажа");
        _tooltip.PlaceNear(cell.GetGlobalRect());
    }

    private void BuildCells()
    {
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
        {
            ItemCell cell = AddCell(_equipmentGrid, new Vector2I(EquipmentContainer, (int)slot));
            cell.EmptyHint = ItemTextFormat.EquipSlotName(slot);
            // Правило экрана, а не ячейки: в место снаряжения — только из рюкзака и только подходящий тип.
            cell.DropFilter = drag => drag.From.AsVector2I().X == BackpackContainer && slot.Accepts(drag.Item.Slot);
            _equipmentCells[slot] = cell;
        }

        for (int i = 0; i < _backpack.Capacity; i++)
        {
            ItemCell cell = AddCell(_backpackGrid, new Vector2I(BackpackContainer, i));
            // Порядок внутри рюкзака Core не меняет (у Backpack нет перестановки), поэтому только из снаряжения.
            cell.DropFilter = drag => drag.From.AsVector2I().X == EquipmentContainer;
            _backpackCells.Add(cell);
        }
    }

    private ItemCell AddCell(Container parent, Vector2I address)
    {
        var cell = _cellScene.Instantiate<ItemCell>();
        cell.Address = address;
        parent.AddChild(cell);
        Listen(cell);
        return cell;
    }

    // Подписка на сигналы ячейки. Ячейки — дети галереи и живут не дольше её: отписка не нужна.
    private void Listen(ItemCell cell)
    {
        cell.Clicked += OnCellClicked;
        cell.DoubleClicked += OnCellDoubleClicked;
        cell.Dropped += OnCellDropped;
        cell.HoverStarted += OnCellHoverStarted;
        cell.HoverEnded += OnCellHoverEnded;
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
    }

    private void BuildStatRows()
    {
        foreach (StatId stat in ShownStats)
        {
            var row = _statRowScene.Instantiate<StatRow>();
            _statsBox.AddChild(row);
            _statRows[stat] = row;
        }
    }

    // Начальный набор: по предмету на каждую пару «база по кругу, редкость по кругу», плюс три надетых предмета.
    private void FillModel()
    {
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();
        Rarity[] rarities = Enum.GetValues<Rarity>();
        for (int i = 0; i < _startItems; i++)
        {
            ItemBaseSpec itemBase = bases[i % bases.Count];
            ItemInstance item = ItemGenerator.Generate(
                itemBase, 1 + i % _maxLevel, rarities[i % rarities.Length], _database.AffixesFor(itemBase), _rng);
            _backpack.TryAdd(item);
        }

        Equip(EquipSlot.Weapon1, ItemSlot.Weapon, Rarity.Common, 1);
        Equip(EquipSlot.Shield, ItemSlot.Shield, Rarity.Uncommon, 2);
        Equip(EquipSlot.Helmet, ItemSlot.Helmet, Rarity.Rare, 1);
    }

    private void Equip(EquipSlot slot, ItemSlot type, Rarity rarity, int level)
    {
        ItemBaseSpec itemBase = _database.BaseSpecs().First(b => b.Slot == type);
        ItemInstance item = ItemGenerator.Generate(itemBase, level, rarity, _database.AffixesFor(itemBase), _rng);
        _equipment.TryEquip(item, slot, out _);
    }

    // Состояния ячейки для показа: пустая, выделенная, недоступная с предметом, недоступная пустая.
    // Недоступная принимала бы что угодно (фильтр «всё»), но Disabled перекрывает фильтр.
    private void SetupDemo()
    {
        ItemCell[] cells = DemoCells();
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i].Address = new Vector2I(DemoContainer, i);
            Listen(cells[i]);
        }

        _demoEmpty.EmptyHint = "Пусто";
        _demoEmpty.DropFilter = _ => false;
        _demoSelected.DropFilter = _ => false;
        _demoDisabled.DropFilter = _ => true;
        _demoDisabledEmpty.DropFilter = _ => true;
        _demoDisabledEmpty.EmptyHint = "Закрыто";

        _demoItems[_demoEmpty] = null;
        _demoItems[_demoSelected] = RandomItem(Rarity.Epic);
        _demoItems[_demoDisabled] = RandomItem(Rarity.Rare);
        _demoItems[_demoDisabledEmpty] = null;
        foreach ((ItemCell cell, ItemInstance? item) in _demoItems)
            cell.ShowItem(item, IconOf(item));

        _demoSelected.Selected = true;
        _demoDisabled.Disabled = true;
        _demoDisabledEmpty.Disabled = true;
    }

    private ItemCell[] DemoCells() => [_demoEmpty, _demoSelected, _demoDisabled, _demoDisabledEmpty];

    private void OnCellClicked(Variant address)
    {
        Vector2I clicked = address.AsVector2I();
        if (clicked.X == DemoContainer)
            return; // у показательных ячеек выделение задано раз и навсегда

        // Выделяется только ячейка с предметом; повторный щелчок или щелчок по пустой снимает выделение.
        _selected = ModelItem(clicked) != null && _selected != clicked ? clicked : null;
        RefreshSelection();
        _status.Text = _selected is { } s ? $"Выделен {Describe(ModelItem(s)!)}." : "Выделение снято.";
    }

    // Двойной щелчок экрану лагеря пригодится для «надеть/снять»; галерея только сообщает о нём, модель не меняет.
    private void OnCellDoubleClicked(Variant address)
    {
        Vector2I clicked = address.AsVector2I();
        _status.Text = ModelItem(clicked) is { } item
            ? $"Двойной щелчок: {Describe(item)}."
            : "Двойной щелчок по пустой ячейке.";
    }

    // Перенос по сигналу ячейки-цели: модель меняет ItemTransfer, ячейки перерисуются по событиям модели.
    private void OnCellDropped(Variant fromVariant, Variant toVariant)
    {
        Vector2I from = fromVariant.AsVector2I();
        Vector2I to = toVariant.AsVector2I();
        _tooltip.Hide();
        _selected = null;

        if (ModelItem(from) is not { } item)
        {
            _status.Text = "Отказ: в ячейке-источнике уже нет предмета.";
            RefreshSelection();
            return;
        }

        _status.Text = (from.X, to.X) switch
        {
            (BackpackContainer, EquipmentContainer) => EquipFromBackpack(item, from.Y, (EquipSlot)to.Y),
            (EquipmentContainer, BackpackContainer) => UnequipToBackpack(item, (EquipSlot)from.Y, to.Y),
            _ => "Отказ: такой перенос здесь не поддерживается.",
        };
        RefreshSelection();
    }

    private string EquipFromBackpack(ItemInstance item, int index, EquipSlot slot)
    {
        ItemInstance? previous = _equipment.Get(slot);
        if (!ItemTransfer.EquipFromBackpack(_equipment, _backpack, index, slot))
            return $"Отказ: {Describe(item)} не подходит к месту «{ItemTextFormat.EquipSlotName(slot)}».";

        return previous is null
            ? $"Надет {Describe(item)}."
            : $"Обмен: надет {Describe(item)}, в рюкзак {Describe(previous)}.";
    }

    // На занятую ячейку рюкзака с подходящим предметом — обмен местами, иначе снятый предмет идёт в конец рюкзака.
    private string UnequipToBackpack(ItemInstance item, EquipSlot slot, int index)
    {
        if (index < _backpack.Count && _backpack.Items[index] is var target && slot.Accepts(target.Slot))
        {
            return ItemTransfer.EquipFromBackpack(_equipment, _backpack, index, slot)
                ? $"Обмен: надет {Describe(target)}, в рюкзак {Describe(item)}."
                : $"Отказ: обмен {Describe(item)} не удался.";
        }

        if (!ItemTransfer.UnequipToBackpack(_equipment, _backpack, slot))
            return _backpack.IsFull ? "Отказ: рюкзак полон." : $"Отказ: {Describe(item)} не снят.";

        return $"Снят в рюкзак {Describe(item)}.";
    }

    // Значок, как у экранов лагеря: от поставщика названий (свой у именного, иначе значок базы).
    private Texture2D? IconOf(ItemInstance? item) => item is null ? null : _texts.Icon(item);

    private void RefreshCells()
    {
        foreach ((EquipSlot slot, ItemCell cell) in _equipmentCells)
            cell.ShowItem(_equipment.Get(slot), IconOf(_equipment.Get(slot)));

        for (int i = 0; i < _backpackCells.Count; i++)
        {
            ItemInstance? item = i < _backpack.Count ? _backpack.Items[i] : null;
            _backpackCells[i].ShowItem(item, IconOf(item));
        }

        // Номера ячеек рюкзака после удаления сдвигаются: выделение по старому номеру указало бы на другой предмет.
        if (_selected is { } selected && ModelItem(selected) is null)
            _selected = null;
        RefreshSelection();

        // Под курсором мог смениться предмет (продан, перенесён, ячейки сдвинулись): подсказка не должна устаревать.
        if (_hovered is { } hovered)
            ShowTooltipFor(hovered);
        else
            _tooltip.Hide();
    }

    private void RefreshSelection()
    {
        foreach ((EquipSlot slot, ItemCell cell) in _equipmentCells)
            cell.Selected = _selected == new Vector2I(EquipmentContainer, (int)slot);
        for (int i = 0; i < _backpackCells.Count; i++)
            _backpackCells[i].Selected = _selected == new Vector2I(BackpackContainer, i);
        _sellButton.Disabled = _selected is not { X: BackpackContainer };
    }

    private void RefreshStat(StatId stat)
    {
        if (_statRows.TryGetValue(stat, out StatRow? row))
            row.Set(ItemTextFormat.StatName(stat), ItemTextFormat.StatTotal(stat, _stats.Get(stat)));
    }

    // Предмет по адресу — из модели, а не из ячейки: ячейка только показывает.
    private ItemInstance? ModelItem(Vector2I address) => address.X switch
    {
        EquipmentContainer when Enum.IsDefined((EquipSlot)address.Y) => _equipment.Get((EquipSlot)address.Y),
        BackpackContainer when address.Y >= 0 && address.Y < _backpack.Count => _backpack.Items[address.Y],
        DemoContainer => CellAt(address) is { } cell ? _demoItems.GetValueOrDefault(cell) : null,
        _ => null,
    };

    // С каким надетым сравнивать: у оружия — с тем, что в руках, у остального — с единственным своим местом.
    private EquipSlot ComparisonSlot(ItemInstance item) =>
        item.Slot == ItemSlot.Weapon
            ? _equipment.ActiveWeapon
            : Enum.GetValues<EquipSlot>().First(slot => slot.Accepts(item.Slot));

    private ItemInstance RandomItem(Rarity? rarity = null)
    {
        ItemBaseSpec itemBase = LootRoller.PickBase(_database.BaseSpecs(), _rng);
        Rarity[] rarities = Enum.GetValues<Rarity>();
        return ItemGenerator.Generate(
            itemBase, _rng.Next(1, _maxLevel + 1), rarity ?? rarities[_rng.Next(rarities.Length)],
            _database.AffixesFor(itemBase), _rng);
    }

    private string Describe(ItemInstance item) =>
        $"{ItemTextFormat.ItemName(item, _texts)} ({ItemTextFormat.RarityName(item.Rarity)}, ур. {item.Level})";
}
