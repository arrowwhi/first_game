using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class CoinSplitTests
{
    [Theory]
    [InlineData(12, 5, new[] { 3, 3, 2, 2, 2 })]
    [InlineData(3, 5, new[] { 1, 1, 1 })]
    [InlineData(10, 5, new[] { 2, 2, 2, 2, 2 })]
    [InlineData(7, 1, new[] { 7 })]
    [InlineData(1, 5, new[] { 1 })]
    public void Split_DividesEvenly_RemainderToFirstCoins(int gold, int maxCoins, int[] expected)
    {
        Assert.Equal(expected, CoinSplit.Split(gold, maxCoins));
    }

    [Fact]
    public void Split_ZeroGold_NoCoins()
    {
        Assert.Empty(CoinSplit.Split(0, 5));
    }

    [Fact]
    public void Split_SumEqualsGold_NoEmptyCoins()
    {
        for (int gold = 0; gold <= 60; gold++)
        {
            for (int max = 1; max <= 7; max++)
            {
                int[] coins = CoinSplit.Split(gold, max);
                Assert.Equal(gold, coins.Sum());
                Assert.Equal(Math.Min(gold, max), coins.Length);
                Assert.All(coins, c => Assert.True(c >= 1));
                Assert.True(coins.Length == 0 || coins.Max() - coins.Min() <= 1);
            }
        }
    }

    [Fact]
    public void Split_InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CoinSplit.Split(-1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoinSplit.Split(5, 0));
    }
}
