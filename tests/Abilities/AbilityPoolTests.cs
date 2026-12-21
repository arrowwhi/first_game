using Game.Core.Abilities;
using Game.Core.Combat;

namespace Game.Core.Tests.Abilities;

public class AbilityPoolTests
{
    private static AbilitySpec Passive(string id) => new(id, AbilityKind.Passive, null, 1, 1f);

    [Fact]
    public void Constructor_DuplicateId_Throws()
    {
        // Поля отличаются, Id совпадает: дубль определяется по Id.
        var first = new AbilitySpec("crit_chance", AbilityKind.Passive, null, 3, 1f);
        var second = new AbilitySpec("crit_chance", AbilityKind.Passive, WeaponType.Melee, 1, 2f);

        Assert.Throws<ArgumentException>(() => new AbilityPool([first, second]));
    }

    [Fact]
    public void All_KeepsOriginalOrder()
    {
        AbilitySpec[] specs = [Passive("c"), Passive("a"), Passive("b")];

        var pool = new AbilityPool(specs);

        Assert.Equal(specs, pool.All);
    }

    [Fact]
    public void All_IsACopy_NotAffectedByLaterChangesOfSource()
    {
        var source = new List<AbilitySpec> { Passive("a") };
        var pool = new AbilityPool(source);

        source.Add(Passive("b"));

        Assert.Single(pool.All);
    }

    [Fact]
    public void Get_ReturnsById_AndThrowsForUnknown()
    {
        AbilitySpec b = Passive("b");
        var pool = new AbilityPool([Passive("a"), b]);

        Assert.Same(b, pool.Get("b"));
        Assert.Throws<KeyNotFoundException>(() => pool.Get("missing"));
    }

    [Fact]
    public void TryGet_ReportsPresence()
    {
        AbilitySpec a = Passive("a");
        var pool = new AbilityPool([a]);

        Assert.True(pool.TryGet("a", out AbilitySpec? found));
        Assert.Same(a, found);
        Assert.False(pool.TryGet("missing", out AbilitySpec? notFound));
        Assert.Null(notFound);
    }

    [Fact]
    public void Constructor_EmptySet_IsAllowed()
    {
        var pool = new AbilityPool([]);

        Assert.Empty(pool.All);
    }

    [Fact]
    public void Constructor_UpgradeOfMissingAbility_Throws()
    {
        var upgrade = new AbilitySpec("fireball_damage", AbilityKind.Upgrade, null, 3, 1f, upgrades: "fireball");

        Assert.Throws<ArgumentException>(() => new AbilityPool([Passive("a"), upgrade]));
    }

    [Fact]
    public void Constructor_UpgradeOfPassive_Throws()
    {
        var upgrade = new AbilitySpec("crit_upgrade", AbilityKind.Upgrade, null, 3, 1f, upgrades: "crit_chance");

        Assert.Throws<ArgumentException>(() => new AbilityPool([Passive("crit_chance"), upgrade]));
    }

    [Fact]
    public void Constructor_UpgradeOfUpgrade_Throws()
    {
        var fireball = new AbilitySpec("fireball", AbilityKind.Active, null, 1, 1f);
        var first = new AbilitySpec("fireball_damage", AbilityKind.Upgrade, null, 3, 1f, upgrades: "fireball");
        var second = new AbilitySpec("fireball_damage_plus", AbilityKind.Upgrade, null, 1, 1f, upgrades: "fireball_damage");

        Assert.Throws<ArgumentException>(() => new AbilityPool([fireball, first, second]));
    }

    [Fact]
    public void Constructor_UpgradeBeforeItsActive_IsAllowed()
    {
        // Ссылки проверяются после сбора всего набора: применяемая может стоять позже усиления.
        var upgrade = new AbilitySpec("fireball_damage", AbilityKind.Upgrade, null, 3, 1f, upgrades: "fireball");
        var fireball = new AbilitySpec("fireball", AbilityKind.Active, null, 1, 1f);

        var pool = new AbilityPool([upgrade, fireball]);

        Assert.Equal([upgrade, fireball], pool.All);
    }
}
