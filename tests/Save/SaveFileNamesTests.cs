using Game.Core.Save;

namespace Game.Core.Tests.Save;

public class SaveFileNamesTests
{
    private static readonly DateTime Time = new(2026, 12, 22, 14, 30, 5);

    [Fact]
    public void TempName_AddsSuffix()
    {
        Assert.Equal("save.json.tmp", SaveFileNames.TempName("save.json"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void TempName_EmptyName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => SaveFileNames.TempName(name));
    }

    [Fact]
    public void CorruptCopyName_KeepsExtensionLast()
    {
        Assert.Equal("save.corrupt-20261222-143005.json", SaveFileNames.CorruptCopyName("save.json", Time));
    }

    [Fact]
    public void CorruptCopyName_AttemptAddsNumber()
    {
        Assert.Equal("save.corrupt-20261222-143005-2.json", SaveFileNames.CorruptCopyName("save.json", Time, 2));
    }

    [Fact]
    public void CorruptCopyName_NameWithoutExtension()
    {
        Assert.Equal("save.corrupt-20261222-143005", SaveFileNames.CorruptCopyName("save", Time));
    }

    [Fact]
    public void CorruptCopyName_OnlyLastExtensionMoves()
    {
        Assert.Equal("my.save.corrupt-20261222-143005.json", SaveFileNames.CorruptCopyName("my.save.json", Time));
    }

    [Fact]
    public void CorruptCopyName_HasNoColons()
    {
        Assert.DoesNotContain(':', SaveFileNames.CorruptCopyName("save.json", Time));
    }

    [Fact]
    public void CorruptCopyName_DifferentSeconds_DifferentNames()
    {
        Assert.NotEqual(
            SaveFileNames.CorruptCopyName("save.json", Time),
            SaveFileNames.CorruptCopyName("save.json", Time.AddSeconds(1)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("dir/save.json")]
    [InlineData("dir\\save.json")]
    public void CorruptCopyName_BadName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => SaveFileNames.CorruptCopyName(name, Time));
    }

    [Fact]
    public void CorruptCopyName_NegativeAttempt_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveFileNames.CorruptCopyName("save.json", Time, -1));
    }
}
