using Game.Core.Abilities;
using Game.Core.Combat;

namespace Game.Core.Tests.Abilities;

public class AbilityOfferTests
{
    private const int Seed = 12345;

    private static readonly AbilitySpec CritChance = General("crit_chance", 3);
    private static readonly AbilitySpec AttackSpeed = General("attack_speed", 3);
    private static readonly AbilitySpec ExtraLife = General("extra_life", 2, 0.2f);
    private static readonly AbilitySpec WideSwing = Bound("wide_swing", WeaponType.Melee);
    private static readonly AbilitySpec SplitArrow = Bound("split_arrow", WeaponType.Ranged);
    private static readonly AbilitySpec ChainLightning = Bound("chain_lightning", WeaponType.Magic);
    private static readonly AbilitySpec Fireball = new("fireball", AbilityKind.Active, null, 1, 1f);

    private static readonly AbilityPool Pool = new(
        [CritChance, AttackSpeed, ExtraLife, WideSwing, SplitArrow, ChainLightning, Fireball]);

    private static AbilitySpec General(string id, int maxTakes = 1, float weight = 1f) =>
        new(id, AbilityKind.Passive, null, maxTakes, weight);

    private static AbilitySpec Bound(string id, WeaponType weapon) =>
        new(id, AbilityKind.Passive, weapon, 1, 1f);

    // Все варианты, которые вообще могут выпасть: берём размер больше набора.
    private static IReadOnlyList<AbilitySpec> RollAll(AbilityPool pool, RunAbilities run, params WeaponType[] weapons) =>
        AbilityOffer.Roll(pool, run, weapons, new Random(Seed), size: pool.All.Count + 1);

    [Fact]
    public void Roll_OffersGeneralAndEquippedWeapon_NotOtherWeapons()
    {
        IReadOnlyList<AbilitySpec> all = RollAll(Pool, new RunAbilities(), WeaponType.Melee, WeaponType.Ranged);

        Assert.Equal(
            new[] { CritChance, AttackSpeed, ExtraLife, WideSwing, SplitArrow, Fireball }.Select(s => s.Id).Order(),
            all.Select(s => s.Id).Order());
    }

    [Fact]
    public void Roll_SameWeaponTypeTwice_WorksLikeOnce()
    {
        IReadOnlyList<AbilitySpec> all = RollAll(Pool, new RunAbilities(), WeaponType.Magic, WeaponType.Magic);

        Assert.Contains(ChainLightning, all);
        Assert.DoesNotContain(WideSwing, all);
        Assert.DoesNotContain(SplitArrow, all);
    }

    [Fact]
    public void Roll_NoWeapons_OnlyGeneral()
    {
        IReadOnlyList<AbilitySpec> all = RollAll(Pool, new RunAbilities());

        Assert.All(all, spec => Assert.Null(spec.Weapon));
        Assert.Equal(4, all.Count);
    }

    [Fact]
    public void Roll_SkipsAbilitiesTakenToTheLimit()
    {
        var run = new RunAbilities();
        run.Take(CritChance);
        run.Take(CritChance); // 2 из 3: ещё предлагается
        run.Take(ExtraLife);
        run.Take(ExtraLife); // 2 из 2: больше не предлагается
        run.Take(Fireball);

        IReadOnlyList<AbilitySpec> all = RollAll(Pool, run);

        Assert.Equal(new[] { CritChance, AttackSpeed }.Select(s => s.Id).Order(), all.Select(s => s.Id).Order());
    }

    [Fact]
    public void Roll_GivesThreeDifferentOptions_ForManySeeds()
    {
        var run = new RunAbilities();
        WeaponType[] weapons = [WeaponType.Melee, WeaponType.Ranged];

        for (int seed = 0; seed < 200; seed++)
        {
            IReadOnlyList<AbilitySpec> offer = AbilityOffer.Roll(Pool, run, weapons, new Random(seed));

            Assert.Equal(AbilityOffer.DefaultSize, offer.Count);
            Assert.Equal(offer.Count, offer.Select(s => s.Id).Distinct().Count());
            Assert.All(offer, spec => Assert.True(spec.Weapon is null || weapons.Contains(spec.Weapon.Value)));
        }
    }

    [Fact]
    public void Roll_PoorPool_GivesFewerOptions()
    {
        var run = new RunAbilities();

        // Подходят две: общая и ближнего боя; дальнобойная отсеивается.
        var twoFit = new AbilityPool([CritChance, WideSwing, SplitArrow]);
        IReadOnlyList<AbilitySpec> two = AbilityOffer.Roll(twoFit, run, [WeaponType.Melee], new Random(Seed));
        Assert.Equal(2, two.Count);
        Assert.Equal(new[] { CritChance.Id, WideSwing.Id }.Order(), two.Select(s => s.Id).Order());

        // Не подходит ничего.
        var noneFit = new AbilityPool([SplitArrow, ChainLightning]);
        Assert.Empty(AbilityOffer.Roll(noneFit, run, [WeaponType.Melee], new Random(Seed)));

        // Пустой набор.
        Assert.Empty(AbilityOffer.Roll(new AbilityPool([]), run, [], new Random(Seed)));
    }

    [Fact]
    public void Roll_SameSeed_SameResult()
    {
        var run = new RunAbilities();
        WeaponType[] weapons = [WeaponType.Melee, WeaponType.Ranged];

        IReadOnlyList<AbilitySpec> first = AbilityOffer.Roll(Pool, run, weapons, new Random(Seed));
        IReadOnlyList<AbilitySpec> second = AbilityOffer.Roll(Pool, run, weapons, new Random(Seed));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Roll_DifferentSeeds_UsuallyDiffer()
    {
        var run = new RunAbilities();
        WeaponType[] weapons = [WeaponType.Melee, WeaponType.Ranged];

        // Зёрна фиксированные, поэтому тест детерминирован; среди 20 предложений должны быть разные.
        int distinct = Enumerable.Range(0, 20)
            .Select(seed => string.Join(",", AbilityOffer.Roll(Pool, run, weapons, new Random(seed)).Select(s => s.Id)))
            .Distinct()
            .Count();

        Assert.True(distinct > 1, "Все 20 зёрен дали одно и то же предложение.");
    }

    [Fact]
    public void Roll_HeavierWeight_ComesUpProportionallyMoreOften()
    {
        AbilitySpec light = General("light", weight: 1f);
        AbilitySpec heavy = General("heavy", weight: 9f);
        var pool = new AbilityPool([light, heavy]);
        var run = new RunAbilities();
        var rng = new Random(Seed);
        const int Rolls = 10000;

        int heavyCount = 0;
        for (int i = 0; i < Rolls; i++)
        {
            if (AbilityOffer.Roll(pool, run, [], rng, size: 1)[0] == heavy)
                heavyCount++;
        }

        Assert.InRange(heavyCount / (double)Rolls, 0.87, 0.93);
    }

    [Fact]
    public void Roll_SizeZero_IsEmpty()
    {
        Assert.Empty(AbilityOffer.Roll(Pool, new RunAbilities(), [], new Random(Seed), size: 0));
    }

    [Fact]
    public void Roll_NegativeSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => AbilityOffer.Roll(Pool, new RunAbilities(), [], new Random(Seed), size: -1));
    }
}
