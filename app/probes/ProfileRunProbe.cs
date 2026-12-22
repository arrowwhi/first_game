using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Player;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценариев героя на профиле (checks/session/profile_in_run.gd, checks/abilities/modifiers_survive_mirror.gd):
/// читает и правит профиль автозагрузки <see cref="Session"/>, сравнивает итоги героя с профилем.
/// GDScript не видит объектов Core (<c>HeroProfile</c>), поэтому читает их через этот класс.
/// Не автозагрузка и ни в одной сцене не стоит: сценарий создаёт её сам.
/// </summary>
public partial class ProfileRunProbe : RefCounted
{
    private static Session S(Node any) => any.GetNode<Session>("/root/Session");
    private static HeroProfile P(Node any) => S(any).Profile;

    // Новая игра классом (число HeroClass: 1 — воин, 2 — лучник, 3 — маг).
    public void NewGame(Node any, int heroClass) => S(any).NewGame((HeroClass)heroClass);
    public string SavePath(Node any) => S(any).SavePath;
    public string LastSaveError(Node any) => S(any).LastSaveError ?? "";

    // Различия итогов героя и профиля по всем StatId; пусто — совпадают. Экран характеристик лагеря пишет
    // именно profile.Stats.Get(id) (StatsScreen: current = _profile.Stats).
    public string StatsDiff(Hero hero, Node any)
    {
        StatBlock a = hero.Stats.Block, b = P(any).Stats;
        var diff = new List<string>();
        foreach (StatId id in Enum.GetValues<StatId>())
        {
            if (Math.Abs(a.Get(id) - b.Get(id)) > 1e-4f)
                diff.Add($"{id}: герой {a.Get(id)} профиль {b.Get(id)}");
        }
        return string.Join("; ", diff);
    }

    public float ProfileStat(Node any, int id) => P(any).Stats.Get((StatId)id);
    public float ProfileBase(Node any, int id) => P(any).Stats.GetBase((StatId)id);

    public int AddExperience(Node any, int exp) => P(any).HeroLevel.AddExperience(exp);
    public bool Allocate(Node any, int id, int points) => P(any).HeroLevel.TryAllocate((StatId)id, points);
    public int Level(Node any) => P(any).HeroLevel.Level;

    // Весь опыт с уровня 1: стоимости пройденных уровней плюс опыт внутри текущего.
    public int TotalExperience(Node any)
    {
        HeroLevel l = P(any).HeroLevel;
        int total = l.Experience;
        for (int level = 1; level < l.Level; level++)
            total += l.Rules.CostToNext(level);
        return total;
    }
    public int Experience(Node any) => P(any).HeroLevel.Experience;
    public int Unspent(Node any) => P(any).HeroLevel.UnspentPoints;

    public string Item(Node any, int slot) => P(any).Equipment.Get((EquipSlot)slot) is { } i ? Describe(i) : "";
    public float ItemDamage(Node any, int slot) => P(any).Equipment.Get((EquipSlot)slot)?.Damage ?? -1f;
    public float ItemShieldDurability(Node any) => P(any).Equipment.Get(EquipSlot.Shield)?.ShieldDurability ?? -1f;
    public int[] ItemStats(Node any, int slot) =>
        P(any).Equipment.Get((EquipSlot)slot)?.Modifiers().Select(m => (int)m.Stat).Distinct().ToArray() ?? Array.Empty<int>();
    public int ActiveWeapon(Node any) => (int)P(any).Equipment.ActiveWeapon;
    public bool ShieldActive(Node any) => P(any).Equipment.IsShieldActive;
    public void Unequip(Node any, int slot) => P(any).Equipment.Unequip((EquipSlot)slot);
    public int BackpackCount(Node any) => P(any).Backpack.Count;
    public string BackpackIds(Node any) => string.Join(",", P(any).Backpack.Items.Select(i => i.Base.Id));
    public int BackpackRarity(Node any, int index) => (int)P(any).Backpack.Items[index].Rarity;
    public int Gold(Node any) => P(any).Wallet.Amount;
    // Снять модификаторы источника с блока героя. У способностей источник — эффект способности,
    // поэтому для RunAbilitiesController снимаются модификаторы всех его эффектов.
    public int RemoveBySource(Hero hero, GodotObject source)
    {
        if (source is not Game.Abilities.RunAbilitiesController abilities)
            return hero.Stats.Block.RemoveBySource(source);
        int removed = 0;
        foreach (string id in new[] { "crit_chance", "attack_speed", "max_health", "move_speed", "armor", "mana_regen", "extra_life" })
        {
            if (abilities.GetEffect(id) is { } effect)
                removed += hero.Stats.Block.RemoveBySource(effect);
        }
        return removed;
    }

    public void ClearBackpack(Node any)
    {
        while (P(any).Backpack.Count > 0)
            P(any).Backpack.RemoveAt(0);
    }

    private static string Describe(ItemInstance i) =>
        $"{i.Base.Id}/L{i.Level}/{i.Rarity}[{string.Join(",", i.Affixes.Select(a => $"{a.Stat}{a.Value:+0.###;-0.###}"))}]";
}
