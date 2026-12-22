using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Core.Tests.Items;
using static Game.Core.Tests.Save.SaveTestData;

namespace Game.Core.Tests.Save;

/// <summary>Класс героя в сохранении: версия 2 и перевод версии 1 (DESIGN.md, 6.6).</summary>
public class SaveClassTests
{
    // Сохранение версии 1, как его писала игра до классов: стартовые меч, лук и щит, в руках меч.
    private const string Version1Json = """
        {
          "version": 1,
          "hero": { "level": 2, "experience": 10, "unspentPoints": 0,
                    "allocated": [ { "stat": 1, "points": 3 } ] },
          "gold": 120,
          "tiers": { "level_01": 2 },
          "equipment": {
            "slots": [
              { "slot": 1, "item": { "baseId": "sword", "level": 1, "rarity": 1, "affixes": [] } },
              { "slot": 2, "item": { "baseId": "bow", "level": 1, "rarity": 1, "affixes": [] } },
              { "slot": 3, "item": { "baseId": "shield", "level": 1, "rarity": 1, "affixes": [] } }
            ],
            "activeWeapon": 1
          },
          "backpack": BACKPACK,
          "shopStock": []
        }
        """;

    private static (HeroProfile Profile, IReadOnlyList<SaveWarning> Warnings) RestoreJson(string json)
    {
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(json);
        Assert.True(read.IsSuccess, read.ErrorMessage);
        SaveResult<HeroProfile> result = SaveMapper.Restore(read.Value, ClassRules, Catalog);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        return (result.Value, result.Warnings);
    }

    private static string Backpack(int items) =>
        "[" + string.Join(", ", Enumerable.Repeat("""{ "baseId": "helmet", "level": 1, "rarity": 1, "affixes": [] }""", items)) + "]";

    [Fact]
    public void Version1_OpensAsWarrior_BowToBackpack_SwordAndShieldStay()
    {
        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreJson(Version1Json.Replace("BACKPACK", "[]"));

        Assert.Equal(HeroClass.Warrior, profile.Class);
        Assert.Equal([HeroClass.Warrior], profile.StartingKitsGiven);
        Assert.Equal("sword", profile.Equipment.Get(EquipSlot.Weapon1)!.Base.Id);
        Assert.Null(profile.Equipment.Get(EquipSlot.Weapon2));
        Assert.Equal("shield", profile.Equipment.Get(EquipSlot.Shield)!.Base.Id);
        Assert.Equal(["bow"], profile.Backpack.Items.Select(i => i.Base.Id));
        // Класс — по мечу в руках; в руках он и остаётся, щит действует.
        Assert.Equal(EquipSlot.Weapon1, profile.Equipment.ActiveWeapon);
        Assert.True(profile.Equipment.IsShieldActive);
        // Остальное читается как раньше.
        Assert.Equal(2, profile.HeroLevel.Level);
        Assert.Equal(3, profile.HeroLevel.AllocatedTo(Game.Core.Stats.StatId.Strength));
        Assert.Equal(120, profile.Wallet.Amount);
        Assert.Equal([SaveWarningKind.ClassMissing, SaveWarningKind.ForeignItemUnequipped], Kinds(warnings));
    }

    [Fact]
    public void Version1_FullBackpack_BowOverCapacity_NotLost()
    {
        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreJson(Version1Json.Replace("BACKPACK", Backpack(6)));

        Assert.Equal(6, profile.Backpack.Capacity);
        Assert.Equal(7, profile.Backpack.Count);
        Assert.Equal("bow", profile.Backpack.Items[6].Base.Id);
        Assert.True(profile.Backpack.IsFull);
        Assert.Equal(0, profile.Backpack.FreeSlots);
        // Пока предметов не меньше вместимости, новые не кладутся; после продажи или надевания одного — всё ещё нет.
        Assert.False(profile.Backpack.TryAdd(TestItems.Make(TestItems.Amulet)));
        profile.Backpack.RemoveAt(0);
        Assert.False(profile.Backpack.TryAdd(TestItems.Make(TestItems.Amulet)));
        profile.Backpack.RemoveAt(0);
        Assert.True(profile.Backpack.TryAdd(TestItems.Make(TestItems.Amulet)));
        Assert.Equal(
            [SaveWarningKind.ClassMissing, SaveWarningKind.ForeignItemUnequipped, SaveWarningKind.BackpackOverflow],
            Kinds(warnings));
    }

    [Fact]
    public void Version1_OverflowBackpack_RoundTripKeepsAllItems()
    {
        (HeroProfile profile, _) = RestoreJson(Version1Json.Replace("BACKPACK", Backpack(6)));

        string json = SaveSerializer.ToJson(SaveMapper.Capture(profile));
        (HeroProfile again, IReadOnlyList<SaveWarning> warnings) = RestoreJson(json);

        // Рюкзак сверх вместимости пишется и читается целиком: «лишний» предмет не пропадает при следующей загрузке.
        Assert.Equal(7, again.Backpack.Count);
        Assert.Equal([SaveWarningKind.BackpackOverflow], Kinds(warnings));
    }

    // Сохранение без класса (версия 1) с заданным надетым: (место, база) по порядку и активное место.
    private static SaveData Version1(int activeWeapon, params (EquipSlot Slot, string BaseId)[] equipped)
    {
        SaveData data = Minimal();
        data.Version = 1;
        data.Hero!.Allocated = [new AllocatedSave { Stat = 1, Points = 2 }];
        data.Hero.Level = 3;
        data.Hero.UnspentPoints = 1;
        data.Equipment = new EquipmentSave
        {
            Slots = equipped.Select(e => new EquippedSave { Slot = (int)e.Slot, Item = ItemSave(e.BaseId) }).ToList(),
            ActiveWeapon = activeWeapon,
        };
        return data;
    }

    private static string Kit(HeroProfile profile) => string.Join(",",
        Enum.GetValues<EquipSlot>().Where(s => profile.Equipment.Get(s) != null).Select(s => $"{s}={profile.Equipment.Get(s)!.Base.Id}"));

    // Класс без поля в файле выводится из надетого (решение шага 13): оружие в руках, затем другое оружие, затем щит.
    [Theory]
    // Посох в руках, лук во втором — маг, лук в рюкзак.
    [InlineData(1, "staff", "bow", "", HeroClass.Mage, "Weapon1=staff", "bow", 1)]
    // Лук в руках, посох во втором — лучник, посох в рюкзак.
    [InlineData(1, "bow", "staff", "", HeroClass.Archer, "Weapon1=bow", "staff", 1)]
    // Меч и щит — воин, ничего не снято.
    [InlineData(1, "sword", "", "shield", HeroClass.Warrior, "Weapon1=sword,Shield=shield", "", 1)]
    // Активное место пусто, во втором лук — лучник, лук остаётся в руках.
    [InlineData(1, "", "bow", "", HeroClass.Archer, "Weapon2=bow", "", 2)]
    // Активное — второе место с посохом, в первом меч — маг, меч в рюкзак, посох в руках.
    [InlineData(2, "sword", "staff", "", HeroClass.Mage, "Weapon2=staff", "sword", 2)]
    // Оружия нет, щит надет — воин.
    [InlineData(1, "", "", "shield", HeroClass.Warrior, "Shield=shield", "", 1)]
    // Ничего не надето — класс по умолчанию (воин).
    [InlineData(1, "", "", "", HeroClass.Warrior, "", "", 1)]
    // Маг со щитом — щит в рюкзак.
    [InlineData(1, "staff", "", "shield", HeroClass.Mage, "Weapon1=staff", "shield", 1)]
    // Активный предмет не опознан (базы нет) — класс по второму оружию.
    [InlineData(1, "no_such_base", "bow", "", HeroClass.Archer, "Weapon2=bow", "", 2)]
    public void Version1_ClassFromEquipped(
        int active, string weapon1, string weapon2, string shield,
        HeroClass expected, string kit, string backpack, int activeAfter)
    {
        var equipped = new List<(EquipSlot, string)>();
        if (weapon1 != "") equipped.Add((EquipSlot.Weapon1, weapon1));
        if (weapon2 != "") equipped.Add((EquipSlot.Weapon2, weapon2));
        if (shield != "") equipped.Add((EquipSlot.Shield, shield));

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(Version1(active, equipped.ToArray()), ClassRules);

        Assert.Equal(expected, profile.Class);
        Assert.Equal([expected], profile.StartingKitsGiven);
        Assert.Equal(kit, Kit(profile));
        Assert.Equal(backpack, string.Join(",", profile.Backpack.Items.Select(i => i.Base.Id)));
        Assert.Equal((EquipSlot)activeAfter, profile.Equipment.ActiveWeapon);
        Assert.Equal(SaveWarningKind.ClassMissing, warnings[0].Kind);
        Assert.Contains(expected.ToString(), warnings[0].Message);
        Assert.Equal(backpack != "", warnings.Any(w => w.Kind == SaveWarningKind.ForeignItemUnequipped));
        // Разложенные очки при переводе не сбрасываются.
        Assert.Equal(2, profile.HeroLevel.AllocatedTo(Game.Core.Stats.StatId.Strength));
        Assert.Equal(1, profile.HeroLevel.UnspentPoints);
    }

    // Предмет в руках, который загрузка выбросит, класс не задаёт: класс берётся по второму месту, его оружие в руках.
    [Theory]
    [InlineData("level")]
    [InlineData("rarity")]
    [InlineData("named")]
    public void Version1_UnrestorableActiveItem_ClassFromOtherSlot(string defect)
    {
        SaveData data = Version1(1, (EquipSlot.Weapon1, "staff"), (EquipSlot.Weapon2, "sword"));
        ItemSave staff = data.Equipment!.Slots![0].Item!;
        switch (defect)
        {
            case "level": staff.Level = 0; break;
            case "rarity": staff.Rarity = 99; break;
            case "named": staff.NamedId = "gone_named"; break;
        }

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, ClassRules);

        Assert.Equal(HeroClass.Warrior, profile.Class);
        Assert.Equal("Weapon2=sword", Kit(profile));
        Assert.Equal(EquipSlot.Weapon2, profile.Equipment.ActiveWeapon);
        Assert.Empty(profile.Backpack.Items);
        Assert.Contains("по второму оружию", warnings[0].Message);
        Assert.DoesNotContain(warnings, w => w.Kind == SaveWarningKind.ForeignItemUnequipped);
    }

    [Fact]
    public void Version2_UnknownClass_ClassFromEquippedStaff()
    {
        SaveData data = Version1(1, (EquipSlot.Weapon1, "staff"));
        data.Version = 2;
        data.Hero!.Class = 42;

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, ClassRules);

        Assert.Equal(HeroClass.Mage, profile.Class);
        Assert.Equal([HeroClass.Mage], profile.StartingKitsGiven);
        Assert.Equal("Weapon1=staff", Kit(profile));
        Assert.Equal([SaveWarningKind.UnknownClass], Kinds(warnings));
    }

    [Theory]
    [InlineData(HeroClass.Warrior)]
    [InlineData(HeroClass.Archer)]
    [InlineData(HeroClass.Mage)]
    public void Version2_RoundTrip_ClassAndKits(HeroClass heroClass)
    {
        HeroProfile original = HeroProfile.CreateNew(ClassRules, Catalog, heroClass);
        HeroClass other = heroClass == HeroClass.Mage ? HeroClass.Archer : HeroClass.Mage;
        Assert.Equal(ClassChangeResult.Changed, original.TryChangeClass(other, Catalog));
        Assert.Equal(ClassChangeResult.Changed, original.TryChangeClass(heroClass, Catalog));

        SaveData data = SaveMapper.Capture(original);
        Assert.Equal(2, data.Version);
        Assert.Equal((int)heroClass, data.Hero!.Class);
        Assert.Equal(new[] { heroClass, other }.Order().Select(c => (int)c), data.Hero.StartingKitsGiven);

        (HeroProfile loaded, IReadOnlyList<SaveWarning> warnings) = RestoreJson(SaveSerializer.ToJson(data));

        Assert.Empty(warnings);
        Assert.Equal(heroClass, loaded.Class);
        Assert.Equal(original.StartingKitsGiven.Order(), loaded.StartingKitsGiven.Order());
        Assert.Equal(original.Backpack.Items.Select(i => i.Base.Id), loaded.Backpack.Items.Select(i => i.Base.Id));
    }

    [Fact]
    public void Version2_UnknownClass_DefaultClassWithWarning()
    {
        SaveData data = Minimal();
        data.Hero!.Class = 42;
        data.Hero.StartingKitsGiven = [2, 99];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, ClassRules);

        Assert.Equal(HeroClass.Warrior, profile.Class);
        Assert.Equal([HeroClass.Warrior, HeroClass.Archer], profile.StartingKitsGiven.Order());
        Assert.Equal([SaveWarningKind.StartingKitUnknown, SaveWarningKind.UnknownClass], Kinds(warnings));
    }

    [Fact]
    public void Version2_ShieldAtArcher_GoesToBackpack()
    {
        SaveData data = Minimal();
        data.Hero!.Class = (int)HeroClass.Archer;
        data.Hero.StartingKitsGiven = [(int)HeroClass.Archer];
        data.Equipment = new EquipmentSave
        {
            Slots =
            [
                new EquippedSave { Slot = (int)EquipSlot.Weapon1, Item = ItemSave("bow") },
                new EquippedSave { Slot = (int)EquipSlot.Shield, Item = ItemSave("shield") },
                new EquippedSave { Slot = (int)EquipSlot.Helmet, Item = ItemSave("helmet") },
            ],
        };

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, ClassRules);

        Assert.Equal(HeroClass.Archer, profile.Class);
        Assert.Equal("bow", profile.Equipment.Get(EquipSlot.Weapon1)!.Base.Id);
        Assert.Null(profile.Equipment.Get(EquipSlot.Shield));
        Assert.Equal("helmet", profile.Equipment.Get(EquipSlot.Helmet)!.Base.Id);
        Assert.Equal(["shield"], profile.Backpack.Items.Select(i => i.Base.Id));
        Assert.Equal([SaveWarningKind.ForeignItemUnequipped], Kinds(warnings));
    }

    [Fact]
    public void RulesWithoutClasses_ClassFieldIgnored()
    {
        SaveData data = Minimal();
        data.Hero!.Class = (int)HeroClass.Mage;
        data.Hero.StartingKitsGiven = [3];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(HeroClass.None, profile.Class);
        Assert.Empty(profile.StartingKitsGiven);
        Assert.Empty(warnings);
        Assert.Null(SaveMapper.Capture(profile).Hero!.Class);
    }

    // ---------- Стартовая база класса (шаг 13) ----------
    // Формат файла не меняется: база не пишется, она следует за восстановленным классом.

    [Fact]
    public void Version1_MageByStaff_GetsMageBase()
    {
        (HeroProfile profile, _) = RestoreOk(Version1(1, (EquipSlot.Weapon1, "staff")), ClassBaseRules);

        Assert.Equal(HeroClass.Mage, profile.Class);
        // Сила — только 2 разложенных очка (база мага её не даёт, общая Сила 1 из правил уровней не берётся).
        Assert.Equal(2f, profile.Stats.GetBase(StatId.Strength));
        Assert.Equal(10f, profile.Stats.GetBase(StatId.Intelligence));
        Assert.Equal(0f, profile.Stats.GetBase(StatId.Agility));
        Assert.Equal(0f, profile.Stats.GetBase(StatId.Endurance));
    }

    [Fact]
    public void Version1_WarriorBySword_GetsWarriorBase()
    {
        (HeroProfile profile, _) = RestoreOk(Version1(1, (EquipSlot.Weapon1, "sword")), ClassBaseRules);

        Assert.Equal(HeroClass.Warrior, profile.Class);
        Assert.Equal(12f, profile.Stats.GetBase(StatId.Strength));
        Assert.Equal(0f, profile.Stats.GetBase(StatId.Intelligence));
    }

    [Theory]
    [InlineData(HeroClass.Warrior, StatId.Strength)]
    [InlineData(HeroClass.Archer, StatId.Agility)]
    [InlineData(HeroClass.Mage, StatId.Intelligence)]
    public void Version2_RoundTrip_BaseOfClassPlusPoints(HeroClass heroClass, StatId main)
    {
        HeroProfile original = HeroProfile.CreateNew(ClassBaseRules, Catalog, heroClass);
        original.HeroLevel.AddExperience(100);
        Assert.True(original.HeroLevel.TryAllocate(StatId.Endurance, 1));
        Assert.True(original.HeroLevel.TryAllocate(main, 2));

        string json = SaveSerializer.ToJson(SaveMapper.Capture(original));
        Assert.DoesNotContain("base", json.Replace("baseId", ""), StringComparison.OrdinalIgnoreCase);
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(json);
        Assert.True(read.IsSuccess, read.ErrorMessage);
        (HeroProfile loaded, IReadOnlyList<SaveWarning> warnings) = RestoreOk(read.Value, ClassBaseRules);

        Assert.Empty(warnings);
        Assert.Equal(heroClass, loaded.Class);
        foreach (StatId primary in new[] { StatId.Strength, StatId.Agility, StatId.Intelligence, StatId.Endurance })
            Assert.Equal(original.Stats.GetBase(primary), loaded.Stats.GetBase(primary));
        Assert.Equal(12f, loaded.Stats.GetBase(main));
        Assert.Equal(1f, loaded.Stats.GetBase(StatId.Endurance));
    }
}
