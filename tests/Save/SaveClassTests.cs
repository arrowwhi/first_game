using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Tests.Items;
using static Game.Core.Tests.Save.SaveTestData;

namespace Game.Core.Tests.Save;

/// <summary>Класс героя в сохранении: версия 2 и перевод версии 1 (DESIGN.md, 6.6).</summary>
public class SaveClassTests
{
    // Сохранение версии 1, как его писала игра до классов: стартовые меч, лук и щит, активное — второе место.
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
            "activeWeapon": 2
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
        // Активным было место лука: руки не остаются пустыми, в руках меч, щит действует.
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
        Assert.Equal([SaveWarningKind.UnknownClass, SaveWarningKind.UnknownClass], Kinds(warnings));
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
}
