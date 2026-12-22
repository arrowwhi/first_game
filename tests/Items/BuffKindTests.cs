using Game.Core.Items;

namespace Game.Core.Tests.Items;

public class BuffKindTests
{
    // Числа хранятся в .tres: тест ловит случайную перестановку значений.
    [Fact]
    public void Values_AreStable()
    {
        Assert.Equal(1, (int)BuffKind.DoubleDamage);
        Assert.Equal(2, (int)BuffKind.Speed);
        Assert.Equal(2, Enum.GetValues<BuffKind>().Length);
    }
}
