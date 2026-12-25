using Game.Core.Progression;
using Game.Core.Talents;
using static Game.Core.Tests.Talents.TestTalents;

namespace Game.Core.Tests.Talents;

public class TalentLoadoutTests
{
    [Fact]
    public void Points_AreLevelMinusOne_AndGrowWithLevel()
    {
        HeroLevel level = LevelWithPoints(0);
        var loadout = new TalentLoadout(Warrior, level);
        Assert.Equal(0, loadout.TotalPoints);
        Assert.Equal(TalentRefusal.NotEnoughPoints, loadout.TryBuy("blood_root"));

        GivePoints(level, 2);

        Assert.Equal(2, loadout.FreePoints);
        Buy(loadout, "blood_root");
        Assert.Equal((2, 1, 1), (loadout.TotalPoints, loadout.SpentPoints, loadout.FreePoints));
    }

    [Fact]
    public void Middle_OpensAfterFirstRootRank()
    {
        TalentLoadout loadout = Loadout(Warrior, 10);
        Assert.Equal(TalentRefusal.RootRequired, loadout.CheckBuy("blood_a"));
        // Корень другой ветки не помогает.
        Buy(loadout, "rage_root");
        Assert.Equal(TalentRefusal.RootRequired, loadout.CheckBuy("blood_a"));
        Buy(loadout, "blood_root", "blood_a", "blood_b");
    }

    [Fact]
    public void Keystone_NeedsMiddleAndFivePointsInItsBranch()
    {
        TalentLoadout loadout = Loadout(Warrior, 20);
        Assert.Equal(TalentRefusal.RootRequired, loadout.CheckBuy("blood_key"));
        Buy(loadout, "blood_root", "blood_root", "blood_root");
        Assert.Equal(TalentRefusal.MiddleRequired, loadout.CheckBuy("blood_key"));
        Buy(loadout, "blood_a");
        // 4 очка в ветке; очки чужой ветки не считаются.
        Buy(loadout, "rage_root", "rage_root");
        Assert.Equal(4, loadout.PointsIn("blood"));
        Assert.Equal(TalentRefusal.BranchPointsRequired, loadout.CheckBuy("blood_key"));
        Buy(loadout, "blood_a", "blood_key");
        Assert.Equal(8, loadout.PointsIn("blood"));
    }

    [Fact]
    public void Buy_StopsAtMaxRank_AndAtPrice()
    {
        TalentLoadout loadout = Loadout(Warrior, 4);
        Buy(loadout, "blood_root", "blood_root", "blood_root");
        Assert.Equal(TalentRefusal.MaxRank, loadout.TryBuy("blood_root"));
        // Одно очко, а ранг стоит два.
        Assert.Equal(TalentRefusal.NotEnoughPoints, loadout.TryBuy("blood_b"));
        Assert.Equal(TalentRefusal.UnknownNode, loadout.TryBuy("nope"));
        Assert.Equal(3, loadout.Rank("blood_root"));
        Assert.Equal(1, loadout.FreePoints);
    }

    [Fact]
    public void Refusal_ChangesNothing_AndSendsNoEvent()
    {
        TalentLoadout loadout = Loadout(Warrior, 1);
        int events = 0;
        loadout.Changed += () => events++;

        loadout.TryBuy("blood_a");
        loadout.Reset();
        Assert.Equal(0, events);
        Assert.True(loadout.IsEmpty);

        Buy(loadout, "blood_root");
        Assert.Equal(1, events);
        Assert.False(loadout.IsEmpty);
    }

    [Fact]
    public void Choice_ClosedUntilChosen_ThenOnlyChosenIsOpen()
    {
        TalentLoadout loadout = Loadout(Mage, 5);
        Assert.Equal(TalentRefusal.BranchNotChosen, loadout.CheckBuy("fire_root"));
        // Общая ветка выбора не требует.
        Buy(loadout, "arcane_root");

        Assert.Equal(0, loadout.ChooseBranch("fire"));

        Assert.Equal("fire", loadout.ChosenBranch);
        Assert.Equal(TalentRefusal.None, loadout.CheckBuy("fire_root"));
        Assert.Equal(TalentRefusal.OtherBranchChosen, loadout.CheckBuy("ice_root"));
    }

    [Fact]
    public void Choice_Change_ReturnsOnlyPreviousBranchPoints()
    {
        TalentLoadout loadout = Loadout(Mage, 5);
        loadout.ChooseBranch("fire");
        Buy(loadout, "fire_root", "fire_b", "arcane_root");
        int events = 0;
        loadout.Changed += () => events++;

        Assert.Equal(3, loadout.ChooseBranch("ice"));

        Assert.Equal(1, events);
        Assert.Equal(4, loadout.FreePoints);
        Assert.Equal(["arcane_root"], loadout.Ranks.Keys);
        // Та же стихия ничего не меняет; назад очки сами не возвращаются.
        Assert.Equal(0, loadout.ChooseBranch("ice"));
        Assert.Equal(1, events);
        loadout.ChooseBranch("fire");
        Assert.Equal(0, loadout.Rank("fire_root"));
    }

    [Fact]
    public void Choice_CommonOrUnknownBranch_Throws()
    {
        TalentLoadout loadout = Loadout(Mage, 5);
        Assert.Throws<ArgumentException>(() => loadout.ChooseBranch("arcane"));
        Assert.Throws<ArgumentException>(() => loadout.ChooseBranch("nope"));
        Assert.Throws<ArgumentException>(() => loadout.PointsIn("nope"));
    }

    [Fact]
    public void Reset_ReturnsEverything_KeepsChoice()
    {
        TalentLoadout loadout = Loadout(Mage, 5);
        loadout.ChooseBranch("ice");
        Buy(loadout, "ice_root", "ice_b", "arcane_root");

        Assert.Equal(4, loadout.Reset());

        Assert.Equal(5, loadout.FreePoints);
        Assert.Empty(loadout.Ranks);
        Assert.Equal("ice", loadout.ChosenBranch);
    }

    [Fact]
    public void Restore_ValidLayout_ComesBackWhole()
    {
        TalentLoadout source = Loadout(Mage, 12);
        source.ChooseBranch("ice");
        Buy(source, "ice_root", "ice_b", "ice_root", "ice_root", "ice_key", "arcane_root", "arcane_a");
        TalentLoadout copy = Loadout(Mage, 12);
        int events = 0;
        copy.Changed += () => events++;

        Assert.Empty(copy.Restore(source.ChosenBranch, source.Ranks));

        Assert.Equal(source.Ranks, copy.Ranks);
        Assert.Equal("ice", copy.ChosenBranch);
        Assert.Equal(1, events);
        // Своя же раскладка: восстановление не должно стереть её до чтения.
        Assert.Empty(copy.Restore(copy.ChosenBranch, copy.Ranks));
        Assert.Equal(source.Ranks, copy.Ranks);
    }

    [Fact]
    public void Restore_TooManyPoints_KeepsWhatLevelAllows()
    {
        TalentLoadout loadout = Loadout(Warrior, 4);

        IReadOnlyDictionary<string, int> lost = loadout.Restore(null,
            new Dictionary<string, int> { ["blood_root"] = 3, ["blood_a"] = 2, ["blood_key"] = 1, ["rage_root"] = int.MaxValue });

        Assert.Equal(new Dictionary<string, int> { ["blood_root"] = 3, ["blood_a"] = 1 }, loadout.Ranks);
        Assert.Equal(0, loadout.FreePoints);
        Assert.Equal(new Dictionary<string, int> { ["blood_a"] = 1, ["blood_key"] = 1, ["rage_root"] = int.MaxValue }, lost);
    }

    [Fact]
    public void Restore_LockedNodesAndOtherElement_AreDropped()
    {
        TalentLoadout loadout = Loadout(Mage, 20);

        IReadOnlyDictionary<string, int> lost = loadout.Restore("fire",
            new Dictionary<string, int> { ["fire_root"] = 1, ["ice_root"] = 2, ["arcane_a"] = 1 });

        Assert.Equal(["fire_root"], loadout.Ranks.Keys);
        Assert.Equal(["arcane_a", "ice_root"], lost.Keys.Order());
        // Не ветка на выбор — выбора нет.
        loadout.Restore("arcane", new Dictionary<string, int>());
        Assert.Null(loadout.ChosenBranch);
    }

    [Fact]
    public void Profile_EachClassKeepsItsOwnLoadout()
    {
        var profile = new HeroProfile(Rules);
        GivePoints(profile.HeroLevel, 3);
        TalentLoadout warrior = profile.Talents!;
        Buy(warrior, "blood_root", "blood_a");

        Assert.Equal(ClassChangeResult.Changed, profile.TryChangeClass(ClassIds.Mage, Save.SaveTestData.Catalog));
        Assert.Same(profile.TalentsOf(ClassIds.Mage), profile.Talents);
        // У другого класса те же очки уровня, и все свободны.
        Assert.Equal(3, profile.Talents!.FreePoints);
        profile.Talents.ChooseBranch("fire");
        Buy(profile.Talents, "fire_root");

        // У лучника в этих правилах дерева нет.
        profile.TryChangeClass(ClassIds.Archer, Save.SaveTestData.Catalog);
        Assert.Null(profile.Talents);

        profile.TryChangeClass(ClassIds.Warrior, Save.SaveTestData.Catalog);
        Assert.Same(warrior, profile.Talents);
        Assert.Equal(2, warrior.SpentPoints);
        Assert.Equal(1, profile.TalentsOf(ClassIds.Mage)!.SpentPoints);
        Assert.Null(profile.TalentsOf("nope"));
    }
}
