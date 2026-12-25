using Game.Core.Talents;
using static Game.Core.Tests.Talents.TestTalents;

namespace Game.Core.Tests.Talents;

public class RunTalentsTests
{
    private static RunTalents Run(TalentLoadout permanent, int points)
    {
        var run = new RunTalents(permanent);
        run.AddExperience(points * RunExperience);
        return run;
    }

    [Fact]
    public void Experience_GivesPointEveryStep_AndKeepsRemainder()
    {
        var run = new RunTalents(Loadout(Warrior, 0));
        int events = 0;
        run.ExperienceChanged += () => events++;

        Assert.Equal(0, run.AddExperience(349));
        Assert.Equal((0, 349), (run.TotalPoints, run.ExperienceIntoPoint));
        Assert.Equal(1, run.AddExperience(1));
        Assert.Equal((1, 0), (run.TotalPoints, run.ExperienceIntoPoint));
        Assert.Equal(3, run.AddExperience(3 * 350 + 10));
        Assert.Equal((4, 10), (run.FreePoints, run.ExperienceIntoPoint));
        Assert.Equal(0, run.AddExperience(0));
        Assert.Equal(3, events);
        Assert.Throws<ArgumentOutOfRangeException>(() => run.AddExperience(-1));
    }

    [Fact]
    public void Experience_OverInt_DoesNotOverflow()
    {
        var run = new RunTalents(Loadout(Warrior, 0));
        run.AddExperience(int.MaxValue);
        run.AddExperience(int.MaxValue);
        Assert.Equal(2L * int.MaxValue, run.Experience);
        Assert.Equal((int)(2L * int.MaxValue / RunExperience), run.TotalPoints);
    }

    [Fact]
    public void Buy_StacksOnPermanent_UpToMaxRank()
    {
        TalentLoadout permanent = Loadout(Warrior, 5);
        Buy(permanent, "blood_root", "blood_root");
        RunTalents run = Run(permanent, 3);
        int events = 0;
        run.Changed += () => events++;

        Assert.Equal(TalentRefusal.None, run.TryBuy("blood_root"));
        Assert.Equal(TalentRefusal.MaxRank, run.TryBuy("blood_root"));

        Assert.Equal((3, 1, 2), (run.Rank("blood_root"), run.RunRank("blood_root"), permanent.Rank("blood_root")));
        Assert.Equal(1, events);
        Assert.Equal(0, run.Rank("nope"));
    }

    [Fact]
    public void Keystone_CountsPermanentAndRunPointsTogether()
    {
        TalentLoadout permanent = Loadout(Warrior, 3);
        Buy(permanent, "blood_root", "blood_root", "blood_root");
        RunTalents run = Run(permanent, 5);

        Assert.Equal(TalentRefusal.MiddleRequired, run.CheckBuy("blood_key"));
        Assert.Equal(TalentRefusal.None, run.TryBuy("blood_b"));
        Assert.Equal(TalentRefusal.None, run.TryBuy("blood_key"));

        Assert.Equal(0, run.FreePoints);
        // Постоянная раскладка не изменилась: новый заход начинается без временных рангов.
        Assert.Equal(["blood_root"], permanent.Ranks.Keys);
        Assert.Equal(0, new RunTalents(permanent).Rank("blood_key"));
    }

    [Fact]
    public void Buy_SpendsOnlyRunPoints()
    {
        TalentLoadout permanent = Loadout(Warrior, 5);
        var run = new RunTalents(permanent);

        Assert.Equal(TalentRefusal.NotEnoughPoints, run.TryBuy("blood_root"));
        run.AddExperience(RunExperience);
        Assert.Equal(TalentRefusal.None, run.TryBuy("blood_root"));
        Assert.Equal(5, permanent.FreePoints);
    }

    [Fact]
    public void FirstChoice_GoesToPermanent_AndOpensBranch()
    {
        TalentLoadout permanent = Loadout(Mage, 0);
        RunTalents run = Run(permanent, 2);
        int events = 0;
        run.Changed += () => events++;
        Assert.Null(run.ChosenBranch);
        Assert.Equal(TalentRefusal.BranchNotChosen, run.CheckBuy("fire_root"));

        Assert.True(run.TryChooseBranch("fire"));

        Assert.Equal(("fire", "fire", 1), (run.ChosenBranch, permanent.ChosenBranch, events));
        Assert.Equal(TalentRefusal.None, run.TryBuy("fire_root"));
        Assert.Equal(TalentRefusal.OtherBranchChosen, run.CheckBuy("ice_root"));
        // Выбор остаётся и новому заходу, временный ранг — нет.
        var next = new RunTalents(permanent);
        Assert.Equal(("fire", 0), (next.ChosenBranch, next.Rank("fire_root")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecondChoice_IsRefused_AndChangesNothing(bool chosenBeforeRun)
    {
        TalentLoadout permanent = Loadout(Mage, 3);
        if (chosenBeforeRun)
        {
            permanent.ChooseBranch("fire");
            Buy(permanent, "fire_root");
        }

        RunTalents run = Run(permanent, 2);
        if (!chosenBeforeRun)
            Assert.True(run.TryChooseBranch("fire"));
        Assert.Equal(TalentRefusal.None, run.TryBuy("fire_root"));
        int rank = run.Rank("fire_root");
        int events = 0;
        run.Changed += () => events++;
        permanent.Changed += () => events++;

        Assert.False(run.TryChooseBranch("ice"));
        Assert.False(run.TryChooseBranch("fire"));

        Assert.Equal(("fire", rank, 1, 0), (run.ChosenBranch, run.Rank("fire_root"), run.FreePoints, events));
        Assert.Equal(chosenBeforeRun ? 1 : 0, permanent.Rank("fire_root"));
    }

    [Fact]
    public void Choice_OfUnknownOrCommonBranch_Throws()
    {
        var run = new RunTalents(Loadout(Mage, 0));
        Assert.Throws<ArgumentException>(() => run.TryChooseBranch("nope"));
        Assert.Throws<ArgumentException>(() => run.TryChooseBranch("arcane"));
        Assert.Null(run.ChosenBranch);
    }

    // Заход не отдаёт постоянную раскладку: сбросить её или сменить в ней стихию через него нельзя.
    [Fact]
    public void PermanentLoadout_IsNotReachableFromRun()
    {
        Type type = typeof(RunTalents);
        Assert.DoesNotContain(type.GetProperties(), property => property.PropertyType == typeof(TalentLoadout));
        Assert.DoesNotContain(type.GetMethods(), method => method.ReturnType == typeof(TalentLoadout));
        Assert.DoesNotContain(type.GetMethods(), method => method.Name is "Reset" or "ChooseBranch");
    }

    [Fact]
    public void RankChanged_ReportsTotalRank_OnlyOnPurchase()
    {
        TalentLoadout permanent = Loadout(Warrior, 1);
        Buy(permanent, "blood_root");
        RunTalents run = Run(permanent, 1);
        var log = new List<string>();
        run.RankChanged += (node, rank) => log.Add($"{node}={rank}");
        run.Changed += () => log.Add("changed");

        run.TryBuy("blood_root");
        run.TryBuy("blood_root");

        Assert.Equal(["blood_root=2", "changed"], log);
        Assert.Equal((1, 1), (run.PermanentRank("blood_root"), run.RunRank("blood_root")));
    }

    [Fact]
    public void PointsGained_ReportsOnlyNewPoints()
    {
        var run = new RunTalents(Loadout(Warrior, 0));
        var log = new List<int>();
        run.PointsGained += log.Add;
        run.AddExperience(349);
        run.AddExperience(1);
        run.AddExperience(2 * 350);
        Assert.Equal([1, 2], log);
    }

    [Fact]
    public void State_ShowsBothLayersThroughOneInterface()
    {
        TalentLoadout permanent = Loadout(Warrior, 3);
        Buy(permanent, "blood_root", "blood_b");
        RunTalents run = Run(permanent, 1);
        run.TryBuy("blood_root");

        ITalentState camp = permanent;
        ITalentState inRun = run;
        Assert.Equal((1, 0, 3), (camp.Rank("blood_root"), camp.RunRank("blood_root"), camp.PointsIn("blood")));
        Assert.Equal((2, 1, 4), (inRun.Rank("blood_root"), inRun.RunRank("blood_root"), inRun.PointsIn("blood")));
        Assert.Throws<ArgumentException>(() => inRun.PointsIn("nope"));
    }
}
