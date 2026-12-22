using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Core.Tests.Items;

namespace Game.Core.Tests.Progression;

public class HeroStatsMirrorTests
{
    // Стартовая Сила 10, три очка за уровень, уровень 1→2 стоит 100 опыта.
    private static readonly LevelRules Levels = new(baseCost: 100, costPerLevel: 50, pointsPerLevel: 3,
        new Dictionary<StatId, float> { [StatId.Strength] = 10f });

    // Здоровье = 100 + 10 за Выносливость, прочность щита = 30 + 2 за Силу.
    private static readonly StatRules Stats = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        [StatId.ShieldDurability] = new(30f, StatId.Strength, 2f),
    });

    private static readonly DifficultyRules Difficulty = new(Enumerable.Range(1, 2)
        .Select(i => new TierSpec(i, i, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })));

    private static readonly ProfileRules Rules = new(Stats, Levels, Difficulty, backpackCapacity: 5);

    private static void AssertSame(StatBlock expected, StatBlock actual)
    {
        foreach (StatId id in Enum.GetValues<StatId>())
        {
            Assert.Equal(expected.Get(id), actual.Get(id));
            Assert.Equal(expected.GetBase(id), actual.GetBase(id));
        }
    }

    [Fact]
    public void New_CopiesBasesAndItems()
    {
        var profile = new HeroProfile(Rules);
        profile.HeroLevel.AddExperience(100);
        profile.HeroLevel.TryAllocate(StatId.Endurance, 2);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Helmet, strength: 4f), EquipSlot.Helmet, out _);
        var hero = new StatBlock(Stats);

        using var mirror = new HeroStatsMirror(profile, hero);

        AssertSame(profile.Stats, hero);
        Assert.Equal(14f, hero.Get(StatId.Strength));
        Assert.Equal(120f, hero.Get(StatId.MaxHealth));
        Assert.Equal(5f, hero.Get(StatId.Armor));
    }

    [Fact]
    public void ProfileChanges_FollowedLive()
    {
        var profile = new HeroProfile(Rules);
        var hero = new StatBlock(Stats);
        using var mirror = new HeroStatsMirror(profile, hero);

        ItemInstance chest = TestItems.Make(TestItems.Chest, strength: 2f);
        profile.Equipment.TryEquip(chest, EquipSlot.Chest, out _);
        AssertSame(profile.Stats, hero);

        profile.HeroLevel.AddExperience(100);
        profile.HeroLevel.TryAllocate(StatId.Strength, 3);
        AssertSame(profile.Stats, hero);
        Assert.Equal(15f, hero.Get(StatId.Strength));

        profile.Equipment.Unequip(EquipSlot.Chest);
        AssertSame(profile.Stats, hero);
        Assert.Equal(0f, hero.Get(StatId.Armor));

        profile.HeroLevel.ResetAllocation();
        AssertSame(profile.Stats, hero);
    }

    [Fact]
    public void ShieldRule_Mirrored()
    {
        var profile = new HeroProfile(Rules);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Sword), EquipSlot.Weapon1, out _);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon2, out _);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Shield), EquipSlot.Shield, out _);
        var hero = new StatBlock(Stats);
        using var mirror = new HeroStatsMirror(profile, hero);
        Assert.Equal(30f + 20f + 50f, hero.Get(StatId.ShieldDurability));

        profile.Equipment.SetActiveWeapon(EquipSlot.Weapon2);
        AssertSame(profile.Stats, hero);

        profile.Equipment.SetActiveWeapon(EquipSlot.Weapon1);
        Assert.Equal(100f, hero.Get(StatId.ShieldDurability));
    }

    [Fact]
    public void RunModifiers_StayOnHero_NotInProfile()
    {
        var profile = new HeroProfile(Rules);
        var hero = new StatBlock(Stats);
        using var mirror = new HeroStatsMirror(profile, hero);
        var buff = new object();

        hero.AddModifier(new Modifier(StatId.Strength, ModifierKind.Flat, 5f, buff));
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Helmet), EquipSlot.Helmet, out _);
        profile.HeroLevel.AddExperience(100);
        profile.HeroLevel.TryAllocate(StatId.Strength, 1);

        Assert.Equal(16f, hero.Get(StatId.Strength));
        Assert.Equal(11f, profile.Stats.Get(StatId.Strength));
        Assert.Equal(5f, hero.Get(StatId.Armor));
        Assert.Equal(5f, profile.Stats.Get(StatId.Armor));
    }

    [Fact]
    public void Sync_OneBatch_NoIntermediateValues()
    {
        var profile = new HeroProfile(Rules);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Sword), EquipSlot.Weapon1, out _);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Shield), EquipSlot.Shield, out _);
        var hero = new StatBlock(Stats);
        using var mirror = new HeroStatsMirror(profile, hero);
        var events = new List<StatId>();
        hero.Changed += events.Add;

        // Свап двух мест даёт два SlotChanged и ShieldActiveChanged: каждое событие — пакет, повторов итога нет.
        profile.Equipment.TrySwap(EquipSlot.Weapon1, EquipSlot.Weapon2);

        Assert.Equal([StatId.ShieldDurability], events);
    }

    [Fact]
    public void Dispose_RemovesItemModifiers_StopsFollowing()
    {
        var profile = new HeroProfile(Rules);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Helmet), EquipSlot.Helmet, out _);
        var hero = new StatBlock(Stats);
        var buff = new object();
        hero.AddModifier(new Modifier(StatId.Armor, ModifierKind.Flat, 1f, buff));
        var mirror = new HeroStatsMirror(profile, hero);
        Assert.Equal(6f, hero.Get(StatId.Armor));

        mirror.Dispose();
        mirror.Dispose();

        Assert.Equal(1f, hero.Get(StatId.Armor));
        Assert.Equal(10f, hero.GetBase(StatId.Strength));
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Chest), EquipSlot.Chest, out _);
        Assert.Equal(1f, hero.Get(StatId.Armor));
    }

    [Fact]
    public void BadArguments_Throw()
    {
        var profile = new HeroProfile(Rules);
        Assert.Throws<ArgumentNullException>(() => new HeroStatsMirror(null!, new StatBlock(Stats)));
        Assert.Throws<ArgumentNullException>(() => new HeroStatsMirror(profile, null!));
        Assert.Throws<ArgumentException>(() => new HeroStatsMirror(profile, profile.Stats));
    }

    // Шаг 13: база основных следует за классом, и зеркало видит её сразу, даже если очков не было.
    [Fact]
    public void ClassChange_BaseOfNewClassMirrored()
    {
        ProfileRules rules = TestClasses.RulesWithBases(Stats, Levels, Difficulty, 5);
        var catalog = new Game.Core.Save.ItemCatalog([TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield], []);
        HeroProfile profile = HeroProfile.CreateNew(rules, catalog, HeroClass.Warrior);
        var hero = new StatBlock(Stats);
        using var mirror = new HeroStatsMirror(profile, hero);
        Assert.Equal(10f, hero.Get(StatId.Strength));

        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(HeroClass.Archer, catalog));

        AssertSame(profile.Stats, hero);
        Assert.Equal(0f, hero.Get(StatId.Strength));
        Assert.Equal(10f, hero.Get(StatId.Agility));
    }
}
