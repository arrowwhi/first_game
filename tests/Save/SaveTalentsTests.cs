using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Talents;
using Game.Core.Tests.Talents;
using static Game.Core.Tests.Save.SaveTestData;

namespace Game.Core.Tests.Save;

/// <summary>Таланты в сохранении: раскладки по классам, старые файлы, исчезнувшие узлы и нарушенные правила.</summary>
public class SaveTalentsTests
{
    private static SaveData WithTalents(int level, string heroClass, string? branch, params (string Node, int? Rank)[] ranks)
    {
        SaveData data = Minimal();
        data.Hero!.Level = level;
        data.Hero.Class = ClassIds.Warrior;
        data.Hero.Talents = new Dictionary<string, TalentsSave?>
        {
            [heroClass] = new() { Branch = branch, Ranks = ranks.ToDictionary(r => r.Node, r => r.Rank) },
        };
        return data;
    }

    [Fact]
    public void RoundTrip_AllClasses_SameLayout_NoWarnings()
    {
        var profile = new HeroProfile(TestTalents.Rules);
        TestTalents.GivePoints(profile.HeroLevel, 8);
        TestTalents.Buy(profile.TalentsOf(ClassIds.Warrior)!, "blood_root", "blood_root", "blood_root", "blood_b", "blood_key");
        TalentLoadout mage = profile.TalentsOf(ClassIds.Mage)!;
        mage.ChooseBranch("ice");
        TestTalents.Buy(mage, "ice_root", "arcane_root");

        string json = SaveSerializer.ToJson(SaveMapper.Capture(profile));
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(json);
        Assert.True(read.IsSuccess, read.ErrorMessage);
        (HeroProfile restored, IReadOnlyList<SaveWarning> warnings) = RestoreOk(read.Value, TestTalents.Rules);

        Assert.Empty(warnings);
        Assert.Equal(profile.Talents!.Ranks, restored.Talents!.Ranks);
        Assert.Equal(mage.Ranks, restored.TalentsOf(ClassIds.Mage)!.Ranks);
        Assert.Equal("ice", restored.TalentsOf(ClassIds.Mage)!.ChosenBranch);
        Assert.Equal(json, SaveSerializer.ToJson(SaveMapper.Capture(restored)));
    }

    [Fact]
    public void Capture_EmptyLayoutsAreNotWritten_ChoiceAloneIs()
    {
        var profile = new HeroProfile(TestTalents.Rules);
        Assert.Empty(SaveMapper.Capture(profile).Hero!.Talents!);

        profile.TalentsOf(ClassIds.Mage)!.ChooseBranch("fire");
        Assert.Equal("fire", Assert.Single(SaveMapper.Capture(profile).Hero!.Talents!).Value!.Branch);
    }

    [Fact]
    public void OldFileWithoutField_EmptyLayout_PointsFromLevel()
    {
        SaveData data = Minimal();
        data.Hero!.Level = 5;
        data.Hero.Class = ClassIds.Warrior;

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, TestTalents.Rules);

        Assert.Empty(warnings);
        Assert.True(profile.Talents!.IsEmpty);
        Assert.Equal(4, profile.Talents.FreePoints);
    }

    [Fact]
    public void UnknownNodeAndBranch_DroppedWithWarning_PointsReturned()
    {
        SaveData data = WithTalents(5, ClassIds.Mage, "removed", ("arcane_root", 1), ("removed_node", 2));

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, TestTalents.Rules);

        TalentLoadout mage = profile.TalentsOf(ClassIds.Mage)!;
        Assert.Equal([SaveWarningKind.TalentMissing, SaveWarningKind.TalentMissing], Kinds(warnings));
        Assert.Null(mage.ChosenBranch);
        Assert.Equal(["arcane_root"], mage.Ranks.Keys);
        Assert.Equal(3, mage.FreePoints);
    }

    [Fact]
    public void BrokenRules_ReducedToValid_WithWarnings()
    {
        // Уровень 3 — два очка, а разложено больше; ранг 0 и ранг без числа — мусор.
        SaveData data = WithTalents(3, ClassIds.Warrior, null, ("blood_root", 9), ("blood_key", 1), ("rage_root", 0), ("rage_a", null));

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, TestTalents.Rules);

        Assert.Equal(new Dictionary<string, int> { ["blood_root"] = 2 }, profile.Talents!.Ranks);
        Assert.Equal(0, profile.Talents.FreePoints);
        Assert.Equal(4, warnings.Count);
        Assert.All(warnings, warning => Assert.Equal(SaveWarningKind.TalentInvalid, warning.Kind));
    }

    [Theory]
    [InlineData("removed_class")]
    [InlineData(ClassIds.Archer)] // класс есть, дерева у него нет
    public void ClassWithoutTree_Skipped(string heroClass)
    {
        (_, IReadOnlyList<SaveWarning> warnings) = RestoreOk(WithTalents(3, heroClass, null, ("blood_root", 1)), TestTalents.Rules);
        Assert.Equal([SaveWarningKind.TalentClassUnknown], Kinds(warnings));
    }

    [Fact]
    public void NullEntries_DoNotBreakLoading()
    {
        SaveData data = WithTalents(3, ClassIds.Mage, null);
        data.Hero!.Talents![ClassIds.Warrior] = null;
        data.Hero.Talents[ClassIds.Mage]!.Ranks = null;

        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(data, TestTalents.Rules);

        Assert.Empty(warnings);
        Assert.True(profile.Talents!.IsEmpty);
    }

    [Fact]
    public void RulesWithoutClasses_IgnoreField()
    {
        (HeroProfile profile, IReadOnlyList<SaveWarning> warnings) = RestoreOk(WithTalents(3, ClassIds.Warrior, null, ("blood_root", 1)));
        Assert.Empty(warnings);
        Assert.Null(profile.Talents);
    }
}
