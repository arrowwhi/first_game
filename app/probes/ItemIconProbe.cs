using System;
using System.Linq;
using Game.Core.Items;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценария checks/items/item_icons.gd: кладёт в ячейку предмет любой базы, именной или предмет без значка,
/// наполняет профиль <see cref="Session"/> предметами всех баз, редкостей и всеми именными и говорит, какой значок
/// у предмета ячейки должен быть. GDScript не видит объектов Core, поэтому сценарий работает через неё.
/// Не автозагрузка и ни в одной сцене не стоит: сценарий создаёт её сам.
/// </summary>
public partial class ItemIconProbe : RefCounted
{
    /// <summary>Предмет базы <paramref name="baseId"/> в ячейку, значок — как у экранов: <see cref="ItemDatabaseDef.IconFor"/>.</summary>
    public void ShowBase(ItemCell cell, ItemDatabaseDef db, string baseId, int rarity, int level)
    {
        ItemBaseSpec spec = db.BaseSpecs().First(b => b.Id == baseId);
        var item = ItemGenerator.Generate(spec, level, (Rarity)rarity, db.AffixesFor(spec), new Random(1));
        cell.ShowItem(item, db.IconFor(item));
    }

    /// <summary>Именной предмет <paramref name="namedId"/> в ячейку, значок — <see cref="ItemDatabaseDef.IconFor"/>.</summary>
    public void ShowNamed(ItemCell cell, ItemDatabaseDef db, string namedId, int level)
    {
        ItemInstance item = db.NamedSpecs().First(n => n.Id == namedId).Create(level);
        cell.ShowItem(item, db.IconFor(item));
    }

    /// <summary>
    /// Предмет придуманной базы, которой нет в базе данных: <see cref="ItemDatabaseDef.IconFor"/> не находит значка,
    /// ячейка должна показать букву. Возвращает, что вернул IconFor (ожидается <c>null</c>).
    /// </summary>
    public Texture2D? ShowWithoutIcon(ItemCell cell, ItemDatabaseDef db)
    {
        var spec = new ItemBaseSpec("probe_helmet", ItemSlot.Helmet, 0.1f, armor: 1f);
        var item = new ItemInstance(spec, 2, Rarity.Rare, []);
        Texture2D? icon = db.IconFor(item);
        cell.ShowItem(item, icon);
        return icon;
    }

    /// <summary>Пустая ячейка: <c>ShowItem(null)</c> из GDScript не вызвать, у метода параметр типа Core.</summary>
    public void Clear(ItemCell cell) => cell.ShowItem(null);

    /// <summary>Какой значок должен быть у предмета ячейки (свой у именного, иначе базы); пусто — <c>null</c>.</summary>
    public Texture2D? ExpectedIcon(ItemCell cell, ItemDatabaseDef db) => cell.Item is { } item ? db.IconFor(item) : null;

    /// <summary>Именной ли предмет в ячейке.</summary>
    public bool IsNamed(ItemCell cell) => cell.Item?.IsNamed ?? false;

    /// <summary>Редкость предмета ячейки числом (<see cref="Rarity"/>); пусто — 0.</summary>
    public int RarityOf(ItemCell cell) => cell.Item is { } item ? (int)item.Rarity : 0;

    /// <summary>
    /// Рюкзак профиля: все базы по порядку с редкостью по кругу и все именные; надеты меч (обычный), щит (именной),
    /// шлем (редкий) и амулет (эпический). Уровни разные, чтобы в углу ячеек были видны и одно-, и двузначные числа.
    /// </summary>
    public void Fill(Session s, ItemDatabaseDef db)
    {
        var p = s.Profile;
        var rng = new Random(11);
        Rarity[] rarities = Enum.GetValues<Rarity>();
        int i = 0;
        foreach (ItemBaseSpec spec in db.BaseSpecs())
        {
            p.Backpack.TryAdd(ItemGenerator.Generate(spec, 1 + i % 10, rarities[i % rarities.Length], db.AffixesFor(spec), rng));
            i++;
        }

        foreach (NamedItemSpec named in db.NamedSpecs())
            p.Backpack.TryAdd(named.Create(1 + i++ % 10));

        Equip(p, db, EquipSlot.Weapon1, "sword", Rarity.Common, 1, rng);
        p.Equipment.TryEquip(db.NamedSpecs().First(n => n.Id == "old_guard_shield").Create(3), EquipSlot.Shield, out _);
        Equip(p, db, EquipSlot.Helmet, "iron_helmet", Rarity.Rare, 10, rng);
        Equip(p, db, EquipSlot.Amulet, "amulet", Rarity.Epic, 7, rng);
    }

    /// <summary>Сколько предметов в рюкзаке профиля.</summary>
    public int BagCount(Session s) => s.Profile.Backpack.Count;

    private static void Equip(Core.Progression.HeroProfile p, ItemDatabaseDef db, EquipSlot slot, string baseId, Rarity rarity, int level, Random rng)
    {
        ItemBaseSpec spec = db.BaseSpecs().First(b => b.Id == baseId);
        p.Equipment.TryEquip(ItemGenerator.Generate(spec, level, rarity, db.AffixesFor(spec), rng), slot, out _);
    }
}
