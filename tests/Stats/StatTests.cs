using Game.Core.Stats;

namespace Game.Core.Tests.Stats;

public class StatTests
{
    private static readonly object SourceA = new();
    private static readonly object SourceB = new();

    private static Modifier Flat(float value, object source) => new(StatId.Strength, ModifierKind.Flat, value, source);

    private static Modifier Percent(float value, object source) => new(StatId.Strength, ModifierKind.Percent, value, source);

    [Fact]
    public void Value_WithoutModifiers_EqualsBase()
    {
        var stat = new Stat(7f);

        Assert.Equal(7f, stat.Value);
    }

    [Fact]
    public void Value_AppliesFlatBeforePercent()
    {
        var stat = new Stat(10f);
        stat.AddModifier(Percent(0.5f, SourceA));
        stat.AddModifier(Flat(10f, SourceA));

        // (10 + 10) × 1,5 = 30, а не 10 × 1,5 + 10 = 25.
        Assert.Equal(30f, stat.Value, 4);
    }

    [Fact]
    public void Value_SumsPercentsInsteadOfMultiplying()
    {
        var stat = new Stat(100f);
        stat.AddModifier(Percent(0.1f, SourceA));
        stat.AddModifier(Percent(0.2f, SourceB));

        // 100 × (1 + 0,1 + 0,2) = 130, а не 100 × 1,1 × 1,2 = 132.
        Assert.Equal(130f, stat.Value, 4);
    }

    [Fact]
    public void RemoveBySource_RemovesOnlyThatSource()
    {
        var stat = new Stat(10f);
        stat.AddModifier(Flat(5f, SourceA));
        stat.AddModifier(Percent(1f, SourceA));
        stat.AddModifier(Flat(3f, SourceB));

        int removed = stat.RemoveBySource(SourceA);

        Assert.Equal(2, removed);
        Assert.Equal(13f, stat.Value, 4);
        Assert.Single(stat.Modifiers);
    }

    [Fact]
    public void RemoveBySource_ComparesSourceByReference()
    {
        // Две разные записи с одинаковыми полями равны по значению, но это разные источники.
        var itemA = new FakeItem("меч");
        var itemB = new FakeItem("меч");
        var stat = new Stat(0f);
        stat.AddModifier(Flat(5f, itemA));
        stat.AddModifier(Flat(3f, itemB));

        stat.RemoveBySource(itemA);

        Assert.Equal(3f, stat.Value, 4);
    }

    [Fact]
    public void RemoveModifier_RemovesExactInstance()
    {
        var stat = new Stat(0f);
        var first = Flat(5f, SourceA);
        var twin = Flat(5f, SourceA);
        stat.AddModifier(first);
        stat.AddModifier(twin);

        Assert.True(stat.RemoveModifier(twin));
        Assert.False(stat.RemoveModifier(twin));
        Assert.Same(first, Assert.Single(stat.Modifiers));
        Assert.Equal(5f, stat.Value, 4);
    }

    [Fact]
    public void Changed_FiresWithNewValue_WhenValueChanges()
    {
        var stat = new Stat(10f);
        var received = new List<float>();
        stat.Changed += received.Add;

        stat.AddModifier(Flat(5f, SourceA));
        stat.Base = 20f;
        stat.RemoveBySource(SourceA);

        Assert.Equal([15f, 25f, 20f], received);
    }

    [Fact]
    public void Changed_DoesNotFire_WhenValueStaysTheSame()
    {
        var stat = new Stat(10f);
        int calls = 0;
        stat.Changed += _ => calls++;

        stat.AddModifier(Flat(0f, SourceA));
        stat.AddModifier(Percent(0f, SourceA));
        stat.Base = 10f;
        stat.RemoveBySource(SourceB);

        Assert.Equal(0, calls);
    }

    private sealed record FakeItem(string Name);
}
