using Game.Core.Save;

namespace Game.Core.Tests.Save;

public class DataIdTests
{
    private static readonly HashSet<string> Taken = ["sword", "skeleton_minion"];

    [Theory]
    [InlineData("sword_copy")]
    [InlineData("a")]
    [InlineData("tier2_boss")]
    [InlineData("x1_y2_z3")]
    public void WellFormed_Accepted(string id)
    {
        Assert.True(DataId.IsWellFormed(id));
        Assert.Null(DataId.Problem(id, Taken));
    }

    [Theory]
    [InlineData("Sword")]
    [InlineData("sword copy")]
    [InlineData("sword-copy")]
    [InlineData("_sword")]
    [InlineData("sword_")]
    [InlineData("sword__copy")]
    [InlineData("1sword")]
    [InlineData("меч")]
    public void NotSnakeCase_Rejected(string id)
    {
        Assert.False(DataId.IsWellFormed(id));
        Assert.Contains("snake_case", DataId.Problem(id, Taken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_Rejected(string? id)
    {
        Assert.False(DataId.IsWellFormed(id));
        Assert.Equal("Id пуст.", DataId.Problem(id, Taken));
    }

    [Fact]
    public void TooLong_Rejected()
    {
        string id = new('a', DataId.MaxLength + 1);
        Assert.False(DataId.IsWellFormed(id));
        Assert.Contains("длиннее", DataId.Problem(id, Taken));
        Assert.Null(DataId.Problem(new string('a', DataId.MaxLength), Taken));
    }

    [Fact]
    public void Taken_Rejected()
    {
        Assert.True(DataId.IsWellFormed("skeleton_minion"));
        Assert.Equal("Id «skeleton_minion» уже занят.", DataId.Problem("skeleton_minion", Taken));
    }
}
