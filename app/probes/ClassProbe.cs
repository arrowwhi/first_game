using System;
using System.IO;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Items;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценария checks/camp/hero_classes.gd (классы героя, шаг 13): читает и готовит профиль автозагрузки
/// <see cref="Session"/> — набор снаряжения, рюкзак, очки, файл сохранения версии 1, классы предметов добычи.
/// GDScript не видит объектов Core (<c>HeroProfile</c>, <c>ItemInstance</c>), поэтому спрашивает их через этот класс.
/// Классы передаются числом <see cref="HeroClass"/>: 1 — воин, 2 — лучник, 3 — маг.
/// Не автозагрузка и ни в одной сцене не стоит: сценарий создаёт её сам.
/// </summary>
public partial class ClassProbe : RefCounted
{
    private static HeroProfile P(Session s) => s.Profile;

    private static ItemBaseSpec Base(Session s, string baseId) =>
        s.Catalog.TryGetBase(baseId, out ItemBaseSpec? spec) ? spec : throw new ArgumentException($"нет базы {baseId}");

    public int Class(Session s) => (int)P(s).Class;
    public bool HasShieldSlot(Session s) => P(s).Equipment.HasShieldSlot;
    public int ActiveWeapon(Session s) => (int)P(s).Equipment.ActiveWeapon;

    // Надетое: «Weapon1=sword,Shield=wooden_shield»; пусто — ничего не надето.
    public string Kit(Session s) => string.Join(",", Enum.GetValues<EquipSlot>()
        .Where(sl => P(s).Equipment.Get(sl) != null).Select(sl => $"{sl}={P(s).Equipment.Get(sl)!.Base.Id}"));

    public string Bag(Session s) => string.Join(",", P(s).Backpack.Items.Select(i => i.Base.Id));
    public int BagCount(Session s) => P(s).Backpack.Count;
    public int BagCapacity(Session s) => P(s).Backpack.Capacity;
    public bool BagFull(Session s) => P(s).Backpack.IsFull;
    public int BagIndexOf(Session s, string baseId) => P(s).Backpack.Items.ToList().FindIndex(i => i.Base.Id == baseId);
    public int Unspent(Session s) => P(s).HeroLevel.UnspentPoints;
    public float Strength(Session s) => P(s).Stats.Get(StatId.Strength);
    public int SpaceNeeded(Session s, int heroClass) => P(s).ClassChangeSpaceNeeded((HeroClass)heroClass);

    // Новый уровень и одно очко в Силу; возвращает свободные очки до раскладки.
    public int LevelUpAndAllocate(Session s)
    {
        HeroProfile p = P(s);
        p.HeroLevel.AddExperience(p.HeroLevel.ExperienceToNext);
        int points = p.HeroLevel.UnspentPoints;
        p.HeroLevel.TryAllocate(StatId.Strength, 1);
        return points;
    }

    public bool AddToBag(Session s, string baseId) => P(s).Backpack.TryAdd(new ItemInstance(Base(s, baseId), 1, Rarity.Common, []));

    // Рюкзак добивается обычными шлемами до полного; возвращает, сколько положено.
    public int FillBag(Session s)
    {
        int added = 0;
        while (!P(s).Backpack.IsFull && AddToBag(s, "iron_helmet"))
            added++;
        return added;
    }

    // Надеть предмет рюкзака с базой baseId в место slot (число EquipSlot) по правилам профиля.
    public bool EquipFromBag(Session s, string baseId, int slot) =>
        ItemTransfer.EquipFromBackpack(P(s).Equipment, P(s).Backpack, BagIndexOf(s, baseId), (EquipSlot)slot);

    /// <summary>
    /// Пишет в <paramref name="path"/> сохранение версии 1 (до классов) из текущего профиля: без полей
    /// <c>class</c> и <c>startingKitsGiven</c>, места оружия — базы <paramref name="weapon1"/> и <paramref name="weapon2"/>
    /// (пусто — место пусто; до шага 13 герой начинал с мечом и луком), активное место <paramref name="active"/>
    /// (число EquipSlot). Остальное надетое (щит, броня) — как в профиле. Возвращает текст файла.
    /// </summary>
    public string WriteVersion1(Session s, string path, string weapon1, string weapon2, int active)
    {
        SaveData data = SaveMapper.Capture(P(s));
        data.Version = 1;
        data.Hero!.Class = null;
        data.Hero.StartingKitsGiven = null;
        var slots = data.Equipment!.Slots!
            .Where(e => e?.Slot != (int)EquipSlot.Weapon1 && e?.Slot != (int)EquipSlot.Weapon2)
            .ToList();
        foreach ((EquipSlot slot, string baseId) in new[] { (EquipSlot.Weapon1, weapon1), (EquipSlot.Weapon2, weapon2) })
        {
            if (baseId != "")
                slots.Add(new EquippedSave
                {
                    Slot = (int)slot,
                    Item = new ItemSave { BaseId = baseId, Level = 2, Rarity = (int)Rarity.Rare, Affixes = [] },
                });
        }
        data.Equipment.Slots = slots;
        data.Equipment.ActiveWeapon = active;
        string json = SaveSerializer.ToJson(data);
        File.WriteAllText(path, json);
        return json;
    }

    /// <summary>Пишет в <paramref name="path"/> сохранение текущего профиля (версия 2) с номером класса
    /// <paramref name="classNumber"/>, которого может не быть в правилах.</summary>
    public void WriteWithClass(Session s, string path, int classNumber)
    {
        SaveData data = SaveMapper.Capture(P(s));
        data.Hero!.Class = classNumber;
        File.WriteAllText(path, SaveSerializer.ToJson(data));
    }

    // Загрузка файла Session: «ok=True warnings=ClassMissing,ForeignItemUnequipped».
    public string DoLoad(Session s)
    {
        SessionLoadResult r = s.Load();
        return $"ok={r.IsSuccess} error={r.Error} warnings={string.Join(",", s.LastLoadWarnings.Select(w => w.Kind))}";
    }

    // Классы предметов на земле: «всего классовых своих» среди предметов-подборов контроллера добычи.
    public int[] PickupClasses(LootController loot, int heroClass)
    {
        int total = 0, classed = 0, own = 0;
        foreach (var pickup in loot.Pickups)
        {
            if (!IsInstanceValid(pickup) || pickup.Item is not { } item)
                continue;
            total++;
            if (item.HeroClass == HeroClass.None)
                continue;
            classed++;
            if (item.HeroClass == (HeroClass)heroClass)
                own++;
        }
        return [total, classed, own];
    }

    // ---------- Топор, арбалет и стартовые характеристики класса (шаг 13, checks/weapons/axe_crossbow.gd) ----------
    // Характеристики передаются числом StatId: 1 — Сила, 2 — Ловкость, 3 — Интеллект, 4 — Выносливость.

    public float BaseStat(Session s, int stat) => P(s).Stats.GetBase((StatId)stat);
    public float Stat(Session s, int stat) => P(s).Stats.Get((StatId)stat);
    public float StartingPrimary(Session s, int stat) => P(s).StartingPrimary((StatId)stat);

    /// <summary>
    /// Новый предмет базы <paramref name="baseId"/> (уровень 1, обычный, без бонусов) надевается в место
    /// <paramref name="slot"/> (число EquipSlot) через рюкзак, как игрок из инвентаря. Возвращает причину отказа
    /// (<see cref="EquipRefusal"/> по имени); «None» — надет, прежний предмет места ушёл в рюкзак. При отказе предмет
    /// остаётся в рюкзаке.
    /// </summary>
    public string EquipNew(Session s, string baseId, int slot)
    {
        var item = new ItemInstance(Base(s, baseId), 1, Rarity.Common, []);
        EquipRefusal refusal = P(s).Equipment.CheckEquip(item, (EquipSlot)slot);
        if (!P(s).Backpack.TryAdd(item))
            return "BackpackFull";
        if (refusal != EquipRefusal.None)
            return refusal.ToString();
        int index = P(s).Backpack.Items.ToList().FindIndex(i => ReferenceEquals(i, item));
        return ItemTransfer.EquipFromBackpack(P(s).Equipment, P(s).Backpack, index, (EquipSlot)slot) ? "None" : "TransferFailed";
    }

    // Новый уровень, все свободные очки — в характеристику stat; возвращает, сколько разложено.
    public int LevelUpAndAllocateAll(Session s, int stat)
    {
        HeroProfile p = P(s);
        p.HeroLevel.AddExperience(p.HeroLevel.ExperienceToNext);
        int points = p.HeroLevel.UnspentPoints;
        p.HeroLevel.TryAllocate((StatId)stat, points);
        return points;
    }

    public int Allocated(Session s, int stat) => P(s).HeroLevel.AllocatedTo((StatId)stat);

    // Смена класса напрямую через профиль (лагерь проверяет hero_classes.gd); итог — имя ClassChangeResult.
    public string ChangeClass(Session s, int heroClass) => P(s).TryChangeClass((HeroClass)heroClass, s.Catalog).ToString();

    // Урон предмета в месте slot (число EquipSlot) с учётом уровня; 0 — места нет или в нём не оружие.
    public float SlotDamage(Session s, int slot) => P(s).Equipment.Get((EquipSlot)slot)?.Damage ?? 0f;
}
