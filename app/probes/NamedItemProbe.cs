using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Stats;
using Game.Items;
using Game.Player;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценария checks/items/named_items.gd: ищет именные предметы в рюкзаке, экипировке и магазине профиля
/// <see cref="Session"/> и читает шанс именного из карты добычи. Не автозагрузка и ни в одной сцене не стоит.
/// </summary>
public partial class NamedItemProbe : RefCounted
{
    static string Item(ItemInstance i) =>
        $"{i.Base.Id}/L{i.Level}/{i.Rarity}/N={i.NamedId ?? "-"}[{string.Join(",", i.Affixes.Select(a => $"{a.AffixId}={a.Value:R}"))}]";

    public string Describe(Session s)
    {
        var p = s.Profile;
        string bag = string.Join(";", p.Backpack.Items.Select(Item));
        string eq = string.Join(";", Enum.GetValues<EquipSlot>().Where(sl => p.Equipment.Get(sl) != null).Select(sl => $"{sl}:{Item(p.Equipment.Get(sl)!)}"));
        string shop = p.Shop is null ? "" : string.Join(";", p.Shop.Stock.Select(Item));
        return $"lvl={p.HeroLevel.Level} gold={p.Wallet.Amount} bag={bag} eq={eq} shop={shop}";
    }

    public string DoLoad(Session s)
    {
        var r = s.Load();
        return $"ok={r.IsSuccess} missing={r.FileMissing} error={r.Error} warnings={r.Warnings.Count}";
    }

    public float SpecNamedChance(LootTableMapDef map, string enemyId) => map.TableFor(enemyId).NamedChance;

    public int BagIndexOfNamed(Session s)
    {
        var items = s.Profile.Backpack.Items;
        for (int i = 0; i < items.Count; i++)
            if (items[i].IsNamed) return i;
        return -1;
    }

    public string BagNamedId(Session s, int index) => s.Profile.Backpack.Items[index].NamedId ?? "";
    // Шаг 13: класс предмета рюкзака и класс героя числом HeroClass (0 — без класса).
    public int BagItemClass(Session s, int index) => (int)s.Profile.Backpack.Items[index].HeroClass;
    public int ProfileClass(Session s) => (int)s.Profile.Class;
    public string BagItem(Session s, int index) => Item(s.Profile.Backpack.Items[index]);
    public int BagCount(Session s) => s.Profile.Backpack.Count;
    public int ShopNamedCount(Session s) => s.Profile.Shop?.Stock.Count(i => i.IsNamed) ?? -1;
    public int ShopCount(Session s) => s.Profile.Shop?.Stock.Count ?? -1;

    public int EquippedNamedSlot(Session s, string namedId)
    {
        foreach (EquipSlot sl in Enum.GetValues<EquipSlot>())
            if (s.Profile.Equipment.Get(sl)?.NamedId == namedId) return (int)sl;
        return -1;
    }

    public string EquippedItem(Session s, int slot) => s.Profile.Equipment.Get((EquipSlot)slot) is { } i ? Item(i) : "";

    // Характеристики бонусов надетого предмета (без брони и прочности базы).
    public int[] AffixStats(Session s, int slot) =>
        s.Profile.Equipment.Get((EquipSlot)slot)?.Affixes.Select(a => (int)a.Stat).Distinct().ToArray() ?? Array.Empty<int>();

    public float ProfileStat(Session s, int id) => s.Profile.Stats.Get((StatId)id);

    public string StatsDiff(Hero hero, Session s)
    {
        var diff = new List<string>();
        foreach (StatId id in Enum.GetValues<StatId>())
            if (Math.Abs(hero.Stats.Block.Get(id) - s.Profile.Stats.Get(id)) > 1e-4f)
                diff.Add($"{id}: герой {hero.Stats.Block.Get(id)} профиль {s.Profile.Stats.Get(id)}");
        return string.Join("; ", diff);
    }

    public string NamedDisplayName(ItemDatabaseDef db, string id) =>
        db.TryGetNamedDef(id, out NamedItemDef? def) ? def.DisplayName : "";
}
