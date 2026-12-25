using Game.Core.Combat;
using Game.Core.Stats;

namespace Game.Core.Tests.Combat;

public class DamageCalculatorTests
{
    private const int Seed = 12345;

    // Все производные с базой 0: нужные значения тесты задают модификаторами.
    private static readonly StatRules ZeroRules = new(new Dictionary<StatId, DerivedStatRule>());

    private static readonly CombatRules Rules = new(armorConstant: 100f, critMultiplier: 2f);

    private static StatBlock Block(params (StatId Stat, float Value)[] stats)
    {
        var block = new StatBlock(ZeroRules);
        foreach ((StatId stat, float value) in stats)
            block.AddModifier(new Modifier(stat, ModifierKind.Flat, value, block));
        return block;
    }

    [Fact]
    public void Calculate_NoCrit_WhenCritChanceIsZero()
    {
        var attacker = Block((StatId.MeleePower, 0.5f));
        var target = Block();
        var rng = new Random(Seed);

        for (int i = 0; i < 100; i++)
        {
            DamageResult result = DamageCalculator.Calculate(10f, WeaponType.Melee, attacker, target, Rules, rng);

            Assert.False(result.IsCritical);
            Assert.Equal(15f, result.Amount, 4);
        }
    }

    [Fact]
    public void Calculate_AlwaysCrit_WhenCritChanceIsOne()
    {
        var attacker = Block((StatId.MeleePower, 0.5f), (StatId.CritChance, 1f));
        var target = Block();
        var rng = new Random(Seed);

        for (int i = 0; i < 100; i++)
        {
            DamageResult result = DamageCalculator.Calculate(10f, WeaponType.Melee, attacker, target, Rules, rng);

            Assert.True(result.IsCritical);
            Assert.Equal(30f, result.Amount, 4);
        }
    }

    [Theory]
    [InlineData(0f, 20f)]   // 100 / (100 + 0) = 1
    [InlineData(100f, 10f)] // 100 / (100 + 100) = 0,5
    [InlineData(300f, 5f)]  // 100 / (100 + 300) = 0,25
    public void Calculate_ArmorReducesDamage_ByFormula(float armor, float expected)
    {
        var target = Block((StatId.Armor, armor));

        DamageResult result = DamageCalculator.Calculate(20f, WeaponType.Melee, Block(), target, Rules, new Random(Seed));

        Assert.Equal(expected, result.Amount, 4);
    }

    [Fact]
    public void Calculate_NegativeArmor_CountsAsZero()
    {
        var target = Block((StatId.Armor, -50f));

        DamageResult result = DamageCalculator.Calculate(20f, WeaponType.Melee, Block(), target, Rules, new Random(Seed));

        Assert.Equal(20f, result.Amount, 4);
    }

    [Fact]
    public void Calculate_AppliesCritBeforeArmor()
    {
        var attacker = Block((StatId.CritChance, 1f));
        var target = Block((StatId.Armor, 100f));

        DamageResult result = DamageCalculator.Calculate(10f, WeaponType.Melee, attacker, target, Rules, new Random(Seed));

        // 10 × 2 × 0,5 = 10.
        Assert.Equal(10f, result.Amount, 4);
    }

    [Fact]
    public void Calculate_NeverNegative()
    {
        var attacker = Block((StatId.MeleePower, -3f)); // 10 × (1 − 3) = −20 → 0

        DamageResult result = DamageCalculator.Calculate(10f, WeaponType.Melee, attacker, Block(), Rules, new Random(Seed));

        Assert.Equal(0f, result.Amount);
    }

    [Theory]
    [InlineData(WeaponType.Melee, 11f)]
    [InlineData(WeaponType.Ranged, 12f)]
    [InlineData(WeaponType.Magic, 13f)]
    public void Calculate_UsesPowerOfWeaponType(WeaponType type, float expected)
    {
        var attacker = Block((StatId.MeleePower, 0.1f), (StatId.RangedPower, 0.2f), (StatId.MagicPower, 0.3f));

        DamageResult result = DamageCalculator.Calculate(10f, type, attacker, Block(), Rules, new Random(Seed));

        Assert.Equal(expected, result.Amount, 4);
    }

    [Fact]
    public void Calculate_SameSeed_GivesSameSequence()
    {
        var attacker = Block((StatId.CritChance, 0.5f));
        var target = Block((StatId.Armor, 25f));

        List<DamageResult> Run(int seed)
        {
            var rng = new Random(seed);
            return Enumerable.Range(0, 50)
                .Select(_ => DamageCalculator.Calculate(10f, WeaponType.Ranged, attacker, target, Rules, rng))
                .ToList();
        }

        List<DamageResult> first = Run(Seed);
        List<DamageResult> second = Run(Seed);

        Assert.Equal(first, second);
        // При шансе 0,5 на 50 ударах есть и обычные, и критические: зерно действительно влияет на итог.
        Assert.Contains(first, r => r.IsCritical);
        Assert.Contains(first, r => !r.IsCritical);
    }

    [Fact]
    public void CombatRules_RejectsNonPositiveArmorConstant()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatRules(armorConstant: 0f, critMultiplier: 2f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(0.999f)]
    public void CombatRules_RejectsCritMultiplierBelowOne(float critMultiplier)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatRules(armorConstant: 100f, critMultiplier));
    }

    [Fact]
    public void CombatRules_AcceptsCritMultiplierOfOne()
    {
        var rules = new CombatRules(armorConstant: 100f, critMultiplier: 1f);

        Assert.Equal(1f, rules.CritMultiplier);
    }

    [Fact]
    public void Calculate_AlwaysCritical_CritsAtZeroChance_AndTakesOneRoll()
    {
        var rng = new Random(Seed);
        var expected = new Random(Seed);

        DamageResult result = DamageCalculator.Calculate(10f, WeaponType.Melee, Block(), Block(), Rules, rng, alwaysCritical: true);
        expected.NextDouble();

        Assert.True(result.IsCritical);
        Assert.Equal(20f, result.Amount, 4);
        Assert.Equal(expected.NextDouble(), rng.NextDouble());
    }
}
