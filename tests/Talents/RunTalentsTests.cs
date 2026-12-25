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
    public void Choice_IsTakenFromPermanent_AlsoWhenMadeDuringRun()
    {
        TalentLoadout permanent = Loadout(Mage, 0);
        RunTalents run = Run(permanent, 2);
        Assert.Equal(TalentRefusal.BranchNotChosen, run.CheckBuy("fire_root"));

        permanent.ChooseBranch("fire");

        Assert.Equal(TalentRefusal.None, run.TryBuy("fire_root"));
        Assert.Equal(TalentRefusal.OtherBranchChosen, run.CheckBuy("ice_root"));
    }
}
