using Game.Core.Combat;
using Game.Core.Stats;

namespace Game.Core.Tests.Combat;

/// <summary>Итоговый множитель урона <see cref="StatId.DamageBonus"/>: ступень после крита, до брони.</summary>
public class DamageBonusTests
{
    private const int Seed = 12345;

    private static readonly CombatRules Rules = new(armorConstant: 100f, critMultiplier: 2f);

    // Все производные с базой 0: нужные значения задаются модификаторами.
    private static readonly StatRules ZeroRules = new(new Dictionary<StatId, DerivedStatRule>());

    // Герой с Силой 10 по правилам по умолчанию: MeleePower = 0,02 × 10 = 0,2.
    private static StatBlock HeroWithStrength10()
    {
        var block = new StatBlock(StatRules.Default);
        block.SetBase(StatId.Strength, 10f);
        return block;
    }

    private static DamageResult Hit(StatBlock attacker, StatBlock target, WeaponType type = WeaponType.Melee) =>
        DamageCalculator.Calculate(10f, type, attacker, target, Rules, new Random(Seed));

    [Fact]
    public void NoBonus_DefaultIsZero_DamageUnchanged()
    {
        var attacker = HeroWithStrength10();
        attacker.AddModifier(new Modifier(StatId.CritChance, ModifierKind.Flat, -1f, this)); // без крита

        Assert.Equal(0f, attacker.Get(StatId.DamageBonus));
        // 10 × (1 + 0,2) = 12, брони нет.
        Assert.Equal(12f, Hit(attacker, new StatBlock(ZeroRules)).Amount, 4);
    }

    [Theory]
    [InlineData(WeaponType.Melee)]
    [InlineData(WeaponType.Ranged)]
    [InlineData(WeaponType.Magic)]
    public void BonusOne_DoublesDamage_ForSword_WithStrength10(WeaponType type)
    {
        var target = new StatBlock(ZeroRules);
        var attacker = HeroWithStrength10();
        DamageResult plain = Hit(attacker, target, type);

        object buff = new();
        attacker.AddModifier(new Modifier(StatId.DamageBonus, ModifierKind.Flat, 1f, buff));
        DamageResult doubled = Hit(attacker, target, type);

        // То же зерно — то же решение о крите: отношение ровно 2 при любой силе типа.
        Assert.Equal(plain.IsCritical, doubled.IsCritical);
        Assert.Equal(plain.Amount * 2f, doubled.Amount, 4);

        attacker.RemoveBySource(buff);
        Assert.Equal(plain.Amount, Hit(attacker, target, type).Amount, 4);
    }

    [Fact]
    public void Bonus_AppliesAfterCrit_BeforeArmor()
    {
        var attacker = new StatBlock(ZeroRules);
        attacker.AddModifier(new Modifier(StatId.CritChance, ModifierKind.Flat, 1f, this));
        attacker.AddModifier(new Modifier(StatId.DamageBonus, ModifierKind.Flat, 1f, this));
        var target = new StatBlock(ZeroRules);
        target.AddModifier(new Modifier(StatId.Armor, ModifierKind.Flat, 100f, this));

        DamageResult result = Hit(attacker, target);

        // 10 × крит 2 × множитель 2 × броня 100/(100+100) = 20.
        Assert.True(result.IsCritical);
        Assert.Equal(20f, result.Amount, 4);
    }

    [Fact]
    public void Bonus_BelowMinusOne_GivesZero_NotNegative()
    {
        var attacker = new StatBlock(ZeroRules);
        attacker.AddModifier(new Modifier(StatId.MeleePower, ModifierKind.Flat, -3f, this)); // 10 × (1 − 3) = −20
        attacker.AddModifier(new Modifier(StatId.DamageBonus, ModifierKind.Flat, -2f, this)); // множитель −1 → 0

        Assert.Equal(0f, Hit(attacker, new StatBlock(ZeroRules)).Amount);
    }

    [Fact]
    public void DamageBonus_IsDerived_WithExplicitNumber()
    {
        Assert.Equal(23, (int)StatId.DamageBonus);
        Assert.True(StatId.DamageBonus.IsDerived());
    }
}
