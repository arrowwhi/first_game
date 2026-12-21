using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class RarityTests
{
    [Theory]
    [InlineData(Rarity.Common, 0)]
    [InlineData(Rarity.Uncommon, 1)]
    [InlineData(Rarity.Rare, 2)]
    [InlineData(Rarity.Epic, 3)]
    public void AffixCount_MatchesDesignTable(Rarity rarity, int expected)
    {
        Assert.Equal(expected, rarity.AffixCount());
    }

    [Fact]
    public void AffixCount_UnknownRarity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Rarity)99).AffixCount());
    }
}
