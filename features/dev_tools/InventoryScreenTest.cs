using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Camp;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена экрана экипировки и рюкзака (<see cref="InventoryScreen"/>). Делает то, что в игре будет делать
/// лагерь: строит профиль героя в памяти, подключает экран через <c>Setup</c> и слушает его сигналы наружу.
/// <c>Session</c> и файл сохранения не используются: ничего не читается и не пишется на диск.
/// <para>
/// Предметы собирает <see cref="ItemGenerator"/> с фиксированным зерном по настоящим данным data/items/:
/// в рюкзаке все типы и все редкости, часть мест надета, часть пуста. Кнопки: наполнить рюкзак доверху, сбросить
/// (новый профиль с тем же зерном и повторный <c>Setup</c>).
/// </para>
/// В игру не входит. Запуск: godot-mono --path . res://features/dev_tools/inventory_screen_test.tscn
/// </summary>
public partial class InventoryScreenTest : Control
{
    [Export] private ProfileRulesDef _profileRules = null!;
    [Export] private ItemDatabaseDef _database = null!;

    [ExportGroup("Узлы")]
    [Export] private InventoryScreen _screen = null!;
    [Export] private Button _fillButton = null!;
    [Export] private Button _resetButton = null!;
    [Export] private Label _signals = null!;

    [ExportGroup("Модель")]
    [Export] private int _seed = 2026;

    /// <summary>Сколько предметов положить в рюкзак при запуске и сбросе (вместимость — 20).</summary>
    [Export] private int _startItems = 14;

    /// <summary>Наибольший уровень предметов.</summary>
    [Export] private int _maxLevel = 5;

    [Export] private int _startGold = 1250;

    private ItemDatabaseTexts _texts = null!;
    private Random _rng = null!;
    private string _signalsFormat = "";

    /// <summary>Профиль, подключённый к экрану сейчас.</summary>
    public HeroProfile Profile { get; private set; } = null!;

    /// <summary>Сколько раз пришёл сигнал экрана <c>EquipmentChanged</c> с последнего сброса.</summary>
    public int EquipmentSignals { get; private set; }

    /// <summary>Сколько раз пришёл сигнал экрана <c>BackpackChanged</c> с последнего сброса.</summary>
    public int BackpackSignals { get; private set; }

    public int BackpackCount => Profile.Backpack.Count;

    public override void _Ready()
    {
        _texts = new ItemDatabaseTexts(_database, _profileRules.Classes);
        _signalsFormat = _signals.Text;

        // Экран — дочерний узел сцены и живёт столько же: отписываться от его сигналов не нужно.
        _screen.EquipmentChanged += () =>
        {
            EquipmentSignals++;
            RefreshSignals();
        };
        _screen.BackpackChanged += () =>
        {
            BackpackSignals++;
            RefreshSignals();
        };
        _fillButton.Pressed += () => FillBackpack();
        _resetButton.Pressed += Reset;

        Reset();
    }

    /// <summary>Новый профиль с тем же зерном: те же предметы, что при запуске. Экран подключается заново.</summary>
    public void Reset()
    {
        _rng = new Random(_seed);
        Profile = new HeroProfile(_profileRules.ToSpec());
        Profile.Wallet.Add(_startGold);
        FillModel();

        _screen.Setup(Profile, _texts);
        EquipmentSignals = 0;
        BackpackSignals = 0;
        RefreshSignals();
    }

    /// <summary>Кладёт случайные предметы, пока рюкзак не заполнится. Возвращает, сколько положено.</summary>
    public int FillBackpack()
    {
        int added = 0;
        while (!Profile.Backpack.IsFull && Profile.Backpack.TryAdd(RandomItem()))
            added++;
        return added;
    }

    // Рюкзак: база по кругу, редкость по кругу — так в нём все типы и все редкости. Надеты: меч, щит, шлем, нагрудник;
    // второе место для оружия, сапоги и амулет пусты, чтобы были видны подписи пустых мест.
    private void FillModel()
    {
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();
        Rarity[] rarities = Enum.GetValues<Rarity>();
        for (int i = 0; i < _startItems; i++)
        {
            ItemBaseSpec itemBase = bases[i % bases.Count];
            Profile.Backpack.TryAdd(ItemGenerator.Generate(
                itemBase, 1 + i % _maxLevel, rarities[i % rarities.Length], _database.AffixesFor(itemBase), _rng));
        }

        Equip(EquipSlot.Weapon1, "sword", Rarity.Common, 1);
        Equip(EquipSlot.Shield, "wooden_shield", Rarity.Uncommon, 2);
        Equip(EquipSlot.Helmet, "iron_helmet", Rarity.Rare, 1);
        Equip(EquipSlot.Chest, "chainmail", Rarity.Epic, 3);
    }

    private void Equip(EquipSlot slot, string baseId, Rarity rarity, int level)
    {
        ItemBaseSpec itemBase = _database.BaseSpecs().First(b => b.Id == baseId);
        ItemInstance item = ItemGenerator.Generate(itemBase, level, rarity, _database.AffixesFor(itemBase), _rng);
        Profile.Equipment.TryEquip(item, slot, out _);
    }

    private ItemInstance RandomItem()
    {
        ItemBaseSpec itemBase = LootRoller.PickBase(_database.BaseSpecs(), _rng);
        Rarity[] rarities = Enum.GetValues<Rarity>();
        return ItemGenerator.Generate(
            itemBase, _rng.Next(1, _maxLevel + 1), rarities[_rng.Next(rarities.Length)],
            _database.AffixesFor(itemBase), _rng);
    }

    private void RefreshSignals() =>
        _signals.Text = string.Format(CultureInfo.InvariantCulture, _signalsFormat, EquipmentSignals, BackpackSignals);
}
