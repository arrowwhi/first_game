using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.Camp;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проба сценария checks/camp/inventory_screen.gd: читает профиль <see cref="InventoryScreenTest"/> и ячейки
/// <see cref="InventoryScreen"/>. GDScript не видит объектов Core (<c>HeroProfile</c>, <c>ItemInstance</c>), поэтому
/// сценарий спрашивает их через этот узел. Ни в одной сцене не стоит, сценарий создаёт его сам.
/// </summary>
public partial class InventoryProbe : Node
{
    private InventoryScreenTest _test = null!;
    private InventoryScreen _screen = null!;

    private HeroProfile P => _test.Profile;

    public void Bind(Node test, Node screen)
    {
        _test = (InventoryScreenTest)test;
        _screen = (InventoryScreen)screen;
    }

    private static int Key(ItemInstance? item) => item is null ? 0 : RuntimeHelpers.GetHashCode(item);

    public int EquipKey(int slot) => Key(P.Equipment.Get((EquipSlot)slot));
    public int BackpackKey(int i) => i < P.Backpack.Count ? Key(P.Backpack.Items[i]) : 0;
    public int CellKey(Node cell) => Key(((ItemCell)cell).Item);
    public int Count() => P.Backpack.Count;
    public bool IsFull() => P.Backpack.IsFull;
    public int ActiveWeapon() => (int)P.Equipment.ActiveWeapon;
    public float Stat(int stat) => P.Stats.Get((StatId)stat);
    public int BackpackType(int i) => (int)P.Backpack.Items[i].Slot;
    public int EquipType(int slot) => P.Equipment.Get((EquipSlot)slot) is { } it ? (int)it.Slot : 0;
    public int AffixCount(int i) => P.Backpack.Items[i].Affixes.Count;
    public string BaseOf(int i) => P.Backpack.Items[i].Base.Id;
    public string EquipBase(int slot) => P.Equipment.Get((EquipSlot)slot)?.Base.Id ?? "";

    public int FindBackpack(int type)
    {
        for (int i = 0; i < P.Backpack.Count; i++)
            if ((int)P.Backpack.Items[i].Slot == type)
                return i;
        return -1;
    }

    // Шаг 13: первый предмет типа type, который класс героя принимает (own) или не принимает (!own); -1 — нет такого.
    public int FindBackpackByClass(int type, bool own)
    {
        for (int i = 0; i < P.Backpack.Count; i++)
        {
            ItemInstance item = P.Backpack.Items[i];
            bool accepted = Equipment.ClassRefusal(item, P.Equipment.Class, P.Equipment.HasShieldSlot) == EquipRefusal.None;
            if ((int)item.Slot == type && accepted == own)
                return i;
        }
        return -1;
    }

    public int FindBackpackNot(int type)
    {
        for (int i = 0; i < P.Backpack.Count; i++)
            if ((int)P.Backpack.Items[i].Slot != type)
                return i;
        return -1;
    }

    public Godot.Collections.Dictionary Snapshot()
    {
        var d = new Godot.Collections.Dictionary();
        var eq = new Godot.Collections.Array();
        foreach (EquipSlot s in System.Enum.GetValues<EquipSlot>())
            eq.Add(Key(P.Equipment.Get(s)));
        var bp = new Godot.Collections.Array();
        foreach (ItemInstance it in P.Backpack.Items)
            bp.Add(Key(it));
        var st = new Godot.Collections.Array();
        foreach (StatId s in System.Enum.GetValues<StatId>())
            st.Add(P.Stats.Get(s));
        d["eq"] = eq;
        d["bp"] = bp;
        d["stats"] = st;
        d["active"] = (int)P.Equipment.ActiveWeapon;
        return d;
    }

    // Всё, что видно на экране, против Core. Пустая строка — совпадает.
    public string Mismatch()
    {
        var errors = new List<string>();
        foreach (EquipSlot s in System.Enum.GetValues<EquipSlot>())
        {
            var cell = _screen.CellAt(new Vector2I(InventoryScreen.EquipmentContainer, (int)s));
            if (cell is null || !ReferenceEquals(cell.Item, P.Equipment.Get(s)))
                errors.Add($"место {s}");
        }
        for (int i = 0; i < P.Backpack.Capacity; i++)
        {
            var cell = _screen.CellAt(new Vector2I(InventoryScreen.BackpackContainer, i));
            ItemInstance? want = i < P.Backpack.Count ? P.Backpack.Items[i] : null;
            if (cell is null || !ReferenceEquals(cell.Item, want))
                errors.Add($"рюкзак {i}");
        }
        if (_screen.CellAt(new Vector2I(InventoryScreen.BackpackContainer, P.Backpack.Capacity)) is not null)
            errors.Add("лишняя ячейка рюкзака");
        if (_screen.MarkedActiveWeapon != (int)P.Equipment.ActiveWeapon)
            errors.Add($"отметка оружия {_screen.MarkedActiveWeapon}");
        foreach (StatId s in System.Enum.GetValues<StatId>())
        {
            if (_screen.StatRowFor(s) is { } row && row.Value != ItemTextFormat.StatTotal(s, P.Stats.Get(s)))
                errors.Add($"характеристика {s}: {row.Value}");
        }
        if (!_screen.BackpackCountText.Contains($"{P.Backpack.Count} из {P.Backpack.Capacity}"))
            errors.Add("счётчик рюкзака " + _screen.BackpackCountText);
        var gold = _screen.GetNode<GoldLabel>("Margin/Columns/BackpackPanel/Box/InfoRow/Gold");
        if (gold.Amount != P.Wallet.Amount)
            errors.Add("золото");
        return string.Join("; ", errors);
    }

    // Сравнение предмета рюкзака по правилу экрана, посчитанное здесь заново: оружие — с активным местом,
    // если руки пусты и второе место занято — со вторым; остальное — со своим местом.
    public Godot.Collections.Dictionary Compare(int index)
    {
        ItemInstance item = P.Backpack.Items[index];
        ItemInstance? equipped;
        if (item.Slot == ItemSlot.Weapon)
        {
            EquipSlot other = P.Equipment.ActiveWeapon == EquipSlot.Weapon1 ? EquipSlot.Weapon2 : EquipSlot.Weapon1;
            equipped = P.Equipment.ActiveWeaponItem ?? P.Equipment.Get(other);
        }
        else
        {
            equipped = P.Equipment.Get(System.Enum.GetValues<EquipSlot>().First(s => s.Accepts(item.Slot)));
        }
        ItemComparison cmp = ItemComparison.Compare(item, equipped);
        var props = new Godot.Collections.Array();
        foreach (PropertyDelta p in cmp.Properties)
            props.Add(ItemTextFormat.PropertyDelta(p.Property, p.Delta));
        var stats = new Godot.Collections.Array();
        foreach (StatDelta s in cmp.Stats)
            stats.Add(ItemTextFormat.StatBonus(s.Stat, s.Kind, s.Delta));
        var signs = new Godot.Collections.Array();
        foreach (PropertyDelta p in cmp.Properties)
            signs.Add(ItemTextFormat.PropertyDeltaSign(p.Delta));
        foreach (StatDelta s in cmp.Stats)
            signs.Add(ItemTextFormat.StatBonusSign(s.Stat, s.Kind, s.Delta));
        return new Godot.Collections.Dictionary
        {
            ["props"] = props, ["stats"] = stats, ["signs"] = signs,
            ["equipped_key"] = Key(equipped),
            ["equipped_name"] = equipped is null ? "" : ItemTextFormat.ItemName(equipped, new Game.Items.ItemDatabaseTexts(GD.Load<Game.Items.ItemDatabaseDef>("res://data/items/item_database.tres"))),
        };
    }
}
