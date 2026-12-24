using System;
using System.Linq;
using Game.Camp;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена экрана магазина (<see cref="ShopScreen"/>). Собирает свой профиль героя из настоящих правил
/// (data/progression/profile_rules.tres, в них магазин и цены): золото, несколько предметов в рюкзаке и пара надетых
/// для сравнения в подсказке. Ассортимент пуст, поэтому сцена сразу заполняет его — как лагерь при входе.
/// Профиль отдаёт экрану через <see cref="ShopScreen.Setup"/>.
/// <para>
/// Кнопки: «Обновить ассортимент» (как лагерь после захода) и «Дать золото». Автозагрузку <c>Session</c> сцена
/// не читает и ничего не сохраняет: профиль живёт только в ней.
/// </para>
/// В игру не входит. Запуск: godot-mono --path . res://features/dev_tools/shop_screen_test.tscn
/// </summary>
public partial class ShopScreenTest : Control
{
    [Export] private ProfileRulesDef _profileRules = null!;
    [Export] private ItemDatabaseDef _database = null!;

    /// <summary>Сцена ячейки предмета: из неё собирается «чужая» ячейка для проверки перетаскивания.</summary>
    [Export] private PackedScene _cellScene = null!;

    [ExportGroup("Узлы")]
    [Export] private ShopScreen _screen = null!;
    [Export] private Button _restockButton = null!;
    [Export] private Button _giveGoldButton = null!;
    [Export] private Label _status = null!;

    [ExportGroup("Профиль")]
    [Export] private int _startGold = 300;

    /// <summary>Сколько золота даёт кнопка «Дать золото».</summary>
    [Export] private int _goldStep = 500;

    /// <summary>Id баз предметов в рюкзаке при запуске.</summary>
    [Export] private string[] _backpackBases = ["bow", "chainmail", "leather_boots", "amulet", "staff"];

    /// <summary>Id баз надетых предметов: с ними подсказка показывает сравнение.</summary>
    [Export] private string[] _equippedBases = ["sword", "iron_helmet"];

    [Export] private int _itemLevel = 1;
    [Export] private int _seed = 2026;

    private HeroProfile _profile = null!;
    private ShopStockSource _source = null!;
    private Random _rng = null!;

    /// <summary>Профиль сцены. Для проверок из C#: из GDScript объекты Core не видны.</summary>
    public HeroProfile Profile => _profile;

    /// <summary>Экран на сцене. Для проверок скриптом.</summary>
    public ShopScreen Screen => _screen;

    public int GoldAmount => _profile.Wallet.Amount;

    public int BackpackCount => _profile.Backpack.Count;

    public int BackpackCapacity => _profile.Backpack.Capacity;

    public int StockCount => _profile.Shop!.Stock.Count;

    /// <summary>Сколько раз пришёл сигнал <c>ItemBought</c>.</summary>
    public int BoughtCount { get; private set; }

    /// <summary>Сколько раз пришёл сигнал <c>ItemSold</c>.</summary>
    public int SoldCount { get; private set; }

    /// <summary>Аргумент последнего <c>ItemBought</c>; 0 — сигнала не было.</summary>
    public int LastBoughtPrice { get; private set; }

    /// <summary>Аргумент последнего <c>ItemSold</c>; 0 — сигнала не было.</summary>
    public int LastSoldPrice { get; private set; }

    /// <summary>Отпечаток ассортимента одной строкой: база, уровень, редкость и бонусы каждого товара.</summary>
    public string StockPrint => string.Join(";", _profile.Shop!.Stock.Select(Print));

    /// <summary>Отпечаток рюкзака одной строкой, как <see cref="StockPrint"/>.</summary>
    public string BackpackPrint => string.Join(";", _profile.Backpack.Items.Select(Print));

    /// <summary>Отпечаток товара с номером <paramref name="index"/>; пусто — товара нет.</summary>
    public string StockItemPrint(int index) =>
        index >= 0 && index < _profile.Shop!.Stock.Count ? Print(_profile.Shop.Stock[index]) : "";

    public override void _Ready()
    {
        _profile = new HeroProfile(_profileRules.ToSpec());
        _profile.Wallet.Add(_startGold);

        _rng = new Random(_seed);
        foreach (string baseId in _backpackBases)
            _profile.Backpack.TryAdd(Generate(baseId, Rarity.Uncommon));
        foreach (string baseId in _equippedBases)
        {
            ItemInstance item = Generate(baseId, Rarity.Common);
            EquipSlot slot = Enum.GetValues<EquipSlot>().First(s => s.Accepts(item.Slot));
            _profile.Equipment.TryEquip(item, slot, out _);
        }

        // Источник ассортимента — все базы и их наборы бонусов из данных предметов.
        _source = new ShopStockSource(_database.BaseSpecs(), _database.AffixesFor);
        // Ассортимент нового профиля пуст: лагерь при входе заполняет его так же.
        if (_profile.Shop!.Stock.Count == 0)
            _profile.RestockShop(_source, _rng);

        _screen.Setup(_profile, new ItemDatabaseTexts(_database, _profileRules.Classes));
        // Экран — ребёнок сцены и живёт столько же: отписка не нужна.
        _screen.ItemBought += OnItemBought;
        _screen.ItemSold += OnItemSold;
        _giveGoldButton.Text = $"Дать золото +{_goldStep}";
        _restockButton.Pressed += () => Restock();
        _giveGoldButton.Pressed += () => GiveGold();
        _status.Text = "Профиль только в этой сцене, на диск ничего не пишется.";
    }

    /// <summary>Обновляет ассортимент, как лагерь после захода.</summary>
    public void Restock()
    {
        _profile.RestockShop(_source, _rng);
        _status.Text = "Ассортимент обновлён. Лагерь сохранил бы игру.";
    }

    /// <summary>Добавляет <see cref="_goldStep"/> золота.</summary>
    public void GiveGold()
    {
        _profile.Wallet.Add(_goldStep);
        _status.Text = $"Золото: {ItemTextFormat.Gold(_profile.Wallet.Amount)}.";
    }

    /// <summary>Тратит золото до <paramref name="amount"/>, если его больше. Для проверок скриптом (кнопки нет).</summary>
    public void SpendGoldDownTo(int amount)
    {
        if (_profile.Wallet.Amount > amount)
            _profile.Wallet.TrySpend(_profile.Wallet.Amount - amount);
    }

    /// <summary>Заполняет рюкзак обычными предметами до отказа. Для проверок скриптом (кнопки нет).</summary>
    public void FillBackpack()
    {
        while (!_profile.Backpack.IsFull)
            _profile.Backpack.TryAdd(Generate(_backpackBases[0], Rarity.Common));
    }

    /// <summary>
    /// Ставит рядом с экраном «чужую» ячейку, как у экрана экипировки: в ней надетый предмет места
    /// <paramref name="slot"/>, адрес (0, номер места) — контейнер 0 там значит экипировку, а у магазина — товары.
    /// Для проверок скриптом (кнопки нет): перетаскивание из неё экран магазина должен отклонять.
    /// </summary>
    public ItemCell AddForeignEquipmentCell(int slot)
    {
        var cell = _cellScene.Instantiate<ItemCell>();
        cell.Name = "ForeignCell";
        cell.Address = new Vector2I(0, slot);
        AddChild(cell);
        cell.Position = new Vector2(GetViewportRect().Size.X - 140, 60);
        ItemInstance? item = _profile.Equipment.Get((EquipSlot)slot);
        cell.ShowItem(item, item is null ? null : _database.IconFor(item));
        return cell;
    }

    /// <summary>Отпечаток надетого предмета места <paramref name="slot"/> или пустая строка. Для проверок скриптом.</summary>
    public string EquippedPrint(int slot) =>
        _profile.Equipment.Get((EquipSlot)slot) is { } item ? Print(item) : "";

    private ItemInstance Generate(string baseId, Rarity rarity)
    {
        ItemBaseSpec itemBase = _database.BaseSpecs().First(b => b.Id == baseId);
        return ItemGenerator.Generate(itemBase, _itemLevel, rarity, _database.AffixesFor(itemBase), _rng);
    }

    private void OnItemBought(int price)
    {
        BoughtCount++;
        LastBoughtPrice = price;
        // Здесь лагерь вызвал бы Session.Save(). Тестовая сцена только пишет строку.
        _status.Text = $"Сигнал ItemBought({price}). Лагерь сохранил бы игру.";
    }

    private void OnItemSold(int price)
    {
        SoldCount++;
        LastSoldPrice = price;
        _status.Text = $"Сигнал ItemSold({price}). Лагерь сохранил бы игру.";
    }

    private static string Print(ItemInstance item) =>
        $"{item.Base.Id}/{item.Level}/{item.Rarity}[" + string.Join(",", item.Affixes.Select(a => $"{a.AffixId}={a.Value:R}")) + "]";
}
