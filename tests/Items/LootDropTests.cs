using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class LootDropTests
{
    [Fact]
    public void Constructor_KeepsValues()
    {
        var drop = new LootDrop(12, healthPotion: true, manaPotion: false, BuffKind.Speed, Rarity.Rare);

        Assert.Equal(12, drop.Gold);
        Assert.True(drop.HealthPotion);
        Assert.False(drop.ManaPotion);
        Assert.Equal(BuffKind.Speed, drop.Buff);
        Assert.Equal(Rarity.Rare, drop.ItemRarity);
        Assert.True(drop.HasItem);
    }

    [Fact]
    public void Constructor_NoItem_HasItemFalse()
    {
        var drop = new LootDrop(0, false, false, null, null);

        Assert.False(drop.HasItem);
        Assert.Null(drop.Buff);
    }

    [Fact]
    public void Equality_ByValue()
    {
        Assert.Equal(new LootDrop(3, true, true, BuffKind.DoubleDamage, Rarity.Epic), new LootDrop(3, true, true, BuffKind.DoubleDamage, Rarity.Epic));
        Assert.NotEqual(new LootDrop(3, true, true, null, Rarity.Epic), new LootDrop(3, true, true, BuffKind.Speed, Rarity.Epic));
    }

    [Fact]
    public void Constructor_BadValues_Throw()
    {
        Assert.Equal("gold", Assert.Throws<ArgumentOutOfRangeException>(() => new LootDrop(-1, false, false, null, null)).ParamName);
        Assert.Equal("buff", Assert.Throws<ArgumentOutOfRangeException>(() => new LootDrop(0, false, false, (BuffKind)0, null)).ParamName);
        Assert.Equal("itemRarity", Assert.Throws<ArgumentOutOfRangeException>(() => new LootDrop(0, false, false, null, (Rarity)9)).ParamName);
    }

    [Fact]
    public void Named_FalseByDefault_KeptByOverload_InEquality()
    {
        var plain = new LootDrop(3, false, false, null, Rarity.Epic);
        var named = new LootDrop(3, false, false, null, Rarity.Epic, named: true);

        Assert.False(plain.Named);
        Assert.True(named.Named);
        // Именной идёт в дополнение к обычному: признак предмета он не меняет.
        Assert.True(named.HasItem);
        Assert.True(new LootDrop(0, false, false, null, null, named: true).Named);
        Assert.False(new LootDrop(0, false, false, null, null, named: true).HasItem);
        Assert.NotEqual(plain, named);
        Assert.Equal(plain, new LootDrop(3, false, false, null, Rarity.Epic, named: false));
    }
}
