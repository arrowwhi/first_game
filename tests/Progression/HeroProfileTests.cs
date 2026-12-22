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
        [TestItems.Sword, TestItems.Bow, TestItems.Shield, TestItems.Helmet], []);

    private static ProfileRules RulesWith(params StartingItem[] items) => new(Stats, Levels, Difficulty, 5, items);

    [Fact]
    public void CreateNew_EquipsStartingItemsWithoutAffixes()
    {
        ProfileRules rules = RulesWith(
            new StartingItem(EquipSlot.Weapon1, "sword", Rarity.Common, 1),
            new StartingItem(EquipSlot.Weapon2, "bow", Rarity.Uncommon, 2),
            new StartingItem(EquipSlot.Shield, "shield", Rarity.Common, 1));

        HeroProfile profile = HeroProfile.CreateNew(rules, Catalog);

        ItemInstance sword = profile.Equipment.Get(EquipSlot.Weapon1)!;
        ItemInstance bow = profile.Equipment.Get(EquipSlot.Weapon2)!;
        Assert.Same(TestItems.Sword, sword.Base);
        Assert.Equal(1, sword.Level);
        Assert.Equal(Rarity.Common, sword.Rarity);
        Assert.Empty(sword.Affixes);
        Assert.Same(TestItems.Bow, bow.Base);
        Assert.Equal(2, bow.Level);
        Assert.Equal(Rarity.Uncommon, bow.Rarity);
        Assert.Empty(bow.Affixes);
        ItemInstance shield = profile.Equipment.Get(EquipSlot.Shield)!;
        Assert.Same(TestItems.Shield, shield.Base);
        Assert.Equal(1, shield.Level);
        Assert.Empty(shield.Affixes);
        Assert.Equal(EquipSlot.Weapon1, profile.Equipment.ActiveWeapon);
        // Меч в активном месте — бонусы щита действуют сразу: прочность щита из предмета на характеристиках.
        Assert.True(profile.Equipment.IsShieldActive);
        Assert.Equal(50f, profile.Stats.Get(StatId.ShieldDurability), 3);
        Assert.Equal(0, profile.Backpack.Count);
        Assert.Equal(1, profile.HeroLevel.Level);
    }

    [Fact]
    public void CreateNew_NoStartingItems_Empty()
    {
        HeroProfile profile = HeroProfile.CreateNew(new ProfileRules(Stats, Levels, Difficulty), Catalog);
        Assert.All(Enum.GetValues<EquipSlot>(), slot => Assert.Null(profile.Equipment.Get(slot)));
    }

    [Fact]
    public void CreateNew_UnknownBase_ThrowsWithId()
    {
        ProfileRules rules = RulesWith(new StartingItem(EquipSlot.Weapon1, "axe", Rarity.Common, 1));
        var ex = Assert.Throws<ArgumentException>(() => HeroProfile.CreateNew(rules, Catalog));
        Assert.Contains("axe", ex.Message);
    }

    [Fact]
    public void CreateNew_ShieldInWeaponSlot_Throws()
    {
        ProfileRules rules = RulesWith(new StartingItem(EquipSlot.Weapon1, "shield", Rarity.Common, 1));
        var ex = Assert.Throws<ArgumentException>(() => HeroProfile.CreateNew(rules, Catalog));
        Assert.Contains("shield", ex.Message);
    }

    [Fact]
    public void CreateNew_BaseDoesNotFitSlot_Throws()
    {
        ProfileRules rules = RulesWith(new StartingItem(EquipSlot.Weapon1, "helmet", Rarity.Common, 1));
        var ex = Assert.Throws<ArgumentException>(() => HeroProfile.CreateNew(rules, Catalog));
        Assert.Contains("helmet", ex.Message);
    }

    [Fact]
    public void CreateNew_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => HeroProfile.CreateNew(null!, Catalog));
        Assert.Throws<ArgumentNullException>(() => HeroProfile.CreateNew(RulesWith(), null!));
    }

    [Fact]
    public void ProfileRules_StartingItems_Validated()
    {
        Assert.Empty(new ProfileRules(Stats, Levels, Difficulty).StartingItems);
        Assert.Throws<ArgumentNullException>(() => new ProfileRules(Stats, Levels, Difficulty, 5, null!));
        Assert.Throws<ArgumentNullException>(() => new ProfileRules(Stats, Levels, Difficulty, 5, [null!]));
        Assert.Throws<ArgumentException>(() => RulesWith(
            new StartingItem(EquipSlot.Weapon1, "sword", Rarity.Common, 1),
            new StartingItem(EquipSlot.Weapon1, "bow", Rarity.Common, 1)));

        var items = new List<StartingItem> { new(EquipSlot.Weapon1, "sword", Rarity.Common, 1) };
        ProfileRules rules = new(Stats, Levels, Difficulty, 5, items);
        items.Clear();
        Assert.Single(rules.StartingItems);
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
