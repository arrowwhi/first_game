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
/// Проба сценария checks/camp/camp_cycle.gd: читает и правит профиль автозагрузки <see cref="Session"/> (опыт, предметы,
/// золото, магазин) и отдаёт его строкой. GDScript не видит объектов Core, поэтому сценарий работает через неё.
/// Не автозагрузка и ни в одной сцене не стоит: сценарий создаёт её сам.
/// </summary>
public partial class CampProbe : RefCounted
{
    // Опыт на пару уровней и два предмета в рюкзак: меч (Rare) и шлем (Uncommon).
    public void Give(Session s, ItemDatabaseDef db)
    {
        var p = s.Profile;
        p.HeroLevel.AddExperience(260);
        var rng = new Random(42);
        ItemBaseSpec sword = db.BaseSpecs().First(b => b.Id == "sword");
        ItemBaseSpec helmet = db.BaseSpecs().First(b => b.Id == "iron_helmet");
        p.Backpack.TryAdd(ItemGenerator.Generate(sword, 2, Rarity.Rare, db.AffixesFor(sword), rng));
        p.Backpack.TryAdd(ItemGenerator.Generate(helmet, 1, Rarity.Uncommon, db.AffixesFor(helmet), rng));
    }

    static string Item(ItemInstance i) =>
        $"{i.Base.Id}/L{i.Level}/{i.Rarity}[{string.Join(",", i.Affixes.Select(a => $"{a.AffixId}={a.Value:R}"))}]";

    public string Describe(Session s)
    {
        var p = s.Profile;
        var h = p.HeroLevel;
        string alloc = string.Join(",", h.Allocated.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
        string tiers = string.Join(",", p.Tiers.HighestByLevel.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
        string bag = string.Join(";", p.Backpack.Items.Select(Item));
        string eq = string.Join(";", Enum.GetValues<EquipSlot>().Where(sl => p.Equipment.Get(sl) != null).Select(sl => $"{sl}:{Item(p.Equipment.Get(sl)!)}"));
        return $"lvl={h.Level} exp={h.Experience} free={h.UnspentPoints} alloc={alloc} gold={p.Wallet.Amount} tiers={tiers} bag={bag} eq={eq} str={p.Stats.Get(StatId.Strength):R} hp={p.Stats.Get(StatId.MaxHealth):R} shop={(p.Shop is null ? "" : string.Join(";", p.Shop.Stock.Select(Item)))}";
    }

    public string DoLoad(Session s)
    {
        var r = s.Load();
        return $"ok={r.IsSuccess} missing={r.FileMissing} error={r.Error} warnings={r.Warnings.Count} copy={r.CorruptCopyPath}";
    }

    public string LastSaveError(Session s) => s.LastSaveError ?? "";

    // Герой на профиле: предметы и характеристики.
    public string Item(Session s, int slot) => s.Profile.Equipment.Get((EquipSlot)slot) is { } i ? Item(i) : "";
    public float ItemDamage(Session s, int slot) => s.Profile.Equipment.Get((EquipSlot)slot)?.Damage ?? -1f;
    public int[] ItemStats(Session s, int slot) =>
        s.Profile.Equipment.Get((EquipSlot)slot)?.Modifiers().Select(m => (int)m.Stat).Distinct().ToArray() ?? Array.Empty<int>();
    public float ProfileStat(Session s, int id) => s.Profile.Stats.Get((StatId)id);
    public int Level(Session s) => s.Profile.HeroLevel.Level;
    public int Experience(Session s) => s.Profile.HeroLevel.Experience;
    public int Unspent(Session s) => s.Profile.HeroLevel.UnspentPoints;
    public string BagIds(Session s) => string.Join(",", s.Profile.Backpack.Items.Select(i => i.Base.Id));
    public bool SameProfile(Session s, Hero hero) => hero.Stats.Block == s.Profile.Stats;
    public string StatsDiff(Hero hero, Session s)
    {
        var diff = new List<string>();
        foreach (StatId id in Enum.GetValues<StatId>())
            if (Math.Abs(hero.Stats.Block.Get(id) - s.Profile.Stats.Get(id)) > 1e-4f)
                diff.Add($"{id}: герой {hero.Stats.Block.Get(id)} профиль {s.Profile.Stats.Get(id)}");
        return string.Join("; ", diff);
    }

    public string StockPrint(Session s) => string.Join(";", s.Profile.Shop!.Stock.Select(Item));
    public int StockCount(Session s) => s.Profile.Shop!.Stock.Count;
    public int Gold(Session s) => s.Profile.Wallet.Amount;
    public int BagCount(Session s) => s.Profile.Backpack.Count;
    public void SetGold(Session s, int amount)
    {
        var w = s.Profile.Wallet;
        if (w.Amount > amount) w.TrySpend(w.Amount - amount); else w.Add(amount - w.Amount);
    }
    public void FillBag(Session s, ItemDatabaseDef db)
    {
        ItemBaseSpec helmet = db.BaseSpecs().First(b => b.Id == "iron_helmet");
        var rng = new Random(7);
        while (!s.Profile.Backpack.IsFull)
            s.Profile.Backpack.TryAdd(ItemGenerator.Generate(helmet, 1, Rarity.Common, db.AffixesFor(helmet), rng));
    }
    public void ClearBag(Session s)
    {
        while (s.Profile.Backpack.Count > 0)
            s.Profile.Backpack.RemoveAt(0);
    }
}
