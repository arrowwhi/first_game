using System;
using System.Linq;
using Game.Core.Items;
using Game.Core.Stats;
using Game.Items;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценария checks/session/session_save_load.gd: меняет профиль <see cref="Session"/> известным образом, читает
/// его строкой и вызывает загрузку с разбором результата. Не автозагрузка и ни в одной сцене не стоит.
/// </summary>
public partial class SessionProbe : RefCounted
{
    public void Mutate(Session s, ItemDatabaseDef db)
    {
        var p = s.Profile;
        // Новый профиль стартует с мечом, луком и щитом. Сценарий рассчитан на пустую экипировку, поэтому
        // стартовые предметы снимаются (выбор игрока «всё снял» допустим).
        p.Equipment.Unequip(EquipSlot.Weapon1);
        p.Equipment.Unequip(EquipSlot.Weapon2);
        p.Equipment.Unequip(EquipSlot.Shield);
        p.Wallet.Add(137);
        // 360 опыта по level_rules.tres (100 + 250 за уровни 2 и 3): уровень 3, опыт 10, 6 очков.
        p.HeroLevel.AddExperience(360);
        p.HeroLevel.TryAllocate(StatId.Endurance, 2);
        p.HeroLevel.TryAllocate(StatId.Strength, 1);
        var rng = new Random(42);
        ItemBaseSpec sword = db.BaseSpecs().First(b => b.Id == "sword");
        ItemBaseSpec helmet = db.BaseSpecs().First(b => b.Id == "iron_helmet");
        p.Backpack.TryAdd(ItemGenerator.Generate(sword, 2, Rarity.Rare, db.AffixesFor(sword), rng));
        var hat = ItemGenerator.Generate(helmet, 1, Rarity.Uncommon, db.AffixesFor(helmet), rng);
        p.Equipment.TryEquip(hat, EquipSlot.Helmet, out _);
        p.Tiers.MarkCleared("level_01", 1);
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
        return $"lvl={h.Level} exp={h.Experience} free={h.UnspentPoints} alloc={alloc} gold={p.Wallet.Amount} tiers={tiers} bag={bag} eq={eq} str={p.Stats.Get(StatId.Strength):R} hp={p.Stats.Get(StatId.MaxHealth):R}";
    }

    public string DoLoad(Session s)
    {
        var r = s.Load();
        return $"ok={r.IsSuccess} missing={r.FileMissing} error={r.Error} warnings={string.Join(",", r.Warnings.Select(w => w.Kind))} copy={r.CorruptCopyPath} msg={r.ErrorMessage}";
    }

    public string LastLoadInfo(Session s) =>
        $"error={s.LastLoadError} warnings={string.Join(",", s.LastLoadWarnings.Select(w => w.Kind))} copy={s.LastLoad?.CorruptCopyPath}";

    public string LastSaveError(Session s) => s.LastSaveError ?? "";
}
