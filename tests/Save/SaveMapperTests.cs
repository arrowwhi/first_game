using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Core.Tests.Items;
using static Game.Core.Tests.Save.SaveTestData;

namespace Game.Core.Tests.Save;

public class SaveMapperTests
{
    private const string Level1 = "level_01";
    private const string Level2 = "level_02";

    // Непустой профиль для кругового прохода: уровень 3, разложенные очки, золото, ступени на двух уровнях,
    // пять надетых предметов (оба оружия, активно второе) и рюкзак с предметами всех редкостей.
    private static HeroProfile FullProfile()
    {
        var rng = new Random(12345);
        var profile = new HeroProfile(Rules);

        profile.HeroLevel.AddExperience(260); // уровень 3, опыт 10, очков 6
        Assert.True(profile.HeroLevel.TryAllocate(StatId.Endurance, 2));
        Assert.True(profile.HeroLevel.TryAllocate(StatId.Strength, 3));
        profile.Wallet.Add(1234);
        profile.Tiers.MarkCleared(Level1, 1);
        profile.Tiers.MarkCleared(Level1, 2);
        profile.Tiers.MarkCleared(Level2, 1);

        // Надеваем в порядке мест и только потом меняем активное оружие: так же действует восстановление,
        // поэтому модификаторы складываются в том же порядке и итоги float совпадают до бита.
        Equip(profile, Generate(TestItems.Sword, 3, Rarity.Rare, rng), EquipSlot.Weapon1);
        Equip(profile, Generate(TestItems.Bow, 2, Rarity.Epic, rng), EquipSlot.Weapon2);
        Equip(profile, Generate(TestItems.Shield, 2, Rarity.Uncommon, rng), EquipSlot.Shield);
        Equip(profile, Generate(TestItems.Helmet, 1, Rarity.Common, rng), EquipSlot.Helmet);
        Equip(profile, Generate(TestItems.Amulet, 3, Rarity.Epic, rng), EquipSlot.Amulet);
        profile.Equipment.SetActiveWeapon(EquipSlot.Weapon2);

        Assert.True(profile.Backpack.TryAdd(Generate(TestItems.Chest, 2, Rarity.Rare, rng)));
        Assert.True(profile.Backpack.TryAdd(Generate(TestItems.Boots, 1, Rarity.Uncommon, rng)));
        Assert.True(profile.Backpack.TryAdd(Generate(TestItems.Staff, 3, Rarity.Common, rng)));
        Assert.True(profile.Backpack.TryAdd(Generate(TestItems.Sword, 1, Rarity.Epic, rng)));

        // Ассортимент на высшей ступени (3 на level_01), затем один товар куплен: в сохранении два из трёх.
        profile.RestockShop(StockSource(), new Random(777));
        Assert.Equal(PurchaseResult.Bought, profile.Shop!.TryBuy(profile.Shop.Stock[1], profile.Wallet, profile.Backpack));
        Assert.True(profile.RecordEndlessDepth(17));
        return profile;
    }

    private static void Equip(HeroProfile profile, ItemInstance item, EquipSlot slot) =>
        Assert.True(profile.Equipment.TryEquip(item, slot, out _));

    private static void AssertSameProfile(HeroProfile expected, HeroProfile actual)
    {
        Assert.Equal(expected.HeroLevel.Level, actual.HeroLevel.Level);
        Assert.Equal(expected.HeroLevel.Experience, actual.HeroLevel.Experience);
        Assert.Equal(expected.HeroLevel.UnspentPoints, actual.HeroLevel.UnspentPoints);
        Assert.Equal(expected.HeroLevel.Allocated, actual.HeroLevel.Allocated);
        Assert.Equal(expected.Wallet.Amount, actual.Wallet.Amount);
        Assert.Equal(expected.Tiers.HighestByLevel, actual.Tiers.HighestByLevel);
        Assert.Equal(expected.EndlessBest, actual.EndlessBest);

        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
            AssertSameItem(expected.Equipment.Get(slot), actual.Equipment.Get(slot));
        Assert.Equal(expected.Equipment.ActiveWeapon, actual.Equipment.ActiveWeapon);
        Assert.Equal(expected.Equipment.IsShieldActive, actual.Equipment.IsShieldActive);

        Assert.Equal(expected.Backpack.Count, actual.Backpack.Count);
        for (int i = 0; i < expected.Backpack.Count; i++)
            AssertSameItem(expected.Backpack.Items[i], actual.Backpack.Items[i]);

        Assert.Equal(expected.Shop!.Stock.Count, actual.Shop!.Stock.Count);
        for (int i = 0; i < expected.Shop.Stock.Count; i++)
            AssertSameItem(expected.Shop.Stock[i], actual.Shop.Stock[i]);

        Assert.Equal(TestItems.Snapshot(expected.Stats), TestItems.Snapshot(actual.Stats));
    }

    [Fact]
    public void RoundTrip_FullProfile_SameState()
    {
        HeroProfile original = FullProfile();

        SaveResult<HeroProfile> result = RoundTrip(original, out string json);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Empty(result.Warnings);
        AssertSameProfile(original, result.Value);
        Assert.Equal(3, result.Value.HeroLevel.Level);
        Assert.Equal(EquipSlot.Weapon2, result.Value.Equipment.ActiveWeapon);
        Assert.False(result.Value.Equipment.IsShieldActive);
        Assert.Equal(5, result.Value.Backpack.Count);
        Assert.Equal(
            [Rarity.Rare, Rarity.Uncommon, Rarity.Common, Rarity.Epic],
            result.Value.Backpack.Items.Take(4).Select(i => i.Rarity));
        Assert.Equal(2, result.Value.Shop!.Stock.Count);
        Assert.All(result.Value.Shop.Stock, item => Assert.Equal(3, item.Level));
        Assert.Equal(new Dictionary<string, int> { [Level1] = 3, [Level2] = 2 }, result.Value.Tiers.HighestByLevel);
        // Восстановленный профиль сохраняется в тот же текст: ничего не потеряно и не добавлено.
        Assert.Equal(json, SaveSerializer.ToJson(SaveMapper.Capture(result.Value)));
    }

    [Fact]
    public void RoundTrip_ShieldActiveWithMeleeWeapon()
    {
        HeroProfile original = FullProfile();
        original.Equipment.SetActiveWeapon(EquipSlot.Weapon1);
        Assert.True(original.Equipment.IsShieldActive);

        SaveResult<HeroProfile> result = RoundTrip(original, out _);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.True(result.Value.Equipment.IsShieldActive);
        Assert.Equal(EquipSlot.Weapon1, result.Value.Equipment.ActiveWeapon);
        // В оригинале щит включился после остальных предметов, при восстановлении — вместе с ними:
        // порядок сложения модификаторов может отличаться, поэтому итоги сверяются с допуском.
        foreach (StatId id in Enum.GetValues<StatId>())
            Assert.Equal(original.Stats.Get(id), result.Value.Stats.Get(id), 4);
    }

    [Fact]
    public void RoundTrip_NewProfile()
    {
        var original = new HeroProfile(Rules);

        SaveResult<HeroProfile> result = RoundTrip(original, out _);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Empty(result.Warnings);
        AssertSameProfile(original, result.Value);
        Assert.Equal(1, result.Value.HeroLevel.Level);
        Assert.Equal(0, result.Value.Backpack.Count);
        Assert.Empty(result.Value.Tiers.HighestByLevel);
        Assert.Empty(result.Value.Shop!.Stock);
    }

    // Новая игра (стартовые предметы и магазин) → сохранить → загрузить: всё читается обратно без предупреждений.
    [Fact]
    public void RoundTrip_CreateNew_StartingItemsAndShopStock_NoWarnings()
    {
        ProfileRules rules = ClassRules;
        HeroProfile original = HeroProfile.CreateNew(rules, Catalog, HeroClass.Warrior);
        original.RestockShop(StockSource(), new Random(7));
        Assert.NotEmpty(original.Shop!.Stock);

        string json = SaveSerializer.ToJson(SaveMapper.Capture(original));
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(json);
        Assert.True(read.IsSuccess, read.ErrorMessage);
        SaveResult<HeroProfile> result = SaveMapper.Restore(read.Value, rules, Catalog);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Empty(result.Warnings);
        HeroProfile loaded = result.Value;
        foreach (EquipSlot slot in new[] { EquipSlot.Weapon1, EquipSlot.Weapon2, EquipSlot.Shield })
            AssertSameItem(original.Equipment.Get(slot), loaded.Equipment.Get(slot));
        Assert.True(loaded.Equipment.IsShieldActive);
        Assert.Equal(HeroClass.Warrior, loaded.Class);
        Assert.Equal([HeroClass.Warrior], loaded.StartingKitsGiven);
        Assert.Equal(original.Shop.Stock.Count, loaded.Shop!.Stock.Count);
        for (int i = 0; i < original.Shop.Stock.Count; i++)
            AssertSameItem(original.Shop.Stock[i], loaded.Shop.Stock[i]);
        Assert.Equal(0, loaded.Backpack.Count);
    }

    [Fact]
    public void Capture_ShopStockInOrder_WithoutShopEmptyList()
    {
        var profile = new HeroProfile(Rules);
        profile.RestockShop(StockSource(), new Random(5));

        SaveData data = SaveMapper.Capture(profile);

        Assert.Equal(profile.Shop!.Stock.Select(i => i.Base.Id), data.ShopStock!.Select(s => s.BaseId));
        Assert.Equal(profile.Shop.Stock.Select(i => (int)i.Rarity), data.ShopStock!.Select(s => s.Rarity!.Value));
        Assert.Empty(SaveMapper.Capture(new HeroProfile(RulesWithoutShop)).ShopStock!);
    }

    [Fact]
    public void Restore_OldFileWithoutShopStock_EmptyStock_NoWarnings()
    {
        // Файл, записанный до появления магазина: поля shopStock нет вовсе.
        const string oldJson = """
            {
              "version": 1,
              "hero": { "level": 2, "experience": 10, "unspentPoints": 3, "allocated": [] },
              "gold": 250,
              "tiers": { "level_01": 2 },
              "equipment": { "slots": [], "activeWeapon": 1 },
              "backpack": [ { "baseId": "sword", "level": 1, "rarity": 1, "affixes": [] } ]
            }
            """;
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(oldJson);
        Assert.True(read.IsSuccess, read.ErrorMessage);
        Assert.Null(read.Value.ShopStock);

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(read.Value);

        Assert.NotNull(profile.Shop);
        Assert.Empty(profile.Shop.Stock);
        Assert.Equal(1, profile.Backpack.Count);
        Assert.Equal(250, profile.Wallet.Amount);
        Assert.Empty(warnings);
    }

    [Fact]
    public void Restore_ShopStockStale_Skipped_OthersKept()
    {
        SaveData data = Minimal();
        data.ShopStock =
        [
            ItemSave("sword", (int)Rarity.Rare, 2, (Strength.Id, 3f)),
            ItemSave("removed_base"),
            ItemSave("helmet", 99),
            ItemSave("amulet", (int)Rarity.Common, 1, ("removed_affix", 1f)),
        ];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(["sword", "amulet"], profile.Shop!.Stock.Select(i => i.Base.Id));
        Assert.Empty(profile.Shop.Stock[1].Affixes);
        Assert.Equal(0, profile.Backpack.Count);
        Assert.Equal(
            [SaveWarningKind.ItemBaseMissing, SaveWarningKind.RarityUnknown, SaveWarningKind.AffixMissing],
            Kinds(warnings));
        Assert.All(warnings, w => Assert.Contains("магазин", w.Message));
    }

    [Fact]
    public void Restore_ShopStockOverSize_ExtraDropped()
    {
        SaveData data = Minimal();
        data.ShopStock = [ItemSave("sword"), ItemSave("bow"), ItemSave("staff"), ItemSave("helmet"), ItemSave("boots")];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(["sword", "bow", "staff"], profile.Shop!.Stock.Select(i => i.Base.Id));
        Assert.Equal([SaveWarningKind.ShopStockDropped, SaveWarningKind.ShopStockDropped], Kinds(warnings));
    }

    [Fact]
    public void Restore_ShopStockWithoutShopRules_Dropped()
    {
        SaveData data = Minimal();
        data.ShopStock = [ItemSave("sword")];

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, RulesWithoutShop, Catalog);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Null(result.Value.Shop);
        Assert.Equal([SaveWarningKind.ShopStockDropped], Kinds(result.Warnings));
    }

    [Fact]
    public void Capture_StoresIdsAndNumbers()
    {
        var profile = new HeroProfile(Rules);
        var sword = new ItemInstance(TestItems.Sword, 2, Rarity.Uncommon,
            [new AffixRoll(Strength.Id, StatId.Strength, ModifierKind.Flat, 2.5f)]);
        Equip(profile, sword, EquipSlot.Weapon2);

        SaveData data = SaveMapper.Capture(profile);

        Assert.Equal(SaveData.CurrentVersion, data.Version);
        Assert.Equal([1, 2, 3, 4], data.Hero!.Allocated!.Select(a => a.Stat!.Value));
        EquippedSave equipped = Assert.Single(data.Equipment!.Slots!);
        Assert.Equal((int)EquipSlot.Weapon2, equipped.Slot);
        Assert.Equal("sword", equipped.Item!.BaseId);
        Assert.Equal(2, equipped.Item.Level);
        Assert.Equal((int)Rarity.Uncommon, equipped.Item.Rarity);
        AffixSave affix = Assert.Single(equipped.Item.Affixes!);
        Assert.Equal("strength", affix.AffixId);
        Assert.Equal(2.5f, affix.Value);
        Assert.Equal((int)EquipSlot.Weapon1, data.Equipment.ActiveWeapon);
    }

    [Fact]
    public void Restore_ItemBaseMissing_ItemSkipped_OthersKept()
    {
        SaveData data = Minimal();
        data.Backpack = [ItemSave("helmet"), ItemSave("old_sword"), ItemSave("boots")];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(["helmet", "boots"], profile.Backpack.Items.Select(i => i.Base.Id));
        SaveWarning warning = Assert.Single(warnings);
        Assert.Equal(SaveWarningKind.ItemBaseMissing, warning.Kind);
        Assert.Contains("old_sword", warning.Message);
        Assert.Contains("ячейка 1", warning.Message);
    }

    [Fact]
    public void Restore_AffixMissing_OnlyAffixSkipped()
    {
        SaveData data = Minimal();
        data.Backpack = [ItemSave("amulet", (int)Rarity.Rare, 1, ("old_affix", 3f), ("strength", 2f))];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        ItemInstance amulet = Assert.Single(profile.Backpack.Items);
        Assert.Equal(Rarity.Rare, amulet.Rarity);
        AffixRoll affix = Assert.Single(amulet.Affixes);
        // Характеристика и вид берутся из AffixSpec по Id, значение — из сохранения.
        Assert.Equal(new AffixRoll("strength", StatId.Strength, ModifierKind.Flat, 2f), affix);
        SaveWarning warning = Assert.Single(warnings);
        Assert.Equal(SaveWarningKind.AffixMissing, warning.Kind);
        Assert.Contains("old_affix", warning.Message);
    }

    [Fact]
    public void Restore_InvalidAffixes_Skipped()
    {
        SaveData data = Minimal();
        ItemSave item = ItemSave("amulet", (int)Rarity.Epic, 1, ("strength", 1f), ("strength", 2f), ("agility", float.NaN));
        item.Affixes!.Add(new AffixSave { AffixId = "crit" });
        item.Affixes.Add(new AffixSave { Value = 1f });
        data.Backpack = [item];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(["strength"], Assert.Single(profile.Backpack.Items).Affixes.Select(a => a.AffixId));
        Assert.Equal(Enumerable.Repeat(SaveWarningKind.AffixInvalid, 4), Kinds(warnings));
    }

    [Fact]
    public void Restore_InvalidItems_Skipped()
    {
        SaveData data = Minimal();
        data.Backpack =
        [
            ItemSave("helmet", rarity: 9),
            ItemSave("helmet", level: 0),
            new ItemSave { BaseId = "helmet", Level = 1 },
            new ItemSave { Level = 1, Rarity = 1 },
            ItemSave("chest"),
        ];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal("chest", Assert.Single(profile.Backpack.Items).Base.Id);
        Assert.Equal(
            [SaveWarningKind.RarityUnknown, SaveWarningKind.ItemInvalid, SaveWarningKind.ItemInvalid, SaveWarningKind.ItemInvalid],
            Kinds(warnings));
    }

    [Fact]
    public void Restore_EquipSlotProblems_ItemsGoToBackpack()
    {
        SaveData data = Minimal();
        data.Backpack = [ItemSave("boots")];
        data.Equipment = new EquipmentSave
        {
            Slots =
            [
                new EquippedSave { Slot = (int)EquipSlot.Weapon1, Item = ItemSave("sword") },
                new EquippedSave { Slot = (int)EquipSlot.Weapon1, Item = ItemSave("bow") },   // занято повторно
                new EquippedSave { Slot = (int)EquipSlot.Helmet, Item = ItemSave("chest") }, // не тот тип
                new EquippedSave { Slot = 99, Item = ItemSave("amulet") },                    // неизвестное место
                new EquippedSave { Item = ItemSave("helmet") },                               // место не указано
            ],
        };

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal("sword", profile.Equipment.Get(EquipSlot.Weapon1)!.Base.Id);
        Assert.Null(profile.Equipment.Get(EquipSlot.Helmet));
        // Рюкзачный предмет первым, за ним не вставшие на место в порядке записей.
        Assert.Equal(["boots", "bow", "chest", "amulet", "helmet"], profile.Backpack.Items.Select(i => i.Base.Id));
        Assert.Equal(
            [SaveWarningKind.EquipSlotRejected, SaveWarningKind.EquipSlotRejected,
             SaveWarningKind.EquipSlotUnknown, SaveWarningKind.EquipSlotUnknown],
            Kinds(warnings));
    }

    [Fact]
    public void Restore_BackpackOverCapacity_ItemsKept()
    {
        SaveData data = Minimal();
        // Вместимость рюкзака в тестовых правилах — 6.
        data.Backpack = Enumerable.Range(0, 7).Select(_ => ItemSave("helmet")).ToList();
        data.Equipment = new EquipmentSave
        {
            Slots = [new EquippedSave { Slot = (int)EquipSlot.Shield, Item = ItemSave("boots") }],
        };

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        // Предметы игрока не пропадают: всё лишнее ложится сверх вместимости, новые не кладутся, пока не освободится место.
        Assert.Equal(8, profile.Backpack.Count);
        Assert.Equal("boots", profile.Backpack.Items[7].Base.Id);
        Assert.False(profile.Backpack.TryAdd(TestItems.Make(TestItems.Amulet)));
        Assert.Equal(
            [SaveWarningKind.BackpackOverflow, SaveWarningKind.EquipSlotRejected, SaveWarningKind.BackpackOverflow],
            Kinds(warnings));
    }

    [Fact]
    public void Restore_ActiveWeaponInvalid_Weapon1()
    {
        SaveData data = Minimal();
        data.Equipment = new EquipmentSave { ActiveWeapon = (int)EquipSlot.Shield };

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(EquipSlot.Weapon1, profile.Equipment.ActiveWeapon);
        Assert.Equal([SaveWarningKind.ActiveWeaponInvalid], Kinds(warnings));
    }

    [Fact]
    public void Restore_ExcessExperience_LevelsUp()
    {
        SaveData data = Minimal();
        // 1010 = 100 + 150 + 200 + 250 + 300 (с 1 по 6) + 10 остатка.
        data.Hero = new HeroSave { Level = 1, Experience = 1010, UnspentPoints = 2 };

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(6, profile.HeroLevel.Level);
        Assert.Equal(10, profile.HeroLevel.Experience);
        Assert.Equal(2 + 5 * 3, profile.HeroLevel.UnspentPoints);
        Assert.Empty(warnings);
    }

    [Fact]
    public void Restore_TierAboveMax_Clamped_InvalidSkipped()
    {
        SaveData data = Minimal();
        data.Tiers = new Dictionary<string, int> { [Level1] = 9, [Level2] = 2, ["level_03"] = 0, [" "] = 2 };

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(new Dictionary<string, int> { [Level1] = 3, [Level2] = 2 }, profile.Tiers.HighestByLevel);
        Assert.Equal([SaveWarningKind.TierClamped, SaveWarningKind.TierInvalid, SaveWarningKind.TierInvalid], Kinds(warnings));
    }

    [Fact]
    public void Restore_AllocatedUnknownStats_Skipped()
    {
        SaveData data = Minimal();
        data.Hero!.Allocated =
        [
            new AllocatedSave { Stat = (int)StatId.Endurance, Points = 2 },
            new AllocatedSave { Stat = 99, Points = 1 },
            new AllocatedSave { Stat = (int)StatId.MaxHealth, Points = 1 },
            new AllocatedSave { Stat = (int)StatId.Endurance, Points = 5 },
            new AllocatedSave { Points = 1 },
        ];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(2, profile.HeroLevel.AllocatedTo(StatId.Endurance));
        Assert.Equal(4f, profile.Stats.Get(StatId.Endurance));
        Assert.Equal(Enumerable.Repeat(SaveWarningKind.StatUnknown, 4), Kinds(warnings));
    }

    [Fact]
    public void Restore_MissingOptionalCollections_Empty()
    {
        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(Minimal());

        Assert.Equal(0, profile.Backpack.Count);
        Assert.Empty(profile.Tiers.HighestByLevel);
        Assert.Equal(EquipSlot.Weapon1, profile.Equipment.ActiveWeapon);
        Assert.Empty(profile.Shop!.Stock);
        Assert.Empty(warnings);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 0)]
    [InlineData(1, -1, 0, 0, 0)]
    [InlineData(1, 0, -1, 0, 0)]
    [InlineData(1, 0, 0, -1, 0)]
    [InlineData(1, 0, 0, 0, -1)]
    [InlineData(int.MaxValue, 0, 0, 0, 0)]
    public void Restore_BrokenHeroValues_Corrupted(int level, int experience, int unspent, int gold, int allocated)
    {
        SaveData data = Minimal();
        data.Hero = new HeroSave
        {
            Level = level,
            Experience = experience,
            UnspentPoints = unspent,
            Allocated = [new AllocatedSave { Stat = (int)StatId.Strength, Points = allocated }],
        };
        data.Gold = gold;

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, Rules, Catalog);

        Assert.False(result.IsSuccess);
        Assert.Equal(SaveError.Corrupted, result.Error);
        Assert.NotEmpty(result.ErrorMessage);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Restore_LevelOverflowInLevelUp_Corrupted()
    {
        // Стоимость уровня не растёт: лишний опыт поднимает уровень выше int.MaxValue внутри FromState.
        var flatLevels = new LevelRules(100, 0, 3);
        var rules = new ProfileRules(SaveTestData.Stats, flatLevels, Difficulty);
        SaveData data = Minimal();
        data.Hero = new HeroSave { Level = int.MaxValue, Experience = 100, UnspentPoints = 0 };

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, rules, Catalog);

        Assert.False(result.IsSuccess);
        Assert.Equal(SaveError.Corrupted, result.Error);
    }

    [Theory]
    [InlineData(int.MaxValue, 5, 0)]
    [InlineData(int.MaxValue, 0, 1)]
    [InlineData(int.MaxValue / 2 + 1, int.MaxValue / 2 + 1, 0)]
    public void Restore_PointsSumOverflow_Corrupted(int strength, int agility, int unspent)
    {
        SaveData data = Minimal();
        data.Hero = new HeroSave
        {
            Level = 1,
            Experience = 0,
            UnspentPoints = unspent,
            Allocated =
            [
                new AllocatedSave { Stat = (int)StatId.Strength, Points = strength },
                new AllocatedSave { Stat = (int)StatId.Agility, Points = agility },
            ],
        };

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, Rules, Catalog);

        Assert.False(result.IsSuccess);
        Assert.Equal(SaveError.Corrupted, result.Error);
    }

    [Fact]
    public void Restore_PointsSumAtIntMax_LoadsAndResets()
    {
        SaveData data = Minimal();
        data.Hero = new HeroSave
        {
            Level = 1,
            Experience = 0,
            UnspentPoints = 5,
            Allocated = [new AllocatedSave { Stat = (int)StatId.Strength, Points = int.MaxValue - 5 }],
        };

        (HeroProfile profile, _) = RestoreOk(data);

        Assert.Equal(int.MaxValue - 5, profile.HeroLevel.ResetAllocation());
        Assert.Equal(int.MaxValue, profile.HeroLevel.UnspentPoints);
    }

    [Fact]
    public void Restore_MissingField_And_Version()
    {
        SaveData noHero = Minimal();
        noHero.Hero = null;
        SaveData newer = Minimal();
        newer.Version = SaveData.CurrentVersion + 1;
        SaveData zero = Minimal();
        zero.Version = 0;

        Assert.Equal(SaveError.MissingField, SaveMapper.Restore(noHero, Rules, Catalog).Error);
        Assert.Equal(SaveError.UnsupportedVersion, SaveMapper.Restore(newer, Rules, Catalog).Error);
        Assert.Equal(SaveError.Corrupted, SaveMapper.Restore(zero, Rules, Catalog).Error);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => SaveMapper.Capture(null!));
        Assert.Throws<ArgumentNullException>(() => SaveMapper.Restore(null!, Rules, Catalog));
        Assert.Throws<ArgumentNullException>(() => SaveMapper.Restore(Minimal(), null!, Catalog));
        Assert.Throws<ArgumentNullException>(() => SaveMapper.Restore(Minimal(), Rules, null!));
    }

    // ---------- Именные предметы ----------

    [Fact]
    public void RoundTrip_NamedItems_BackpackEquipmentShop_SameNamedIdAndAffixes()
    {
        var profile = new HeroProfile(Rules);
        ItemInstance blade = NamedBlade.Create(3);
        ItemInstance amulet = NamedAmulet.Create(2);
        ItemInstance ordinary = Generate(TestItems.Bow, 2, Rarity.Rare, new Random(5));
        Equip(profile, blade, EquipSlot.Weapon1);
        Assert.True(profile.Backpack.TryAdd(amulet));
        Assert.True(profile.Backpack.TryAdd(ordinary));

        SaveResult<HeroProfile> result = RoundTripWithNamed(profile, out string json);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Empty(result.Warnings);
        HeroProfile back = result.Value;
        AssertSameNamedItem(blade, back.Equipment.Get(EquipSlot.Weapon1));
        AssertSameNamedItem(amulet, back.Backpack.Items[0]);
        AssertSameNamedItem(ordinary, back.Backpack.Items[1]);
        Assert.Equal(4, back.Backpack.Items[0].Affixes.Count);
        Assert.Contains("\"namedId\": \"dawn_blade\"", json);
        // У обычного предмета поля нет вовсе: null не пишется.
        Assert.Equal(2, json.Split("namedId").Length - 1);
    }

    [Fact]
    public void Restore_NamedInShopStock_KeptWithNamedId()
    {
        // Сам магазин именных не продаёт (Restock собирает из баз), но запись в файле читается тем же путём.
        SaveData data = Minimal();
        ItemSave stock = ItemSave("sword", (int)Rarity.Epic, 2, ("crit", 0.044f), ("strength", 4.4f));
        stock.NamedId = "dawn_blade";
        data.ShopStock = [stock];

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, Rules, CatalogWithNamed);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Empty(result.Warnings);
        ItemInstance item = Assert.Single(result.Value.Shop!.Stock);
        Assert.Equal("dawn_blade", item.NamedId);
        Assert.Equal([0.044f, 4.4f], item.Affixes.Select(a => a.Value));
        Assert.Equal("dawn_blade", Assert.Single(SaveMapper.Capture(result.Value).ShopStock!).NamedId);
    }

    [Fact]
    public void Restore_NamedValuesFromFile_NotRecomputedFromSpec()
    {
        // Сохранение хранит то, что выпало: значения бонусов не пересчитываются по текущей записи именного.
        SaveData data = Minimal();
        ItemSave saved = ItemSave("sword", (int)Rarity.Epic, 1, ("crit", 0.01f));
        saved.NamedId = "dawn_blade";
        data.Backpack = [saved];

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, Rules, CatalogWithNamed);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        ItemInstance item = Assert.Single(result.Value.Backpack.Items);
        Assert.Equal("dawn_blade", item.NamedId);
        AffixRoll affix = Assert.Single(item.Affixes);
        Assert.Equal(0.01f, affix.Value);
    }

    [Fact]
    public void Restore_NamedMissing_ItemSkipped_Warning()
    {
        SaveData data = Minimal();
        ItemSave gone = ItemSave("sword", (int)Rarity.Epic, 1, ("strength", 2f));
        gone.NamedId = "old_named";
        ItemSave empty = ItemSave("amulet", (int)Rarity.Epic);
        empty.NamedId = " ";
        ItemSave equipped = ItemSave("bow", (int)Rarity.Epic);
        equipped.NamedId = "old_bow";
        data.Backpack = [ItemSave("helmet"), gone, empty];
        data.Equipment = new EquipmentSave { Slots = [new EquippedSave { Slot = (int)EquipSlot.Weapon2, Item = equipped }] };

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, Rules, CatalogWithNamed);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal(["helmet"], result.Value.Backpack.Items.Select(i => i.Base.Id));
        Assert.Null(result.Value.Equipment.Get(EquipSlot.Weapon2));
        Assert.Equal([SaveWarningKind.NamedItemMissing, SaveWarningKind.NamedItemMissing, SaveWarningKind.NamedItemMissing], Kinds(result.Warnings));
        Assert.Contains("old_named", result.Warnings[0].Message);
        Assert.Contains("ячейка 1", result.Warnings[0].Message);
        Assert.Contains("old_bow", result.Warnings[2].Message);
    }

    [Fact]
    public void Restore_Named_CatalogWithoutNamed_Skipped()
    {
        // Справочник без именных (старый конструктор, метод интерфейса по умолчанию) не знает ни одного именного.
        SaveData data = Minimal();
        ItemSave saved = ItemSave("sword", (int)Rarity.Epic);
        saved.NamedId = "dawn_blade";
        data.Backpack = [saved, ItemSave("boots")];

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(["boots"], profile.Backpack.Items.Select(i => i.Base.Id));
        Assert.Equal([SaveWarningKind.NamedItemMissing], Kinds(warnings));
    }

    [Fact]
    public void Restore_OldFileWithoutNamedId_OrdinaryItems()
    {
        SaveData data = Minimal();
        data.Backpack = [ItemSave("sword", (int)Rarity.Epic, 1, ("strength", 2f))];

        SaveResult<HeroProfile> result = SaveMapper.Restore(data, Rules, CatalogWithNamed);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Empty(result.Warnings);
        Assert.Null(Assert.Single(result.Value.Backpack.Items).NamedId);
    }

    // ---------- Рекорд бесконечного режима ----------

    [Fact]
    public void RoundTrip_EndlessBest_Kept()
    {
        var original = new HeroProfile(Rules);
        original.RecordEndlessDepth(12);

        SaveResult<HeroProfile> result = RoundTrip(original, out string json);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Empty(result.Warnings);
        Assert.Equal(12, result.Value.EndlessBest);
        Assert.Contains("\"endlessBest\": 12", json);
    }

    [Fact]
    public void Restore_OldFileWithoutEndlessBest_Zero_NoWarnings()
    {
        // Файл, записанный до бесконечного режима: поля endlessBest нет вовсе.
        const string oldJson = """
            {
              "version": 2,
              "hero": { "level": 1, "experience": 0, "unspentPoints": 0 },
              "gold": 5
            }
            """;
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(oldJson);
        Assert.True(read.IsSuccess, read.ErrorMessage);
        Assert.Null(read.Value.EndlessBest);

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(read.Value);

        Assert.Equal(0, profile.EndlessBest);
        Assert.Empty(warnings);
    }

    [Fact]
    public void Restore_NegativeEndlessBest_ZeroWithWarning()
    {
        SaveData data = Minimal();
        data.EndlessBest = -3;

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data);

        Assert.Equal(0, profile.EndlessBest);
        Assert.Equal([SaveWarningKind.EndlessBestInvalid], Kinds(warnings));
    }

    [Fact]
    public void Capture_NewProfile_EndlessBestZero()
    {
        Assert.Equal(0, SaveMapper.Capture(new HeroProfile(Rules)).EndlessBest);
    }
}
