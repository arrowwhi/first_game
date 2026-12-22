using System;
using System.Linq;
using Game.Core.Items;
using Game.Items;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценария звука checks/audio/sound.gd: профиль героя — объект Core в <see cref="Session"/>, из GDScript
/// его не видно. Даёт золото и предметы для покупки, продажи и переноса в лагере и поднимает уровень героя ровно на
/// один (событие LeveledUp). Ни в одной сцене не стоит, сценарий создаёт её сам.
/// </summary>
public partial class SoundProbe : RefCounted
{
    /// <summary>Золото и два предмета в рюкзак: меч (Rare) и шлем (Uncommon), зерно постоянное.</summary>
    public void Give(Session s, ItemDatabaseDef db)
    {
        var p = s.Profile;
        p.Wallet.Add(100000);
        var rng = new Random(42);
        ItemBaseSpec sword = db.BaseSpecs().First(b => b.Id == "sword");
        ItemBaseSpec helmet = db.BaseSpecs().First(b => b.Id == "iron_helmet");
        p.Backpack.TryAdd(ItemGenerator.Generate(sword, 2, Rarity.Rare, db.AffixesFor(sword), rng));
        p.Backpack.TryAdd(ItemGenerator.Generate(helmet, 1, Rarity.Uncommon, db.AffixesFor(helmet), rng));
    }

    /// <summary>Сколько предметов в рюкзаке профиля.</summary>
    public int BackpackCount(Session s) => s.Profile.Backpack.Count;

    /// <summary>Опыт ровно до следующего уровня: одно начисление — одно событие LeveledUp. Возвращает новый уровень.</summary>
    public int LevelUpOnce(Session s)
    {
        var h = s.Profile.HeroLevel;
        h.AddExperience(Math.Max(1, h.ExperienceToNext - h.Experience));
        return h.Level;
    }

    /// <summary>Уровень героя профиля.</summary>
    public int Level(Session s) => s.Profile.HeroLevel.Level;
}
