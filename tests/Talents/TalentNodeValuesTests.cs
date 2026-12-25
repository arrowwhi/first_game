using Game.Core.Talents;

namespace Game.Core.Tests.Talents;

public class TalentNodeValuesTests
{
    private static TalentNodeValues Values() => new(new TalentNodeSpec("strike", 1, 3, 1, new Dictionary<string, float[]>
    {
        ["damage"] = [0.5f, 0.75f, 1f],
        ["radius"] = [2.5f],
    }));

    [Fact]
    public void WithoutChanges_NodeNumbersByRank()
    {
        TalentNodeValues values = Values();
        Assert.Equal([0.5f, 0.75f, 1f], new[] { 1, 2, 3 }.Select(rank => values.Get("damage", rank)));
        Assert.Equal(2.5f, values.Get("radius", 3));
    }

    [Fact]
    public void Changes_ReplaceThenAddThenScale_InAnyOrder()
    {
        TalentNodeValues values = Values();
        values.Set("a", "radius", TalentValueChange.Scale, 0.2f);
        values.Set("b", "radius", TalentValueChange.Scale, 0.3f);
        values.Set("c", "radius", TalentValueChange.Add, 1f);
        values.Set("d", "radius", TalentValueChange.Replace, 3f);
        Assert.Equal(6f, values.Get("radius", 1), 4);
        Assert.Equal(0.5f, values.Get("damage", 1));
    }

    [Fact]
    public void SameSource_ReplacesItsChange_AndIsRemoved()
    {
        TalentNodeValues values = Values();
        object source = new();
        values.Set(source, "radius", TalentValueChange.Scale, 0.2f);
        values.Set(source, "radius", TalentValueChange.Scale, 0.4f);
        Assert.Equal(3.5f, values.Get("radius", 1), 4);
        values.Remove(source);
        Assert.Equal(2.5f, values.Get("radius", 1));
    }

    [Fact]
    public void BadChange_Throws()
    {
        TalentNodeValues values = Values();
        Assert.Throws<ArgumentException>(() => values.Set(this, "none", TalentValueChange.Add, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => values.Set(this, "radius", (TalentValueChange)9, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => values.Set(this, "radius", TalentValueChange.Add, float.NaN));
    }
}
