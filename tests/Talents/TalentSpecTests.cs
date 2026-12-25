using Game.Core.Progression;
using Game.Core.Talents;
using static Game.Core.Tests.Talents.TestTalents;

namespace Game.Core.Tests.Talents;

public class TalentSpecTests
{
    private static Dictionary<string, float[]> Values(params float[] byRank) => new() { ["heal"] = byRank };

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(4, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 4, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, 4)]
    public void Node_NumbersOutOfRange_Throw(int tier, int ranks, int cost) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new TalentNodeSpec("node", tier, ranks, cost));

    [Fact]
    public void Node_BadIdOrValues_Throw()
    {
        Assert.Throws<ArgumentException>(() => new TalentNodeSpec(" ", 1, 1, 1));
        Assert.Throws<ArgumentException>(() => new TalentNodeSpec("node", 1, 3, 1, Values(1f, 2f)));
        Assert.Throws<ArgumentException>(() => new TalentNodeSpec("node", 1, 3, 1, Values()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TalentNodeSpec("node", 1, 1, 1, Values(float.NaN)));
        Assert.Throws<ArgumentException>(() => new TalentNodeSpec("node", 1, 1, 1, new Dictionary<string, float[]> { [""] = [1f] }));
    }

    [Fact]
    public void Node_ValueAt_PerRankOrShared_AndCopiesInput()
    {
        float[] heal = [0.02f, 0.04f, 0.06f];
        var node = new TalentNodeSpec("node", 1, 3, 1, new Dictionary<string, float[]> { ["heal"] = heal, ["radius"] = [2.5f] });
        heal[0] = 9f;

        Assert.Equal([0.02f, 0.04f, 0.06f], Enumerable.Range(1, 3).Select(rank => node.ValueAt("heal", rank)));
        Assert.Equal(2.5f, node.ValueAt("radius", 3));
        Assert.Equal([2.5f], node.Values("radius"));
        Assert.True(node.HasValue("heal"));
        Assert.False(node.HasValue("nope"));
        Assert.Throws<ArgumentException>(() => node.ValueAt("nope", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => node.ValueAt("heal", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => node.ValueAt("heal", 4));
    }

    [Fact]
    public void Branch_NodesByTier_AndTotalCost()
    {
        TalentBranchSpec branch = Branch("blood");

        Assert.Equal(["blood_root", "blood_a", "blood_b", "blood_key"], branch.Nodes.Select(node => node.Id));
        Assert.Equal(10, branch.TotalCost);
        Assert.Null(branch.ChoiceGroup);
    }

    [Fact]
    public void Branch_WrongTierRepeatedIdOrEmptyGroup_Throw()
    {
        var root = new TalentNodeSpec("root", 1, 3, 1);
        var a = new TalentNodeSpec("a", 2, 2, 1);
        var b = new TalentNodeSpec("b", 2, 1, 2);
        var key = new TalentNodeSpec("key", 3, 1, 3);

        Assert.Throws<ArgumentException>(() => new TalentBranchSpec("x", a, root, b, key));
        Assert.Throws<ArgumentException>(() => new TalentBranchSpec("x", root, a, a, key));
        Assert.Throws<ArgumentException>(() => new TalentBranchSpec("x", root, a, b, key, " "));
        Assert.Throws<ArgumentException>(() => new TalentBranchSpec("", root, a, b, key));
        Assert.Throws<ArgumentNullException>(() => new TalentBranchSpec("x", root, a, b, null!));
    }

    [Fact]
    public void Tree_BadData_Throws()
    {
        TalentTreeSpec Tree(int threshold, int experience, params TalentBranchSpec[] branches) =>
            new("mage", branches, threshold, experience);

        Assert.Throws<ArgumentException>(() => Tree(5, 350));
        Assert.Throws<ArgumentOutOfRangeException>(() => Tree(0, 350, Branch("a")));
        Assert.Throws<ArgumentOutOfRangeException>(() => Tree(5, 0, Branch("a")));
        Assert.Throws<ArgumentException>(() => Tree(5, 350, Branch("a"), Branch("a")));
        // Одинаковые узлы в разных ветках: сохранение не отличило бы их.
        var twin = new TalentBranchSpec("twin", Branch("a").Root, Branch("b").MiddleA, Branch("b").MiddleB, Branch("b").Keystone);
        Assert.Throws<ArgumentException>(() => Tree(5, 350, Branch("a"), twin));
        // До ключевого узла в ветке 7 очков: порог 8 недостижим.
        Assert.Throws<ArgumentException>(() => Tree(8, 350, Branch("a")));
        Assert.Equal(7, Tree(7, 350, Branch("a")).KeystoneBranchPoints);
        // Группа из одной ветки и две группы.
        Assert.Throws<ArgumentException>(() => Tree(5, 350, Branch("a", "g"), Branch("b")));
        Assert.Throws<ArgumentException>(() => Tree(5, 350, Branch("a", "g"), Branch("b", "g"), Branch("c", "h"), Branch("d", "h")));
    }

    [Fact]
    public void Tree_FindsNodes_AndAvailableBranchesFollowChoice()
    {
        Assert.Equal("ice", Mage.BranchOf("ice_a")!.Id);
        Assert.Equal("ice_a", Mage.FindNode("ice_a")!.Id);
        Assert.Null(Mage.FindNode("nope"));
        Assert.Null(Mage.BranchOf("nope"));
        Assert.Null(Mage.FindBranch("nope"));
        Assert.True(Mage.HasChoice);
        Assert.False(Warrior.HasChoice);
        Assert.Equal(["arcane"], Mage.AvailableBranches(null).Select(branch => branch.Id));
        Assert.Equal(["ice", "arcane"], Mage.AvailableBranches("ice").Select(branch => branch.Id));
    }

    [Fact]
    public void HeroClass_TreeOfOtherClass_Throws() =>
        Assert.Throws<ArgumentException>(() => new HeroClassSpec(ClassIds.Archer, false, [], talents: Warrior));

    [Fact]
    public void Text_SubstitutesAllRanksOrOne()
    {
        var node = new TalentNodeSpec("node", 1, 3, 1, new Dictionary<string, float[]>
        {
            ["heal"] = [0.015f, 0.03f, 0.045f],
            ["radius"] = [2.5f],
        });
        const string template = "лечат на {heal%}% в {radius} м";

        Assert.Equal("лечат на 1,5 / 3 / 4,5% в 2,5 м", TalentText.Format(template, node));
        Assert.Equal("лечат на 3% в 2,5 м", TalentText.Format(template, node, 2));
        Assert.Throws<ArgumentException>(() => TalentText.Format("{nope}", node));
        Assert.Throws<ArgumentOutOfRangeException>(() => TalentText.Format(template, node, 4));
    }
}
