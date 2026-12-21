using Game.Core.Progression;

namespace Game.Core.Tests.Progression;

public class WalletTests
{
    [Fact]
    public void Default_Empty()
    {
        Assert.Equal(0, new Wallet().Amount);
    }

    [Fact]
    public void Restore_FromNumber()
    {
        Assert.Equal(250, new Wallet(250).Amount);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Wallet(-1));
    }

    [Fact]
    public void Add_IncreasesAndRaisesChanged()
    {
        var wallet = new Wallet(10);
        var seen = new List<int>();
        wallet.Changed += seen.Add;

        wallet.Add(5);
        wallet.Add(0);

        Assert.Equal(15, wallet.Amount);
        Assert.Equal(new[] { 15 }, seen);
    }

    [Fact]
    public void TrySpend_Enough_Spends()
    {
        var wallet = new Wallet(10);
        var seen = new List<int>();
        wallet.Changed += seen.Add;

        Assert.True(wallet.TrySpend(10));

        Assert.Equal(0, wallet.Amount);
        Assert.Equal(new[] { 0 }, seen);
    }

    [Fact]
    public void TrySpend_NotEnough_Refused_NothingChanges()
    {
        var wallet = new Wallet(10);
        int events = 0;
        wallet.Changed += _ => events++;

        Assert.False(wallet.TrySpend(11));

        Assert.Equal(10, wallet.Amount);
        Assert.Equal(0, events);
    }

    [Fact]
    public void Negative_Throws()
    {
        var wallet = new Wallet(10);

        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.Add(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.TrySpend(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.CanAfford(-1));
        Assert.Equal(10, wallet.Amount);
    }

    [Fact]
    public void Add_Overflow_Throws_NothingChanges()
    {
        var wallet = new Wallet(int.MaxValue);

        Assert.Throws<OverflowException>(() => wallet.Add(1));
        Assert.Equal(int.MaxValue, wallet.Amount);
    }
}
