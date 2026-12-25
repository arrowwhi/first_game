using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Core.Tests.Items;

namespace Game.Core.Tests.Progression;

/// <summary>Класс героя (DESIGN.md, 6.6): ограничение экипировки и смена класса в лагере.</summary>
public class HeroClassTests
{
    // Три очка за уровень, уровень 2 за 100 опыта. Стартовая Сила 1; сила силы ближнего боя — 0,02 за единицу.
    private static readonly LevelRules Levels = new(100, 50, 3, new Dictionary<StatId, float> { [StatId.Strength] = 1f });

    private static readonly StatRules Stats = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
    });

    private static readonly DifficultyRules Difficulty = new([new TierSpec(1, 1, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })]);

    private static readonly ItemCatalog Catalog = new(
        [TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield, TestItems.Helmet, TestItems.Amulet], []);

    private static ProfileRules Rules(int backpackCapacity = 5) => TestClasses.Rules(Stats, Levels, Difficulty, backpackCapacity);

    private static HeroProfile New(string heroClass, int backpackCapacity = 5) =>
        HeroProfile.CreateNew(Rules(backpackCapacity), Catalog, heroClass);

    // Класс без стартовых предметов (копия в админке до своего оружия): пустой набор выданным не считается,
    // иначе герой не получит оружие, когда его классу добавят.
    [Fact]
    public void EmptyStartingKit_IsNotMarkedGiven()
    {
        var bare = new HeroClassSpec("bare", hasShieldSlot: false, []);
        var rules = new ProfileRules(Stats, Levels, Difficulty, 5, [.. TestClasses.All, bare], ClassIds.Warrior, TestClasses.OwnChance);

        HeroProfile created = HeroProfile.CreateNew(rules, Catalog, "bare");
        Assert.Empty(created.StartingKitsGiven);

        HeroProfile changed = HeroProfile.CreateNew(rules, Catalog, ClassIds.Warrior);
        Assert.Equal(ClassChangeResult.Changed, changed.TryChangeClass("bare", Catalog));
        Assert.Equal([ClassIds.Warrior], changed.StartingKitsGiven);
    }

    // ---------- Ограничение экипировки ----------

    [Fact]
    public void CheckEquip_Warrior_ForeignWeaponRefused_ArmorAccepted()
    {
        HeroProfile warrior = New(ClassIds.Warrior);
        Equipment equipment = warrior.Equipment;

        Assert.Equal(EquipRefusal.WrongClass, equipment.CheckEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon2));
        Assert.Equal(EquipRefusal.WrongClass, equipment.CheckEquip(TestItems.Make(TestItems.Staff), EquipSlot.Weapon1));
        Assert.Equal(EquipRefusal.None, equipment.CheckEquip(TestItems.Make(TestItems.Sword), EquipSlot.Weapon2));
        Assert.Equal(EquipRefusal.None, equipment.CheckEquip(TestItems.Make(TestItems.Helmet), EquipSlot.Helmet));
        Assert.Equal(EquipRefusal.None, equipment.CheckEquip(TestItems.Make(TestItems.Amulet), EquipSlot.Amulet));
        Assert.Equal(EquipRefusal.WrongSlot, equipment.CheckEquip(TestItems.Make(TestItems.Bow), EquipSlot.Helmet));
        Assert.Equal(EquipRefusal.AlreadyEquipped, equipment.CheckEquip(equipment.Get(EquipSlot.Weapon1)!, EquipSlot.Weapon2));
        Assert.False(equipment.CanEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon2));
        Assert.False(equipment.TryEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon2, out _));
        Assert.Null(equipment.Get(EquipSlot.Weapon2));
    }

    [Fact]
    public void CheckEquip_Archer_ShieldHasNoSlot()
    {
        HeroProfile archer = New(ClassIds.Archer);

        // Щит у лучника — «нет слота щита», а не «чужой класс»: так понятнее игроку.
        Assert.Equal(EquipRefusal.NoShieldSlot, archer.Equipment.CheckEquip(TestItems.Make(TestItems.Shield), EquipSlot.Shield));
        Assert.Equal(EquipRefusal.WrongClass, archer.Equipment.CheckEquip(TestItems.Make(TestItems.Sword), EquipSlot.Weapon2));
        Assert.Equal(EquipRefusal.None, archer.Equipment.CheckEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon2));
    }

    [Fact]
    public void Equipment_WithoutClass_AcceptsAnyWeaponAndShield()
    {
        var equipment = new Equipment(new StatBlock(TestItems.Rules));

        Assert.Equal(HeroClassId.None, equipment.Class);
        Assert.True(equipment.HasShieldSlot);
        Assert.True(equipment.TryEquip(TestItems.Make(TestItems.Sword), EquipSlot.Weapon1, out _));
        Assert.True(equipment.TryEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon2, out _));
        Assert.True(equipment.TryEquip(TestItems.Make(TestItems.Shield), EquipSlot.Shield, out _));
    }

    [Fact]
    public void EquipFromBackpack_ForeignWeapon_RefusedWithReason_NothingChanges()
    {
        HeroProfile warrior = New(ClassIds.Warrior);
        ItemInstance bow = TestItems.Make(TestItems.Bow);
        ItemInstance shield = TestItems.Make(TestItems.Shield);
        Assert.True(warrior.Backpack.TryAdd(bow));

        Assert.False(ItemTransfer.EquipFromBackpack(warrior.Equipment, warrior.Backpack, 0, EquipSlot.Weapon2, out EquipRefusal reason));
        Assert.Equal(EquipRefusal.WrongClass, reason);
        Assert.Same(bow, warrior.Backpack.Items[0]);
        Assert.Null(warrior.Equipment.Get(EquipSlot.Weapon2));
        Assert.False(ItemTransfer.EquipFromBackpack(warrior.Equipment, warrior.Backpack, 0, EquipSlot.Weapon2));

        HeroProfile archer = New(ClassIds.Archer);
        Assert.True(archer.Backpack.TryAdd(shield));
        Assert.False(ItemTransfer.EquipFromBackpack(archer.Equipment, archer.Backpack, 0, EquipSlot.Shield, out reason));
        Assert.Equal(EquipRefusal.NoShieldSlot, reason);

        Assert.True(archer.Backpack.TryAdd(TestItems.Make(TestItems.Bow)));
        Assert.True(ItemTransfer.EquipFromBackpack(archer.Equipment, archer.Backpack, 1, EquipSlot.Weapon2, out reason));
        Assert.Equal(EquipRefusal.None, reason);
    }

    [Fact]
    public void TrySwap_OwnWeapons_Works()
    {
        HeroProfile archer = New(ClassIds.Archer);
        Assert.True(archer.Equipment.TryEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon2, out _));

        Assert.True(archer.Equipment.TrySwap(EquipSlot.Weapon1, EquipSlot.Weapon2));
        // Пустое второе место: смена оружия просто делает его активным, без исключений.
        HeroProfile mage = New(ClassIds.Mage);
        mage.Equipment.SetActiveWeapon(EquipSlot.Weapon2);
        Assert.Null(mage.Equipment.ActiveWeaponItem);
    }

    // ---------- Смена класса ----------

    [Fact]
    public void ChangeClass_WarriorToArcher_WeaponsToBackpack_KitGiven_PointsReturned()
    {
        HeroProfile profile = New(ClassIds.Warrior);
        ItemInstance sword = profile.Equipment.Get(EquipSlot.Weapon1)!;
        ItemInstance shield = profile.Equipment.Get(EquipSlot.Shield)!;
        ItemInstance helmet = TestItems.Make(TestItems.Helmet, strength: 2f);
        Assert.True(profile.Equipment.TryEquip(helmet, EquipSlot.Helmet, out _));
        profile.HeroLevel.AddExperience(100);
        Assert.True(profile.HeroLevel.TryAllocate(StatId.Strength, 3));
        Assert.Equal(6f, profile.Stats.Get(StatId.Strength)); // 1 база + 3 очка + 2 шлема

        var changed = new List<string>();
        profile.ClassChanged += changed.Add;
        int statEvents = 0;
        profile.Stats.Changed += _ => statEvents++;

        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Archer, Catalog));

        Assert.Equal(ClassIds.Archer, profile.Class);
        Assert.False(profile.Equipment.HasShieldSlot);
        Assert.Equal([sword, shield], profile.Backpack.Items);
        Assert.Equal("bow", profile.Equipment.Get(EquipSlot.Weapon1)!.Base.Id);
        Assert.Null(profile.Equipment.Get(EquipSlot.Weapon2));
        Assert.Null(profile.Equipment.Get(EquipSlot.Shield));
        Assert.Same(helmet, profile.Equipment.Get(EquipSlot.Helmet));
        Assert.Equal(EquipSlot.Weapon1, profile.Equipment.ActiveWeapon);
        Assert.Equal(3, profile.HeroLevel.UnspentPoints);
        Assert.Equal(0, profile.HeroLevel.AllocatedTo(StatId.Strength));
        Assert.Equal(3f, profile.Stats.Get(StatId.Strength)); // база и шлем остались
        Assert.Equal(0f, profile.Stats.Get(StatId.ShieldDurability));
        Assert.Equal([ClassIds.Archer, ClassIds.Warrior], profile.StartingKitsGiven.Order(StringComparer.Ordinal));
        Assert.Equal([ClassIds.Archer], changed);
        // Пакетная правка: по одному событию на изменившуюся характеристику, без промежуточных значений.
        Assert.True(statEvents <= Enum.GetValues<StatId>().Length);
    }

    [Fact]
    public void ChangeClass_BackToWarrior_KitNotGivenAgain()
    {
        HeroProfile profile = New(ClassIds.Warrior);
        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Archer, Catalog));
        ItemInstance bow = profile.Equipment.Get(EquipSlot.Weapon1)!;

        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Warrior, Catalog));

        Assert.Equal(ClassIds.Warrior, profile.Class);
        // Меч и щит не выдаются второй раз: руки пусты, прежние лежат в рюкзаке вместе с луком.
        Assert.All(new[] { EquipSlot.Weapon1, EquipSlot.Weapon2, EquipSlot.Shield }, slot => Assert.Null(profile.Equipment.Get(slot)));
        Assert.Equal(["sword", "shield", "bow"], profile.Backpack.Items.Select(i => i.Base.Id));
        Assert.Same(bow, profile.Backpack.Items[2]);

        // Свой меч из рюкзака надевается.
        Assert.True(ItemTransfer.EquipFromBackpack(profile.Equipment, profile.Backpack, 0, EquipSlot.Weapon1));
        Assert.True(ItemTransfer.EquipFromBackpack(profile.Equipment, profile.Backpack, 0, EquipSlot.Shield));
        Assert.True(profile.Equipment.IsShieldActive);
    }

    [Fact]
    public void ChangeClass_BackpackFull_RefusedNothingChanges()
    {
        HeroProfile profile = New(ClassIds.Warrior, backpackCapacity: 3);
        profile.HeroLevel.AddExperience(100);
        Assert.True(profile.HeroLevel.TryAllocate(StatId.Strength, 2));
        Assert.True(profile.Backpack.TryAdd(TestItems.Make(TestItems.Helmet)));
        Assert.True(profile.Backpack.TryAdd(TestItems.Make(TestItems.Amulet)));
        ItemInstance?[] slotsBefore = Enum.GetValues<EquipSlot>().Select(profile.Equipment.Get).ToArray();
        ItemInstance[] backpackBefore = profile.Backpack.Items.ToArray();
        Dictionary<StatId, float> statsBefore = TestItems.Snapshot(profile.Stats);
        int changed = 0;
        profile.ClassChanged += _ => changed++;

        // Меч и щит — две ячейки, свободна одна.
        Assert.Equal(2, profile.ClassChangeSpaceNeeded(ClassIds.Mage));
        Assert.Equal(ClassChangeResult.BackpackFull, profile.TryChangeClass(ClassIds.Mage, Catalog));

        Assert.Equal(ClassIds.Warrior, profile.Class);
        Assert.Equal(slotsBefore, Enum.GetValues<EquipSlot>().Select(profile.Equipment.Get).ToArray());
        Assert.Equal(backpackBefore, profile.Backpack.Items);
        Assert.Equal(statsBefore, TestItems.Snapshot(profile.Stats));
        Assert.Equal(2, profile.HeroLevel.AllocatedTo(StatId.Strength));
        Assert.Equal([ClassIds.Warrior], profile.StartingKitsGiven);
        Assert.Equal(0, changed);
    }

    [Fact]
    public void ChangeClass_SameAndUnknown_Refused()
    {
        HeroProfile profile = New(ClassIds.Mage);

        Assert.Equal(ClassChangeResult.SameClass, profile.TryChangeClass(ClassIds.Mage, Catalog));
        Assert.Equal(ClassChangeResult.UnknownClass, profile.TryChangeClass(HeroClassId.None, Catalog));
        Assert.Equal(ClassChangeResult.UnknownClass, profile.TryChangeClass("no_such_class", Catalog));
        Assert.Equal(0, profile.ClassChangeSpaceNeeded(ClassIds.Mage));
        Assert.Equal(0, profile.ClassChangeSpaceNeeded("no_such_class"));
        Assert.Throws<ArgumentNullException>(() => profile.TryChangeClass(ClassIds.Warrior, null!));

        // Правила без классов: менять не на что.
        var classless = new HeroProfile(new ProfileRules(Stats, Levels, Difficulty));
        Assert.Equal(ClassChangeResult.UnknownClass, classless.TryChangeClass(ClassIds.Warrior, Catalog));
    }

    [Fact]
    public void ChangeClass_KitBaseMissing_ThrowsNothingChanges()
    {
        HeroProfile profile = New(ClassIds.Warrior);
        var noStaff = new ItemCatalog([TestItems.Sword, TestItems.Shield, TestItems.Bow], []);

        Assert.Throws<ArgumentException>(() => profile.TryChangeClass(ClassIds.Mage, noStaff));

        Assert.Equal(ClassIds.Warrior, profile.Class);
        Assert.NotNull(profile.Equipment.Get(EquipSlot.Weapon1));
        Assert.Equal(0, profile.Backpack.Count);
    }

    [Fact]
    public void ChangeClass_ExactSpace_Works()
    {
        // Рюкзак на две ячейки: меч и щит помещаются ровно.
        HeroProfile profile = New(ClassIds.Warrior, backpackCapacity: 2);

        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Mage, Catalog));

        Assert.True(profile.Backpack.IsFull);
        Assert.Equal("staff", profile.Equipment.Get(EquipSlot.Weapon1)!.Base.Id);
    }

    [Fact]
    public void RestockShop_PrefersHeroClass()
    {
        var shop = new ShopRules(10, new Dictionary<Rarity, float> { [Rarity.Common] = 1f });
        var prices = new PriceRules(100, 0.25f, new Dictionary<Rarity, float>
            { [Rarity.Common] = 1f, [Rarity.Uncommon] = 1.5f, [Rarity.Rare] = 2f, [Rarity.Epic] = 3f }, 0.25f);
        HeroProfile mage = HeroProfile.CreateNew(TestClasses.Rules(Stats, Levels, Difficulty, 5, shop, prices), Catalog, ClassIds.Mage);
        var source = new ShopStockSource([TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield, TestItems.Helmet], _ => []);
        var rng = new Random(11);
        int classed = 0;
        int own = 0;
        for (int i = 0; i < 300; i++)
        {
            mage.RestockShop(source, rng);
            foreach (ItemInstance item in mage.Shop!.Stock.Where(item => item.HeroClass != HeroClassId.None))
            {
                classed++;
                if (item.HeroClass == ClassIds.Mage)
                    own++;
            }
        }

        Assert.InRange(own / (double)classed, 0.66, 0.74);
    }

    // ---------- Стартовая база характеристик класса ----------

    // Производные от каждой основной: так видно, что база класса доходит до производных.
    private static readonly StatRules BaseStats = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
        [StatId.RangedPower] = new(0f, StatId.Agility, 0.02f),
        [StatId.MaxMana] = new(50f, StatId.Intelligence, 5f),
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
    });

    private static ProfileRules BaseRules(int backpackCapacity = 5) =>
        TestClasses.RulesWithBases(BaseStats, Levels, Difficulty, backpackCapacity);

    private static (float Str, float Agi, float Int, float End) Primaries(StatBlock stats) =>
        (stats.Get(StatId.Strength), stats.Get(StatId.Agility), stats.Get(StatId.Intelligence), stats.Get(StatId.Endurance));

    [Fact]
    public void ClassSpec_BasePrimaries_CheckedAndCopied()
    {
        var bases = new Dictionary<StatId, float> { [StatId.Agility] = 10f };
        var spec = new HeroClassSpec(ClassIds.Archer, false, [], bases);
        bases[StatId.Agility] = 99f;
        bases[StatId.Strength] = 5f;

        Assert.Equal(10f, spec.BasePrimaries![StatId.Agility]);
        Assert.False(spec.BasePrimaries.ContainsKey(StatId.Strength));
        Assert.Equal(10f, spec.StartingPrimary(StatId.Agility, Levels));
        // Не указанная основная у класса со своей базой — 0, а не база из правил уровней (там Сила 1).
        Assert.Equal(0f, spec.StartingPrimary(StatId.Strength, Levels));
        Assert.Throws<ArgumentException>(() => spec.StartingPrimary(StatId.MaxHealth, Levels));

        // Без своей базы — общая из правил уровней.
        Assert.Null(TestClasses.Archer.BasePrimaries);
        Assert.Equal(1f, TestClasses.Archer.StartingPrimary(StatId.Strength, Levels));

        Assert.Throws<ArgumentException>(() => new HeroClassSpec(ClassIds.Mage, false, [],
            new Dictionary<StatId, float> { [StatId.MaxMana] = 10f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeroClassSpec(ClassIds.Mage, false, [],
            new Dictionary<StatId, float> { [StatId.Intelligence] = -1f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeroClassSpec(ClassIds.Mage, false, [],
            new Dictionary<StatId, float> { [StatId.Intelligence] = float.NaN }));
    }

    [Theory]
    [InlineData(ClassIds.Warrior, 10f, 0f, 0f)]
    [InlineData(ClassIds.Archer, 0f, 10f, 0f)]
    [InlineData(ClassIds.Mage, 0f, 0f, 10f)]
    public void CreateNew_BaseOfClass(string heroClass, float str, float agi, float intel)
    {
        HeroProfile profile = HeroProfile.CreateNew(BaseRules(), Catalog, heroClass);

        Assert.Equal((str, agi, intel, 0f), Primaries(profile.Stats));
        Assert.Equal(str, profile.StartingPrimary(StatId.Strength));
        Assert.Equal(agi, profile.Stats.GetBase(StatId.Agility));
        Assert.Equal(str * 0.02f, profile.Stats.Get(StatId.MeleePower), 5);
        Assert.Equal(agi * 0.02f, profile.Stats.Get(StatId.RangedPower), 5);
        Assert.Equal(50f + intel * 5f, profile.Stats.Get(StatId.MaxMana));
        Assert.Equal(100f, profile.Stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void ChangeClass_BaseFollowsClass_PointsReturned()
    {
        HeroProfile profile = HeroProfile.CreateNew(BaseRules(), Catalog, ClassIds.Warrior);
        ItemInstance helmet = TestItems.Make(TestItems.Helmet, strength: 2f);
        Assert.True(profile.Equipment.TryEquip(helmet, EquipSlot.Helmet, out _));
        profile.HeroLevel.AddExperience(100);
        Assert.True(profile.HeroLevel.TryAllocate(StatId.Strength, 3));
        Assert.Equal((15f, 0f, 0f, 0f), Primaries(profile.Stats)); // 10 база + 3 очка + 2 шлема

        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Archer, Catalog));

        Assert.Equal((2f, 10f, 0f, 0f), Primaries(profile.Stats)); // шлем остался, база лучника
        Assert.Equal(0.2f, profile.Stats.Get(StatId.RangedPower), 5);
        Assert.Equal(3, profile.HeroLevel.UnspentPoints);

        // Очков нет: база всё равно меняется вместе с классом.
        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Mage, Catalog));
        Assert.Equal((2f, 0f, 10f, 0f), Primaries(profile.Stats));
        Assert.Equal(100f, profile.Stats.Get(StatId.MaxMana));

        // Очки в новом классе ложатся поверх его базы.
        Assert.True(profile.HeroLevel.TryAllocate(StatId.Intelligence, 2));
        Assert.Equal(12f, profile.Stats.GetBase(StatId.Intelligence));

        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Warrior, Catalog));
        Assert.Equal((12f, 0f, 0f, 0f), Primaries(profile.Stats));
        Assert.Equal(3, profile.HeroLevel.UnspentPoints);
    }

    [Fact]
    public void ChangeClass_Refused_BaseUnchanged()
    {
        HeroProfile profile = HeroProfile.CreateNew(BaseRules(backpackCapacity: 1), Catalog, ClassIds.Warrior);
        // Меч и щит в рюкзак на одну ячейку не лягут.
        Assert.Equal(ClassChangeResult.BackpackFull, profile.TryChangeClass(ClassIds.Archer, Catalog));
        Assert.Equal((10f, 0f, 0f, 0f), Primaries(profile.Stats));
    }

    [Fact]
    public void ClassWithoutBase_AndRulesWithoutClasses_UseLevelRules()
    {
        // Классы из TestClasses своей базы не задают: Сила 1 из правил уровней у любого класса.
        HeroProfile archer = New(ClassIds.Archer);
        Assert.Equal((1f, 0f, 0f, 0f), Primaries(archer.Stats));

        var noClasses = new HeroProfile(new ProfileRules(BaseStats, Levels, Difficulty));
        Assert.Equal(HeroClassId.None, noClasses.Class);
        Assert.Equal((1f, 0f, 0f, 0f), Primaries(noClasses.Stats));
        Assert.Equal(1f, noClasses.StartingPrimary(StatId.Strength));
    }
}
