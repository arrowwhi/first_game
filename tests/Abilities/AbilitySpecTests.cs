using Game.Core.Abilities;
using Game.Core.Combat;

namespace Game.Core.Tests.Abilities;

public class AbilitySpecTests
{
    [Fact]
    public void Constructor_KeepsFields()
    {
        var spec = new AbilitySpec("split_arrow", AbilityKind.Passive, WeaponType.Ranged, 1, 2.5f);

        Assert.Equal("split_arrow", spec.Id);
        Assert.Equal(AbilityKind.Passive, spec.Kind);
        Assert.Equal(WeaponType.Ranged, spec.Weapon);
        Assert.Equal(1, spec.MaxTakes);
        Assert.Equal(2.5f, spec.Weight);
        Assert.Null(spec.Upgrades);
    }

    [Fact]
    public void Constructor_GeneralAbility_HasNoWeapon()
    {
        var spec = new AbilitySpec("crit_chance", AbilityKind.Passive, null, 3, 1f);

        Assert.Null(spec.Weapon);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_EmptyId_Throws(string id)
    {
        Assert.Throws<ArgumentException>(() => new AbilitySpec(id, AbilityKind.Passive, null, 1, 1f));
    }

    [Fact]
    public void Constructor_NullId_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => new AbilitySpec(null!, AbilityKind.Passive, null, 1, 1f));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_MaxTakesBelowOne_Throws(int maxTakes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilitySpec("a", AbilityKind.Passive, null, maxTakes, 1f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Constructor_BadWeight_Throws(float weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilitySpec("a", AbilityKind.Passive, null, 1, weight));
    }

    [Fact]
    public void Constructor_ActiveWithMaxTakesTwo_Throws()
    {
        Assert.Throws<ArgumentException>(() => new AbilitySpec("fireball", AbilityKind.Active, null, 2, 1f));
    }

    [Fact]
    public void Constructor_UnknownEnumValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilitySpec("a", (AbilityKind)0, null, 1, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilitySpec("a", AbilityKind.Passive, (WeaponType)42, 1, 1f));
    }

    [Fact]
    public void Constructor_Upgrade_KeepsUpgradedId()
    {
        var spec = new AbilitySpec("fireball_damage", AbilityKind.Upgrade, null, 3, 1f, upgrades: "fireball");

        Assert.Equal(AbilityKind.Upgrade, spec.Kind);
        Assert.Equal("fireball", spec.Upgrades);
        Assert.Equal(3, spec.MaxTakes);
    }

    [Fact]
    public void Constructor_UpgradeBoundToWeapon_IsAllowed()
    {
        var spec = new AbilitySpec("fireball_staff", AbilityKind.Upgrade, WeaponType.Magic, 1, 1f, upgrades: "fireball");

        Assert.Equal(WeaponType.Magic, spec.Weapon);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_UpgradeWithoutTarget_Throws(string? upgrades)
    {
        var error = Assert.Throws<ArgumentException>(
            () => new AbilitySpec("fireball_damage", AbilityKind.Upgrade, null, 3, 1f, upgrades));
        Assert.Equal("upgrades", error.ParamName);
    }

    [Fact]
    public void Constructor_UpgradeOfItself_Throws()
    {
        var error = Assert.Throws<ArgumentException>(
            () => new AbilitySpec("fireball_damage", AbilityKind.Upgrade, null, 3, 1f, upgrades: "fireball_damage"));
        Assert.Equal("upgrades", error.ParamName);
    }

    [Theory]
    [InlineData(AbilityKind.Passive)]
    [InlineData(AbilityKind.Active)]
    public void Constructor_NotUpgradeWithTarget_Throws(AbilityKind kind)
    {
        var error = Assert.Throws<ArgumentException>(() => new AbilitySpec("a", kind, null, 1, 1f, upgrades: "fireball"));
        Assert.Equal("upgrades", error.ParamName);
    }
}
