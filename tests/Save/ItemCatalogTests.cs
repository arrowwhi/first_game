using Game.Core.Items;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Core.Tests.Items;

namespace Game.Core.Tests.Save;

public class ItemCatalogTests
{
    private static readonly AffixSpec Strength = new("strength", StatId.Strength, ModifierKind.Flat, 1f, 2f);

    [Fact]
    public void TryGet_FindsById()
    {
        var catalog = new ItemCatalog([TestItems.Sword, TestItems.Helmet], [Strength]);

        Assert.True(catalog.TryGetBase("sword", out ItemBaseSpec? sword));
        Assert.Same(TestItems.Sword, sword);
        Assert.True(catalog.TryGetAffix("strength", out AffixSpec? affix));
        Assert.Same(Strength, affix);
        Assert.False(catalog.TryGetBase("bow", out _));
        Assert.False(catalog.TryGetAffix("agility", out _));
    }

    [Fact]
    public void Duplicates_Throw()
    {
        Assert.Throws<ArgumentException>(() => new ItemCatalog([TestItems.Sword, TestItems.Sword], []));
        Assert.Throws<ArgumentException>(() => new ItemCatalog([], [Strength, Strength]));
    }

    [Fact]
    public void Nulls_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new ItemCatalog(null!, []));
        Assert.Throws<ArgumentNullException>(() => new ItemCatalog([], null!));
        Assert.Throws<ArgumentNullException>(() => new ItemCatalog([null!], []));
        Assert.Throws<ArgumentNullException>(() => new ItemCatalog([], [null!]));
        var catalog = new ItemCatalog([], []);
        Assert.Throws<ArgumentNullException>(() => catalog.TryGetBase(null!, out _));
        Assert.Throws<ArgumentNullException>(() => catalog.TryGetAffix(null!, out _));
    }
}
