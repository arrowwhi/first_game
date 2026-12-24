using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Core.Tests.Items;

namespace Game.Core.Tests.Progression;

public class HeroProfileTests
{
    // Стоимость уровней: 1→2 — 100, 2→3 — 150. Три очка за уровень. Стартовая Выносливость 2.
    private static readonly LevelRules Levels = new(baseCost: 100, costPerLevel: 50, pointsPerLevel: 3,
        new Dictionary<StatId, float> { [StatId.Endurance] = 2f });

    // Здоровье = 100 + 10 за единицу Выносливости.
    private static readonly StatRules Stats = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
    });

    private static readonly DifficultyRules Difficulty = new(Enumerable.Range(1, 3)
        .Select(i => new TierSpec(i, i, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })));

    private static readonly ProfileRules Rules = new(Stats, Levels, Difficulty, backpackCapacity: 5);

    private static readonly ShopRules ShopRules = new(4, new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Rare] = 1f });

    private static readonly PriceRules Prices = new(100, 0.25f, new Dictionary<Rarity, float>
    {
        [Rarity.Common] = 1f,
        [Rarity.Uncommon] = 2f,
        [Rarity.Rare] = 4f,
        [Rarity.Epic] = 8f,
    }, 0.25f);

    private static readonly ProfileRules ShopProfileRules = new(Stats, Levels, Difficulty, backpackCapacity: 5, ShopRules, Prices);

    private static readonly ShopStockSource Source = new(
        [TestItems.Sword, TestItems.Helmet, TestItems.Amulet],
        _ => [new AffixSpec("strength", StatId.Strength, ModifierKind.Flat, 1f, 3f)]);

    private static string Print(ItemInstance item) =>
        $"{item.Base.Id}/{item.Level}/{item.Rarity}/" + string.Join(",", item.Affixes.Select(a => $"{a.AffixId}={a.Value}"));

    [Fact]
    public void New_EmptyProfile_StatsFromStartingBase()
    {
        var profile = new HeroProfile(Rules);

        Assert.Same(Rules, profile.Rules);
        Assert.Equal(1, profile.HeroLevel.Level);
        Assert.Same(Levels, profile.HeroLevel.Rules);
        Assert.Equal(0, profile.Wallet.Amount);
        Assert.Empty(profile.Tiers.HighestByLevel);
        Assert.Same(Difficulty, profile.Tiers.Rules);
        Assert.Equal(5, profile.Backpack.Capacity);
        Assert.Equal(0, profile.Backpack.Count);
        Assert.All(Enum.GetValues<EquipSlot>(), slot => Assert.Null(profile.Equipment.Get(slot)));
        Assert.Equal(2f, profile.Stats.Get(StatId.Endurance));
        Assert.Equal(120f, profile.Stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void EndlessBest_NewProfileZero_RecordOnlyGrows()
    {
        var profile = new HeroProfile(Rules);
        Assert.Equal(0, profile.EndlessBest);

        Assert.True(profile.RecordEndlessDepth(5));
        Assert.Equal(5, profile.EndlessBest);
        Assert.False(profile.RecordEndlessDepth(5));
        Assert.False(profile.RecordEndlessDepth(3));
        Assert.Equal(5, profile.EndlessBest);
        Assert.False(profile.RecordEndlessDepth(0));
        Assert.True(profile.RecordEndlessDepth(6));
        Assert.Equal(6, profile.EndlessBest);
        Assert.Throws<ArgumentOutOfRangeException>(() => profile.RecordEndlessDepth(-1));
        Assert.Equal(6, profile.EndlessBest);
    }

    [Fact]
    public void EndlessBest_FromParts()
    {
        var profile = new HeroProfile(Rules, new HeroLevel(Levels), new Wallet(), new DifficultyTiers(Difficulty), endlessBest: 9);

        Assert.Equal(9, profile.EndlessBest);
        Assert.False(profile.RecordEndlessDepth(9));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HeroProfile(Rules, new HeroLevel(Levels), new Wallet(), new DifficultyTiers(Difficulty), endlessBest: -1));
    }

    [Fact]
    public void Allocate_UpdatesStats()
    {
        var profile = new HeroProfile(Rules);
        profile.HeroLevel.AddExperience(100);

        Assert.True(profile.HeroLevel.TryAllocate(StatId.Endurance, 3));

        Assert.Equal(5f, profile.Stats.Get(StatId.Endurance));
        Assert.Equal(150f, profile.Stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void ResetAllocation_UpdatesStats()
    {
        var profile = new HeroProfile(Rules);
        profile.HeroLevel.AddExperience(100);
        profile.HeroLevel.TryAllocate(StatId.Endurance, 3);

        profile.HeroLevel.ResetAllocation();

        Assert.Equal(2f, profile.Stats.Get(StatId.Endurance));
        Assert.Equal(120f, profile.Stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void Equipment_ModifiesSameStats()
    {
        var profile = new HeroProfile(Rules);
        ItemInstance helmet = TestItems.Make(TestItems.Helmet);

        Assert.True(profile.Equipment.TryEquip(helmet, EquipSlot.Helmet, out _));

        Assert.Equal(5f, profile.Stats.Get(StatId.Armor));
    }

    [Fact]
    public void FromParts_AppliesRestoredPoints()
    {
        HeroLevel hero = HeroLevel.FromState(Levels, 3, 10, 1, new Dictionary<StatId, int> { [StatId.Endurance] = 4 });

        var profile = new HeroProfile(Rules, hero, new Wallet(50), new DifficultyTiers(Difficulty));

        Assert.Same(hero, profile.HeroLevel);
        Assert.Equal(50, profile.Wallet.Amount);
        Assert.Equal(6f, profile.Stats.Get(StatId.Endurance));
        Assert.Equal(160f, profile.Stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void FromParts_OtherRules_Throws()
    {
        var otherLevels = new LevelRules(100, 50, 3);
        // Те же числа, но другой объект: профиль требует именно свои правила.
        var otherDifficulty = new DifficultyRules([Difficulty.Tier(1)]);

        var ex = Assert.Throws<ArgumentException>(() =>
            new HeroProfile(Rules, new HeroLevel(otherLevels), new Wallet(), new DifficultyTiers(Difficulty)));
        Assert.Equal("heroLevel", ex.ParamName);

        ex = Assert.Throws<ArgumentException>(() =>
            new HeroProfile(Rules, new HeroLevel(Levels), new Wallet(), new DifficultyTiers(otherDifficulty)));
        Assert.Equal("tiers", ex.ParamName);
    }

    [Fact]
    public void Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new HeroProfile(null!));
        Assert.Throws<ArgumentNullException>(() => new HeroProfile(Rules, null!, new Wallet(), new DifficultyTiers(Difficulty)));
        Assert.Throws<ArgumentNullException>(() => new HeroProfile(Rules, new HeroLevel(Levels), null!, new DifficultyTiers(Difficulty)));
        Assert.Throws<ArgumentNullException>(() => new HeroProfile(Rules, new HeroLevel(Levels), new Wallet(), null!));
    }

    [Fact]
    public void Shop_FromRules_EmptyStock_NoShopWithoutRules()
    {
        var profile = new HeroProfile(ShopProfileRules);

        Assert.NotNull(profile.Shop);
        Assert.Same(ShopRules, profile.Shop.Rules);
        Assert.Same(Prices, profile.Shop.Prices);
        Assert.Empty(profile.Shop.Stock);
        Assert.True(ShopProfileRules.HasShop);

        Assert.Null(new HeroProfile(Rules).Shop);
        Assert.False(Rules.HasShop);
        Assert.Throws<InvalidOperationException>(() => new HeroProfile(Rules).RestockShop(Source, new Random(1)));
    }

    [Fact]
    public void RestockShop_LevelFromHighestTier_Deterministic()
    {
        var a = new HeroProfile(ShopProfileRules);
        a.Tiers.MarkCleared("level_01", 1);
        a.Tiers.MarkCleared("level_02", 1);
        a.Tiers.MarkCleared("level_02", 2);
        var b = new HeroProfile(ShopProfileRules);
        b.Tiers.MarkCleared("level_03", 1);
        b.Tiers.MarkCleared("level_03", 2);

        a.RestockShop(Source, new Random(99));
        b.RestockShop(Source, new Random(99));

        // Высшая ступень у обоих — 3: уровень предметов 3, и при одном зерне ассортимент тот же.
        Assert.Equal(4, a.Shop!.Stock.Count);
        Assert.All(a.Shop.Stock, item => Assert.Equal(3, item.Level));
        Assert.Equal(a.Shop.Stock.Select(Print), b.Shop!.Stock.Select(Print));

        var fresh = new HeroProfile(ShopProfileRules);
        fresh.RestockShop(Source, new Random(99));
        Assert.All(fresh.Shop!.Stock, item => Assert.Equal(1, item.Level));
    }

    [Fact]
    public void RestockShop_RarityFloorFromHighestTier()
    {
        // Пол ступени 1 — только обычный, ступени 2 — только эпический: магазин берёт пол высшей открытой ступени.
        var difficulty = new DifficultyRules(
        [
            new TierSpec(1f, 1f, new Dictionary<Rarity, float> { [Rarity.Common] = 1f }),
            new TierSpec(1f, 1f, new Dictionary<Rarity, float> { [Rarity.Epic] = 1f }),
        ]);
        var rules = new ProfileRules(Stats, Levels, difficulty, backpackCapacity: 5, ShopRules, Prices);

        var fresh = new HeroProfile(rules);
        fresh.RestockShop(Source, new Random(99));
        // Ступень 1: тот же ассортимент, что у правил без пола (одна ступень тех же весов).
        var reference = new HeroProfile(ShopProfileRules);
        reference.RestockShop(Source, new Random(99));
        Assert.Equal(reference.Shop!.Stock.Select(Print), fresh.Shop!.Stock.Select(Print));

        var advanced = new HeroProfile(rules);
        advanced.Tiers.MarkCleared("level_01", 1);
        advanced.RestockShop(Source, new Random(99));
        Assert.All(advanced.Shop!.Stock, item =>
        {
            Assert.Equal(2, item.Level);
            Assert.Equal(Rarity.Epic, item.Rarity);
        });
    }

    [Fact]
    public void ShopStock_ChangesOnlyByBuyAndRestock()
    {
        var profile = new HeroProfile(ShopProfileRules);
        profile.RestockShop(Source, new Random(7));
        ItemInstance[] before = profile.Shop!.Stock.ToArray();

        // Опыт, очки, золото, ступени и рюкзак ассортимент не трогают.
        profile.HeroLevel.AddExperience(300);
        profile.HeroLevel.TryAllocate(StatId.Endurance, 1);
        profile.Wallet.Add(5000);
        profile.Tiers.MarkCleared("level_01", 1);
        profile.Backpack.TryAdd(new ItemInstance(TestItems.Boots, 1, Rarity.Common, []));
        Assert.Equal(before, profile.Shop.Stock);

        Assert.Equal(PurchaseResult.Bought, profile.Shop.TryBuy(before[2], profile.Wallet, profile.Backpack));
        Assert.Equal(before.Where((_, i) => i != 2), profile.Shop.Stock);

        profile.RestockShop(Source, new Random(8));
        Assert.Equal(4, profile.Shop.Stock.Count);
        Assert.All(profile.Shop.Stock, item => Assert.DoesNotContain(item, before));
    }

    [Fact]
    public void FromParts_ShopStock_Restored_OrRejectedWithoutShop()
    {
        var item = new ItemInstance(TestItems.Helmet, 2, Rarity.Rare, []);

        var profile = new HeroProfile(ShopProfileRules, new HeroLevel(Levels), new Wallet(), new DifficultyTiers(Difficulty), [item]);
        Assert.Same(item, Assert.Single(profile.Shop!.Stock));

        var ex = Assert.Throws<ArgumentException>(() =>
            new HeroProfile(Rules, new HeroLevel(Levels), new Wallet(), new DifficultyTiers(Difficulty), [item]));
        Assert.Equal("shopStock", ex.ParamName);
        Assert.Null(new HeroProfile(Rules, new HeroLevel(Levels), new Wallet(), new DifficultyTiers(Difficulty), []).Shop);
        Assert.Throws<ArgumentException>(() => new HeroProfile(ShopProfileRules, new HeroLevel(Levels), new Wallet(),
            new DifficultyTiers(Difficulty), Enumerable.Range(0, 5).Select(_ => new ItemInstance(TestItems.Sword, 1, Rarity.Common, []))));
    }

    [Fact]
    public void ProfileRules_ShopAndPricesTogether()
    {
        var ex = Assert.Throws<ArgumentException>(() => new ProfileRules(Stats, Levels, Difficulty, 5, ShopRules, null));
        Assert.Equal("prices", ex.ParamName);
        ex = Assert.Throws<ArgumentException>(() => new ProfileRules(Stats, Levels, Difficulty, 5, null, Prices));
        Assert.Equal("shop", ex.ParamName);
        Assert.Null(Rules.Shop);
        Assert.Null(Rules.Prices);
    }

    [Fact]
    public void ProfileRules_Validates()
    {
        Assert.Throws<ArgumentNullException>(() => new ProfileRules(null!, Levels, Difficulty));
        Assert.Throws<ArgumentNullException>(() => new ProfileRules(Stats, null!, Difficulty));
        Assert.Throws<ArgumentNullException>(() => new ProfileRules(Stats, Levels, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProfileRules(Stats, Levels, Difficulty, backpackCapacity: 0));
        Assert.Equal(Backpack.DefaultCapacity, new ProfileRules(Stats, Levels, Difficulty).BackpackCapacity);
    }
}

public class HeroProfileCreateNewTests
{
    private static readonly LevelRules Levels = new(100, 50, 3);
    private static readonly StatRules Stats = new(new Dictionary<StatId, DerivedStatRule>());
    private static readonly DifficultyRules Difficulty = new([new TierSpec(1, 1, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })]);

    private static readonly Game.Core.Save.ItemCatalog Catalog = new(
        [TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield, TestItems.Helmet], []);

    private static readonly ProfileRules Rules = TestClasses.Rules(Stats, Levels, Difficulty, 5);

    // Правила с одним классом и заданным набором: для проверок неверных данных.
    private static ProfileRules RulesWith(HeroClass heroClass, bool hasShieldSlot, params StartingItem[] items) =>
        new(Stats, Levels, Difficulty, 5, [new HeroClassSpec(heroClass, hasShieldSlot, items)], heroClass, 0.7f);

    [Fact]
    public void CreateNew_Warrior_SwordAndShieldWithoutAffixes()
    {
        HeroProfile profile = HeroProfile.CreateNew(Rules, Catalog, HeroClass.Warrior);

        Assert.Equal(HeroClass.Warrior, profile.Class);
        Assert.Equal(HeroClass.Warrior, profile.Equipment.Class);
        Assert.True(profile.Equipment.HasShieldSlot);
        Assert.Equal([HeroClass.Warrior], profile.StartingKitsGiven);
        ItemInstance sword = profile.Equipment.Get(EquipSlot.Weapon1)!;
        Assert.Same(TestItems.Sword, sword.Base);
        Assert.Equal(1, sword.Level);
        Assert.Equal(Rarity.Common, sword.Rarity);
        Assert.Empty(sword.Affixes);
        Assert.Null(profile.Equipment.Get(EquipSlot.Weapon2));
        ItemInstance shield = profile.Equipment.Get(EquipSlot.Shield)!;
        Assert.Same(TestItems.Shield, shield.Base);
        Assert.Empty(shield.Affixes);
        Assert.Equal(EquipSlot.Weapon1, profile.Equipment.ActiveWeapon);
        // Меч в активном месте — бонусы щита действуют сразу: прочность щита из предмета на характеристиках.
        Assert.True(profile.Equipment.IsShieldActive);
        Assert.Equal(50f, profile.Stats.Get(StatId.ShieldDurability), 3);
        Assert.Equal(0, profile.Backpack.Count);
        Assert.Equal(1, profile.HeroLevel.Level);
    }

    [Theory]
    [InlineData(HeroClass.Archer, "bow")]
    [InlineData(HeroClass.Mage, "staff")]
    public void CreateNew_ArcherAndMage_OwnWeaponNoShieldSlot(HeroClass heroClass, string weaponId)
    {
        HeroProfile profile = HeroProfile.CreateNew(Rules, Catalog, heroClass);

        Assert.Equal(heroClass, profile.Class);
        Assert.False(profile.Equipment.HasShieldSlot);
        Assert.Equal(weaponId, profile.Equipment.Get(EquipSlot.Weapon1)!.Base.Id);
        Assert.Null(profile.Equipment.Get(EquipSlot.Weapon2));
        Assert.Null(profile.Equipment.Get(EquipSlot.Shield));
        Assert.Equal([heroClass], profile.StartingKitsGiven);
    }

    [Fact]
    public void CreateNew_WithShopRules_StartingItemsAndShop()
    {
        var shop = new ShopRules(3, new Dictionary<Rarity, float> { [Rarity.Common] = 1f });
        var prices = new PriceRules(100, 0.25f, new Dictionary<Rarity, float>
            { [Rarity.Common] = 1f, [Rarity.Uncommon] = 1.5f, [Rarity.Rare] = 2f, [Rarity.Epic] = 3f }, 0.25f);
        ProfileRules rules = TestClasses.Rules(Stats, Levels, Difficulty, 5, shop, prices);

        HeroProfile profile = HeroProfile.CreateNew(rules, Catalog, HeroClass.Warrior);

        Assert.NotNull(profile.Equipment.Get(EquipSlot.Weapon1));
        Assert.NotNull(profile.Equipment.Get(EquipSlot.Shield));
        Assert.NotNull(profile.Shop);
        Assert.Same(shop, profile.Shop.Rules);
        Assert.Empty(profile.Shop.Stock);
    }

    [Fact]
    public void CreateNew_ClassNotInRules_Throws()
    {
        ProfileRules warriorOnly = RulesWith(HeroClass.Warrior, true);
        Assert.Equal("heroClass", Assert.Throws<ArgumentException>(
            () => HeroProfile.CreateNew(warriorOnly, Catalog, HeroClass.Mage)).ParamName);
        // Правила без классов: новой игры нет, профиль без класса собирают конструктором.
        Assert.Throws<ArgumentException>(() => HeroProfile.CreateNew(new ProfileRules(Stats, Levels, Difficulty), Catalog, HeroClass.None));
    }

    [Fact]
    public void CreateNew_UnknownBase_ThrowsWithId()
    {
        ProfileRules rules = RulesWith(HeroClass.Warrior, true, new StartingItem(EquipSlot.Weapon1, "axe", Rarity.Common, 1));
        var ex = Assert.Throws<ArgumentException>(() => HeroProfile.CreateNew(rules, Catalog, HeroClass.Warrior));
        Assert.Contains("axe", ex.Message);
    }

    [Fact]
    public void CreateNew_ShieldInWeaponSlot_Throws()
    {
        ProfileRules rules = RulesWith(HeroClass.Warrior, true, new StartingItem(EquipSlot.Weapon1, "shield", Rarity.Common, 1));
        var ex = Assert.Throws<ArgumentException>(() => HeroProfile.CreateNew(rules, Catalog, HeroClass.Warrior));
        Assert.Contains("shield", ex.Message);
    }

    [Fact]
    public void CreateNew_ForeignClassWeaponInKit_Throws()
    {
        ProfileRules rules = RulesWith(HeroClass.Warrior, true, new StartingItem(EquipSlot.Weapon1, "bow", Rarity.Common, 1));
        var ex = Assert.Throws<ArgumentException>(() => HeroProfile.CreateNew(rules, Catalog, HeroClass.Warrior));
        Assert.Contains("bow", ex.Message);
    }

    [Fact]
    public void CreateNew_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => HeroProfile.CreateNew(null!, Catalog, HeroClass.Warrior));
        Assert.Throws<ArgumentNullException>(() => HeroProfile.CreateNew(Rules, null!, HeroClass.Warrior));
    }

    [Fact]
    public void HeroClassSpec_Validates()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeroClassSpec(HeroClass.None, false, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeroClassSpec((HeroClass)9, false, []));
        Assert.Throws<ArgumentNullException>(() => new HeroClassSpec(HeroClass.Mage, false, null!));
        Assert.Throws<ArgumentNullException>(() => new HeroClassSpec(HeroClass.Mage, false, [null!]));
        // Два предмета в одном месте.
        Assert.Throws<ArgumentException>(() => new HeroClassSpec(HeroClass.Warrior, true,
        [
            new StartingItem(EquipSlot.Weapon1, "sword", Rarity.Common, 1),
            new StartingItem(EquipSlot.Weapon1, "sword", Rarity.Common, 1),
        ]));
        // Щит у класса без слота щита и набор вне мест оружия и щита.
        Assert.Throws<ArgumentException>(() => new HeroClassSpec(HeroClass.Archer, false,
            [new StartingItem(EquipSlot.Shield, "shield", Rarity.Common, 1)]));
        Assert.Throws<ArgumentException>(() => new HeroClassSpec(HeroClass.Warrior, true,
            [new StartingItem(EquipSlot.Helmet, "helmet", Rarity.Common, 1)]));

        var items = new List<StartingItem> { new(EquipSlot.Weapon1, "sword", Rarity.Common, 1) };
        var spec = new HeroClassSpec(HeroClass.Warrior, true, items);
        items.Clear();
        Assert.Single(spec.StartingItems);
    }

    [Fact]
    public void ProfileRules_Classes_Validated()
    {
        ProfileRules none = new(Stats, Levels, Difficulty);
        Assert.False(none.HasClasses);
        Assert.Empty(none.Classes);
        Assert.Equal(HeroClass.None, none.DefaultClass);

        Assert.True(Rules.HasClasses);
        Assert.Equal(HeroClass.Warrior, Rules.DefaultClass);
        Assert.Equal(0.7f, Rules.OwnClassItemChance);
        Assert.Same(TestClasses.Archer, Rules.FindClass(HeroClass.Archer));
        Assert.Null(Rules.FindClass(HeroClass.None));

        Assert.Throws<ArgumentNullException>(() => new ProfileRules(Stats, Levels, Difficulty, 5, null!, HeroClass.Warrior, 0.7f));
        Assert.Throws<ArgumentNullException>(() => new ProfileRules(Stats, Levels, Difficulty, 5, [null!], HeroClass.Warrior, 0.7f));
        Assert.Throws<ArgumentException>(() => new ProfileRules(Stats, Levels, Difficulty, 5, [], HeroClass.Warrior, 0.7f));
        Assert.Throws<ArgumentException>(() => new ProfileRules(Stats, Levels, Difficulty, 5,
            [TestClasses.Warrior, TestClasses.Warrior], HeroClass.Warrior, 0.7f));
        Assert.Equal("defaultClass", Assert.Throws<ArgumentException>(() => new ProfileRules(Stats, Levels, Difficulty, 5,
            [TestClasses.Archer], HeroClass.Warrior, 0.7f)).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProfileRules(Stats, Levels, Difficulty, 5,
            TestClasses.All, HeroClass.Warrior, 1.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProfileRules(Stats, Levels, Difficulty, 5,
            TestClasses.All, HeroClass.Warrior, float.NaN));
        Assert.Throws<ArgumentException>(() => new ProfileRules(Stats, Levels, Difficulty, 5,
            TestClasses.All, HeroClass.Warrior, 0.7f, new ShopRules(1, new Dictionary<Rarity, float> { [Rarity.Common] = 1f }), null));

        var classes = new List<HeroClassSpec>(TestClasses.All);
        ProfileRules copy = new(Stats, Levels, Difficulty, 5, classes, HeroClass.Warrior, 0.7f);
        classes.Clear();
        Assert.Equal(3, copy.Classes.Count);
    }

    [Fact]
    public void Constructor_ClassMustBeInRules()
    {
        var level = new HeroLevel(Levels);
        var tiers = new DifficultyTiers(Difficulty);
        // По умолчанию — класс по умолчанию правил, набор не выдан.
        var byDefault = new HeroProfile(Rules);
        Assert.Equal(HeroClass.Warrior, byDefault.Class);
        Assert.Empty(byDefault.StartingKitsGiven);
        Assert.Equal(HeroClass.None, new HeroProfile(new ProfileRules(Stats, Levels, Difficulty)).Class);

        Assert.Throws<ArgumentException>(() => new HeroProfile(Rules, level, new Wallet(), tiers, heroClass: HeroClass.None));
        Assert.Throws<ArgumentException>(() => new HeroProfile(new ProfileRules(Stats, Levels, Difficulty), level, new Wallet(), tiers,
            heroClass: HeroClass.Mage));
        Assert.Throws<ArgumentException>(() => new HeroProfile(Rules, level, new Wallet(), tiers,
            heroClass: HeroClass.Mage, startingKitsGiven: [(HeroClass)7]));

        var mage = new HeroProfile(Rules, level, new Wallet(), tiers, heroClass: HeroClass.Mage,
            startingKitsGiven: [HeroClass.Mage, HeroClass.Warrior, HeroClass.Mage]);
        Assert.Equal(HeroClass.Mage, mage.Class);
        Assert.False(mage.Equipment.HasShieldSlot);
        Assert.Equal([HeroClass.Warrior, HeroClass.Mage], mage.StartingKitsGiven.Order());
    }

    [Fact]
    public void StartingItem_Validates()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new StartingItem((EquipSlot)99, "sword", Rarity.Common, 1));
        Assert.Throws<ArgumentException>(() => new StartingItem(EquipSlot.Weapon1, " ", Rarity.Common, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StartingItem(EquipSlot.Weapon1, "sword", (Rarity)9, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StartingItem(EquipSlot.Weapon1, "sword", Rarity.Common, 0));
    }
}
