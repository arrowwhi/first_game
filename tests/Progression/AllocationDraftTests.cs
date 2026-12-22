using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Core.Tests.Items;

namespace Game.Core.Tests.Progression;

public class AllocationDraftTests
{
    // Стоимость уровней: 1→2 — 100, 2→3 — 150. Три очка за уровень. Стартовые Сила 10 и Выносливость 2.
    private static readonly LevelRules Levels = new(baseCost: 100, costPerLevel: 50, pointsPerLevel: 3,
        new Dictionary<StatId, float> { [StatId.Strength] = 10f, [StatId.Endurance] = 2f });

    // Здоровье = 100 + 10 за Выносливость; прочность щита = 2 за Силу; усиление ближнего боя = 0,02 за Силу.
    private static readonly StatRules Stats = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        [StatId.ShieldDurability] = new(0f, StatId.Strength, 2f),
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
        [StatId.MoveSpeed] = new(6f),
    });

    private static readonly DifficultyRules Difficulty = new(Enumerable.Range(1, 3)
        .Select(i => new TierSpec(i, i, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })));

    private static readonly ProfileRules Rules = new(Stats, Levels, Difficulty);

    // Профиль уровня 2 с тремя свободными очками.
    private static HeroProfile ProfileWithPoints()
    {
        var profile = new HeroProfile(Rules);
        profile.HeroLevel.AddExperience(100);
        return profile;
    }

    [Fact]
    public void New_Empty()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);

        Assert.Same(profile, draft.Profile);
        Assert.True(draft.IsEmpty);
        Assert.Equal(0, draft.TotalPending);
        Assert.Equal(3, draft.Remaining);
        Assert.Equal(4, draft.Pending.Count);
        Assert.All(draft.Pending.Values, points => Assert.Equal(0, points));
    }

    [Fact]
    public void TryAdd_UpToUnspent_ThenRefuses()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);

        Assert.True(draft.TryAdd(StatId.Endurance));
        Assert.True(draft.TryAdd(StatId.Endurance));
        Assert.True(draft.TryAdd(StatId.Strength));

        Assert.Equal(0, draft.Remaining);
        Assert.False(draft.CanAdd(StatId.Agility));
        Assert.False(draft.TryAdd(StatId.Agility));
        Assert.Equal(0, draft.PendingTo(StatId.Agility));
        Assert.Equal(3, draft.TotalPending);
        Assert.Equal(2, draft.PendingTo(StatId.Endurance));
        Assert.Equal(1, draft.PendingTo(StatId.Strength));
    }

    [Fact]
    public void Draft_DoesNotChangeProfile()
    {
        HeroProfile profile = ProfileWithPoints();
        Dictionary<StatId, float> before = TestItems.Snapshot(profile.Stats);
        int statEvents = 0;
        int pointEvents = 0;
        profile.Stats.Changed += _ => statEvents++;
        profile.HeroLevel.PointsChanged += () => pointEvents++;
        var draft = new AllocationDraft(profile);

        draft.TryAdd(StatId.Endurance);
        draft.TryAdd(StatId.Strength);
        draft.Preview();
        draft.TryRemove(StatId.Strength);
        draft.Clear();

        Assert.Equal(3, profile.HeroLevel.UnspentPoints);
        Assert.All(profile.HeroLevel.Allocated.Values, points => Assert.Equal(0, points));
        Assert.Equal(before, TestItems.Snapshot(profile.Stats));
        Assert.Equal(0, statEvents);
        Assert.Equal(0, pointEvents);
    }

    [Fact]
    public void TryRemove_OnlyPendingPoints()
    {
        HeroProfile profile = ProfileWithPoints();
        // Одно очко в Выносливость уже применено: черновик его не снимает.
        profile.HeroLevel.TryAllocate(StatId.Endurance, 1);
        var draft = new AllocationDraft(profile);

        Assert.False(draft.CanRemove(StatId.Endurance));
        Assert.False(draft.TryRemove(StatId.Endurance));

        draft.TryAdd(StatId.Endurance);
        Assert.True(draft.CanRemove(StatId.Endurance));
        Assert.True(draft.TryRemove(StatId.Endurance));
        Assert.False(draft.TryRemove(StatId.Endurance));

        Assert.Equal(1, profile.HeroLevel.AllocatedTo(StatId.Endurance));
        Assert.True(draft.IsEmpty);
        Assert.Equal(2, draft.Remaining);
    }

    [Fact]
    public void Clear_EmptiesDraft_OneEvent()
    {
        var draft = new AllocationDraft(ProfileWithPoints());
        draft.TryAdd(StatId.Agility);
        draft.TryAdd(StatId.Intelligence);
        int events = 0;
        draft.Changed += () => events++;

        draft.Clear();
        draft.Clear();

        Assert.True(draft.IsEmpty);
        Assert.Equal(3, draft.Remaining);
        Assert.Equal(1, events);
    }

    [Fact]
    public void Changed_OnEveryChange_NotOnRefusal()
    {
        var draft = new AllocationDraft(ProfileWithPoints());
        int events = 0;
        draft.Changed += () => events++;

        draft.TryAdd(StatId.Strength);
        draft.TryRemove(StatId.Strength);
        draft.TryRemove(StatId.Strength); // отказ
        draft.Clear(); // пусто, события нет

        Assert.Equal(2, events);
    }

    [Fact]
    public void TryApply_MovesDraftIntoProfile()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);
        draft.TryAdd(StatId.Endurance);
        draft.TryAdd(StatId.Endurance);
        draft.TryAdd(StatId.Strength);

        Assert.True(draft.TryApply());

        Assert.True(draft.IsEmpty);
        Assert.Equal(0, profile.HeroLevel.UnspentPoints);
        Assert.Equal(2, profile.HeroLevel.AllocatedTo(StatId.Endurance));
        Assert.Equal(1, profile.HeroLevel.AllocatedTo(StatId.Strength));
        Assert.Equal(4f, profile.Stats.Get(StatId.Endurance));
        Assert.Equal(11f, profile.Stats.Get(StatId.Strength));
        Assert.Equal(140f, profile.Stats.Get(StatId.MaxHealth));
    }

    [Fact]
    public void TryApply_SubscribersSeeEmptyDraft()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);
        draft.TryAdd(StatId.Endurance);
        var seen = new List<(int Pending, float PreviewHealth, float Health)>();
        profile.HeroLevel.PointsChanged += () =>
            seen.Add((draft.TotalPending, draft.Preview().Get(StatId.MaxHealth), profile.Stats.Get(StatId.MaxHealth)));
        int draftEvents = 0;
        draft.Changed += () => draftEvents++;

        draft.TryApply();

        // Предпросмотр внутри события равен реальным характеристикам: очко не посчитано дважды.
        Assert.Equal((0, 130f, 130f), Assert.Single(seen));
        Assert.Equal(1, draftEvents);
    }

    [Fact]
    public void TryApply_Empty_Refuses()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);
        int events = 0;
        draft.Changed += () => events++;

        Assert.False(draft.TryApply());
        Assert.Equal(3, profile.HeroLevel.UnspentPoints);
        Assert.Equal(0, events);
    }

    [Fact]
    public void TryApply_MorePendingThanUnspent_RefusesWhole()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);
        draft.TryAdd(StatId.Endurance);
        draft.TryAdd(StatId.Strength);
        // Свободные очки ушли мимо черновика: осталось одно на два очка черновика.
        profile.HeroLevel.TryAllocate(StatId.Agility, 2);

        Assert.Equal(0, draft.Remaining);
        Assert.False(draft.TryApply());

        Assert.Equal(1, profile.HeroLevel.UnspentPoints);
        Assert.Equal(0, profile.HeroLevel.AllocatedTo(StatId.Endurance));
        Assert.Equal(0, profile.HeroLevel.AllocatedTo(StatId.Strength));
        Assert.Equal(2, draft.TotalPending);
    }

    [Fact]
    public void LevelUp_AddsRemaining()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);
        draft.TryAdd(StatId.Strength);
        draft.TryAdd(StatId.Strength);
        draft.TryAdd(StatId.Strength);
        Assert.Equal(0, draft.Remaining);

        profile.HeroLevel.AddExperience(150);

        Assert.Equal(3, draft.Remaining);
        Assert.Equal(3, draft.TotalPending);
    }

    [Fact]
    public void Preview_EmptyDraft_EqualsProfileStats()
    {
        HeroProfile profile = ProfileWithPoints();
        profile.HeroLevel.TryAllocate(StatId.Strength, 2);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Sword, strength: 3f), EquipSlot.Weapon1, out _);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Shield), EquipSlot.Shield, out _);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Helmet), EquipSlot.Helmet, out _);

        StatBlock preview = new AllocationDraft(profile).Preview();

        AssertSameStats(profile.Stats, preview);
    }

    [Fact]
    public void Preview_InactiveShield_NotCounted()
    {
        HeroProfile profile = ProfileWithPoints();
        // Лук в руках: модификаторы щита выключены, предпросмотр их тоже не считает.
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Bow), EquipSlot.Weapon1, out _);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Shield), EquipSlot.Shield, out _);
        Assert.False(profile.Equipment.IsShieldActive);

        StatBlock preview = new AllocationDraft(profile).Preview();

        AssertSameStats(profile.Stats, preview);
        Assert.Equal(20f, preview.Get(StatId.ShieldDurability)); // только от Силы 10
    }

    [Fact]
    public void Preview_WithDraft_EqualsStatsAfterApply()
    {
        HeroProfile profile = ProfileWithPoints();
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Sword, strength: 3f), EquipSlot.Weapon1, out _);
        profile.Equipment.TryEquip(TestItems.Make(TestItems.Shield), EquipSlot.Shield, out _);
        var draft = new AllocationDraft(profile);
        draft.TryAdd(StatId.Strength);
        draft.TryAdd(StatId.Endurance);

        StatBlock preview = draft.Preview();
        // Сила: старт 10 + черновик 1 + меч 3 = 14; прочность щита: 14 × 2 + щит 50 = 78.
        Assert.Equal(14f, preview.Get(StatId.Strength));
        Assert.Equal(78f, preview.Get(StatId.ShieldDurability));
        Assert.Equal(130f, preview.Get(StatId.MaxHealth));
        // Профиль ещё прежний.
        Assert.Equal(13f, profile.Stats.Get(StatId.Strength));

        draft.TryApply();

        AssertSameStats(profile.Stats, preview);
    }

    [Fact]
    public void Preview_IsIndependentCopy()
    {
        HeroProfile profile = ProfileWithPoints();
        var draft = new AllocationDraft(profile);
        StatBlock preview = draft.Preview();

        preview.SetBase(StatId.Endurance, 100f);

        Assert.Equal(2f, profile.Stats.Get(StatId.Endurance));
        Assert.NotSame(profile.Stats, preview);
    }

    [Fact]
    public void Derived_Throws()
    {
        var draft = new AllocationDraft(ProfileWithPoints());

        Assert.Equal("primary", Assert.Throws<ArgumentException>(() => draft.TryAdd(StatId.MaxHealth)).ParamName);
        Assert.Equal("primary", Assert.Throws<ArgumentException>(() => draft.TryRemove(StatId.Armor)).ParamName);
        Assert.Equal("primary", Assert.Throws<ArgumentException>(() => draft.PendingTo(StatId.CritChance)).ParamName);
        Assert.Equal("primary", Assert.Throws<ArgumentException>(() => draft.CanAdd(StatId.MoveSpeed)).ParamName);
        Assert.Throws<ArgumentNullException>(() => new AllocationDraft(null!));
    }

    // Порядок сложения модификаторов в копии может отличаться от профиля: сравнение с допуском.
    private static void AssertSameStats(StatBlock expected, StatBlock actual)
    {
        foreach (StatId id in Enum.GetValues<StatId>())
            Assert.Equal(expected.Get(id), actual.Get(id), 0.0001f);
    }

    // Шаг 13: предпросмотр берёт базу класса героя, а не общую из правил уровней.
    [Fact]
    public void Preview_UsesClassBase()
    {
        ProfileRules rules = TestClasses.RulesWithBases(Stats, Levels, Difficulty, 5);
        var catalog = new Game.Core.Save.ItemCatalog([TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield], []);
        HeroProfile profile = HeroProfile.CreateNew(rules, catalog, HeroClass.Archer);
        profile.HeroLevel.AddExperience(100);
        var draft = new AllocationDraft(profile);

        StatBlock preview = draft.Preview();

        Assert.Equal(0f, preview.GetBase(StatId.Strength));
        Assert.Equal(10f, preview.GetBase(StatId.Agility));
        Assert.Equal(0f, preview.GetBase(StatId.Endurance));
        foreach (StatId id in Enum.GetValues<StatId>())
            Assert.Equal(profile.Stats.Get(id), preview.Get(id));
    }
}
