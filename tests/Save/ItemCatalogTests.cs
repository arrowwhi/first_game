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

    private static readonly NamedItemSpec Blade = new("dawn_blade", TestItems.Sword, Rarity.Epic, []);

    [Fact]
    public void TryGetNamed_FindsById_OldConstructorHasNone()
    {
        var catalog = new ItemCatalog([TestItems.Sword], [Strength], [Blade]);

        Assert.True(catalog.TryGetNamed("dawn_blade", out NamedItemSpec? named));
        Assert.Same(Blade, named);
        Assert.False(catalog.TryGetNamed("sword", out _));
        Assert.False(new ItemCatalog([TestItems.Sword], [Strength]).TryGetNamed("dawn_blade", out _));
    }

    [Fact]
    public void Named_DuplicatesAndNulls_Throw()
    {
        Assert.Throws<ArgumentException>(() => new ItemCatalog([], [], [Blade, Blade]));
        Assert.Throws<ArgumentNullException>(() => new ItemCatalog([], [], null!));
        Assert.Throws<ArgumentNullException>(() => new ItemCatalog([], [], [null!]));
        Assert.Throws<ArgumentNullException>(() => new ItemCatalog([], [], []).TryGetNamed(null!, out _));
    }

    [Fact]
    public void InterfaceDefault_TryGetNamed_False()
    {
        // Справочник, написанный до именных, метод не переопределяет: через интерфейс он отвечает «нет такого».
        IItemCatalog catalog = new OldCatalog();

        Assert.False(catalog.TryGetNamed("dawn_blade", out NamedItemSpec? named));
        Assert.Null(named);
    }

    // Реализация только двух старых методов, как до шага 11.
    private sealed class OldCatalog : IItemCatalog
    {
        public bool TryGetBase(string id, out ItemBaseSpec itemBase)
        {
            itemBase = TestItems.Sword;
            return id == "sword";
        }

        public bool TryGetAffix(string id, out AffixSpec affix)
        {
            affix = Strength;
            return id == "strength";
        }
    }
}
