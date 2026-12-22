using Game.Core.Abilities;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Core.Tests.Items;
using Game.Core.Tests.Progression;

namespace Game.Core.Tests.Abilities;

public class AbilityOfferTests
{
    private const int Seed = 12345;

    // Пассивные: общие и привязанные к оружию.
    private static readonly AbilitySpec CritChance = General("crit_chance", 3);
    private static readonly AbilitySpec AttackSpeed = General("attack_speed", 3);
    private static readonly AbilitySpec ExtraLife = General("extra_life", 2, 0.2f);
    private static readonly AbilitySpec WideSwing = Bound("wide_swing", WeaponType.Melee);
    private static readonly AbilitySpec SplitArrow = Bound("split_arrow", WeaponType.Ranged);
    private static readonly AbilitySpec ChainLightning = Bound("chain_lightning", WeaponType.Magic);

    // Применяемые: три общие и одна для дальнего боя.
    private static readonly AbilitySpec Fireball = Active("fireball");
    private static readonly AbilitySpec Heal = Active("heal");
    private static readonly AbilitySpec Blink = Active("blink");
    private static readonly AbilitySpec ArrowRain = Active("arrow_rain", WeaponType.Ranged);

    // Усиления: два общих для огненного шара, одно для него же только с мечом, одно для лечения.
    private static readonly AbilitySpec FireballDamage = Upgrade("fireball_damage", "fireball", 3);
    private static readonly AbilitySpec FireballSplit = Upgrade("fireball_split", "fireball");
    private static readonly AbilitySpec FireballBlade = Upgrade("fireball_blade", "fireball", weapon: WeaponType.Melee);
    private static readonly AbilitySpec HealAmount = Upgrade("heal_amount", "heal", 3);

    private static readonly AbilityPool Pool = new(
    [
        CritChance, AttackSpeed, ExtraLife, WideSwing, SplitArrow, ChainLightning,
        Fireball, Heal, Blink, ArrowRain,
        FireballDamage, FireballSplit, FireballBlade, HealAmount,
    ]);

    private static AbilitySpec General(string id, int maxTakes = 1, float weight = 1f) =>
        new(id, AbilityKind.Passive, null, maxTakes, weight);

    private static AbilitySpec Bound(string id, WeaponType weapon) =>
        new(id, AbilityKind.Passive, weapon, 1, 1f);

    private static AbilitySpec Active(string id, WeaponType? weapon = null, float weight = 1f) =>
        new(id, AbilityKind.Active, weapon, 1, weight);

    private static AbilitySpec Upgrade(string id, string upgrades, int maxTakes = 1, WeaponType? weapon = null) =>
        new(id, AbilityKind.Upgrade, weapon, maxTakes, 1f, upgrades);

    // Делегат с той же сигнатурой, что у RollRegular и RollActive, — как указатель на функцию в C++.
    private delegate IReadOnlyList<AbilitySpec> Roller(
        AbilityPool pool, RunAbilities run, IEnumerable<WeaponType> weapons, Random rng, int size);

    // Для тестов, одинаковых для обоих видов выбора: имя метода из InlineData → сам метод.
    private static Roller ByName(string name) => name switch
    {
        nameof(AbilityOffer.RollRegular) => AbilityOffer.RollRegular,
        nameof(AbilityOffer.RollActive) => AbilityOffer.RollActive,
        _ => throw new ArgumentException(name, nameof(name)),
    };

    // Все варианты, которые вообще могут выпасть: берём размер больше набора.
    private static IReadOnlyList<AbilitySpec> RegularAll(AbilityPool pool, RunAbilities run, params WeaponType[] weapons) =>
        AbilityOffer.RollRegular(pool, run, weapons, new Random(Seed), size: pool.All.Count + 1);

    private static IReadOnlyList<AbilitySpec> ActiveAll(AbilityPool pool, RunAbilities run, params WeaponType[] weapons) =>
        AbilityOffer.RollActive(pool, run, weapons, new Random(Seed), size: pool.All.Count + 1);

    private static void AssertSameIds(IEnumerable<AbilitySpec> expected, IEnumerable<AbilitySpec> actual) =>
        Assert.Equal(expected.Select(s => s.Id).Order(), actual.Select(s => s.Id).Order());

    [Fact]
    public void RollRegular_OffersGeneralAndEquippedWeapon_NotOtherWeapons()
    {
        IReadOnlyList<AbilitySpec> all = RegularAll(Pool, new RunAbilities(), WeaponType.Melee, WeaponType.Ranged);

        AssertSameIds([CritChance, AttackSpeed, ExtraLife, WideSwing, SplitArrow], all);
    }

    [Fact]
    public void RollRegular_SameWeaponTypeTwice_WorksLikeOnce()
    {
        IReadOnlyList<AbilitySpec> all = RegularAll(Pool, new RunAbilities(), WeaponType.Magic, WeaponType.Magic);

        Assert.Contains(ChainLightning, all);
        Assert.DoesNotContain(WideSwing, all);
        Assert.DoesNotContain(SplitArrow, all);
    }

    [Fact]
    public void RollRegular_NoWeapons_OnlyGeneral()
    {
        IReadOnlyList<AbilitySpec> all = RegularAll(Pool, new RunAbilities());

        AssertSameIds([CritChance, AttackSpeed, ExtraLife], all);
    }

    [Fact]
    public void RollRegular_NeverOffersActives()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        WeaponType[] weapons = [WeaponType.Melee, WeaponType.Ranged];

        Assert.DoesNotContain(RegularAll(Pool, run, weapons), spec => spec.Kind == AbilityKind.Active);
        for (int seed = 0; seed < 200; seed++)
        {
            IReadOnlyList<AbilitySpec> offer = AbilityOffer.RollRegular(Pool, run, weapons, new Random(seed));
            Assert.All(offer, spec => Assert.NotEqual(AbilityKind.Active, spec.Kind));
        }
    }

    [Fact]
    public void RollRegular_OffersUpgradesOnlyForTakenActives()
    {
        var run = new RunAbilities();
        Assert.DoesNotContain(RegularAll(Pool, run), spec => spec.Kind == AbilityKind.Upgrade);

        run.Take(Fireball);
        IReadOnlyList<AbilitySpec> all = RegularAll(Pool, run);

        Assert.Contains(FireballDamage, all);
        Assert.Contains(FireballSplit, all);
        Assert.DoesNotContain(HealAmount, all);
    }

    [Fact]
    public void RollRegular_SkipsAbilitiesTakenToTheLimit()
    {
        var run = new RunAbilities();
        run.Take(CritChance);
        run.Take(CritChance); // 2 из 3: ещё предлагается
        run.Take(ExtraLife);
        run.Take(ExtraLife); // 2 из 2: больше не предлагается
        run.Take(Fireball);
        run.Take(FireballSplit); // 1 из 1: больше не предлагается
        run.Take(FireballDamage); // 1 из 3: ещё предлагается

        IReadOnlyList<AbilitySpec> all = RegularAll(Pool, run);

        AssertSameIds([CritChance, AttackSpeed, FireballDamage], all);
    }

    [Fact]
    public void RollRegular_UpgradeBoundToWeapon_OnlyWithThatWeapon()
    {
        var run = new RunAbilities();
        run.Take(Fireball);

        Assert.DoesNotContain(FireballBlade, RegularAll(Pool, run, WeaponType.Ranged));
        Assert.Contains(FireballBlade, RegularAll(Pool, run, WeaponType.Melee));
    }

    [Fact]
    public void RollActive_OffersOnlyActives_GeneralAndEquippedWeapon()
    {
        var run = new RunAbilities();

        AssertSameIds([Fireball, Heal, Blink], ActiveAll(Pool, run));
        AssertSameIds([Fireball, Heal, Blink, ArrowRain], ActiveAll(Pool, run, WeaponType.Ranged));
    }

    [Fact]
    public void RollActive_SkipsTakenActive_AndIsEmptyWhenBothSlotsBusy()
    {
        var run = new RunAbilities();
        run.Take(Fireball);

        AssertSameIds([Heal, Blink, ArrowRain], ActiveAll(Pool, run, WeaponType.Ranged));

        run.Take(Heal);

        Assert.Empty(ActiveAll(Pool, run, WeaponType.Ranged));
        Assert.Empty(AbilityOffer.RollActive(Pool, run, [WeaponType.Ranged], new Random(Seed)));
    }

    [Fact]
    public void RollRegular_GivesThreeDifferentOptions_ForManySeeds()
    {
        var run = new RunAbilities();
        run.Take(Fireball);
        WeaponType[] weapons = [WeaponType.Melee, WeaponType.Ranged];

        for (int seed = 0; seed < 200; seed++)
        {
            IReadOnlyList<AbilitySpec> offer = AbilityOffer.RollRegular(Pool, run, weapons, new Random(seed));

            Assert.Equal(AbilityOffer.DefaultSize, offer.Count);
            Assert.Equal(offer.Count, offer.Select(s => s.Id).Distinct().Count());
            Assert.All(offer, spec => Assert.True(spec.Weapon is null || weapons.Contains(spec.Weapon.Value)));
        }
    }

    [Fact]
    public void RollActive_GivesThreeDifferentOptions_ForManySeeds()
    {
        var run = new RunAbilities();
        WeaponType[] weapons = [WeaponType.Ranged];

        for (int seed = 0; seed < 200; seed++)
        {
            IReadOnlyList<AbilitySpec> offer = AbilityOffer.RollActive(Pool, run, weapons, new Random(seed));

            Assert.Equal(AbilityOffer.DefaultSize, offer.Count);
            Assert.Equal(offer.Count, offer.Select(s => s.Id).Distinct().Count());
            Assert.All(offer, spec => Assert.Equal(AbilityKind.Active, spec.Kind));
        }
    }

    [Fact]
    public void RollRegular_PoorPool_GivesFewerOptions()
    {
        var run = new RunAbilities();

        // Подходят две: общая и ближнего боя; дальнобойная и применяемая отсеиваются.
        var twoFit = new AbilityPool([CritChance, WideSwing, SplitArrow, Fireball]);
        IReadOnlyList<AbilitySpec> two = AbilityOffer.RollRegular(twoFit, run, [WeaponType.Melee], new Random(Seed));
        AssertSameIds([CritChance, WideSwing], two);

        // Не подходит ничего.
        var noneFit = new AbilityPool([SplitArrow, ChainLightning]);
        Assert.Empty(AbilityOffer.RollRegular(noneFit, run, [WeaponType.Melee], new Random(Seed)));

        // Пустой набор.
        Assert.Empty(AbilityOffer.RollRegular(new AbilityPool([]), run, [], new Random(Seed)));
    }

    [Fact]
    public void RollActive_PoorPool_GivesFewerOptions()
    {
        var run = new RunAbilities();

        // Подходят две применяемые; пассивная и дальнобойная применяемая отсеиваются.
        var twoFit = new AbilityPool([CritChance, Fireball, Heal, ArrowRain]);
        IReadOnlyList<AbilitySpec> two = AbilityOffer.RollActive(twoFit, run, [WeaponType.Melee], new Random(Seed));
        AssertSameIds([Fireball, Heal], two);

        // Применяемых в наборе нет.
        var noActives = new AbilityPool([CritChance, AttackSpeed]);
        Assert.Empty(AbilityOffer.RollActive(noActives, run, [], new Random(Seed)));
    }

    [Theory]
    [InlineData(nameof(AbilityOffer.RollRegular))]
    [InlineData(nameof(AbilityOffer.RollActive))]
    public void Roll_SameSeed_SameResult(string method)
    {
        Roller roll = ByName(method);
        var run = new RunAbilities();
        run.Take(Fireball);
        WeaponType[] weapons = [WeaponType.Melee, WeaponType.Ranged];

        IReadOnlyList<AbilitySpec> first = roll(Pool, run, weapons, new Random(Seed), AbilityOffer.DefaultSize);
        IReadOnlyList<AbilitySpec> second = roll(Pool, run, weapons, new Random(Seed), AbilityOffer.DefaultSize);

        Assert.Equal(first, second);
    }

    [Fact]
    public void RollRegular_DifferentSeeds_UsuallyDiffer()
    {
        var run = new RunAbilities();
        WeaponType[] weapons = [WeaponType.Melee, WeaponType.Ranged];

        // Зёрна фиксированные, поэтому тест детерминирован; среди 20 предложений должны быть разные.
        int distinct = Enumerable.Range(0, 20)
            .Select(seed => string.Join(",", AbilityOffer.RollRegular(Pool, run, weapons, new Random(seed)).Select(s => s.Id)))
            .Distinct()
            .Count();

        Assert.True(distinct > 1, "Все 20 зёрен дали одно и то же предложение.");
    }

    [Theory]
    [InlineData(nameof(AbilityOffer.RollRegular), AbilityKind.Passive)]
    [InlineData(nameof(AbilityOffer.RollActive), AbilityKind.Active)]
    public void Roll_HeavierWeight_ComesUpProportionallyMoreOften(string method, AbilityKind kind)
    {
        Roller roll = ByName(method);
        var light = new AbilitySpec("light", kind, null, 1, 1f);
        var heavy = new AbilitySpec("heavy", kind, null, 1, 9f);
        var pool = new AbilityPool([light, heavy]);
        var run = new RunAbilities();
        var rng = new Random(Seed);
        const int Rolls = 10000;

        int heavyCount = 0;
        for (int i = 0; i < Rolls; i++)
        {
            if (roll(pool, run, [], rng, 1)[0] == heavy)
                heavyCount++;
        }

        Assert.InRange(heavyCount / (double)Rolls, 0.87, 0.93);
    }

    [Theory]
    [InlineData(nameof(AbilityOffer.RollRegular))]
    [InlineData(nameof(AbilityOffer.RollActive))]
    public void Roll_SizeZero_IsEmpty(string method)
    {
        Assert.Empty(ByName(method)(Pool, new RunAbilities(), [], new Random(Seed), 0));
    }

    [Theory]
    [InlineData(nameof(AbilityOffer.RollRegular))]
    [InlineData(nameof(AbilityOffer.RollActive))]
    public void Roll_NegativeSize_Throws(string method)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ByName(method)(Pool, new RunAbilities(), [], new Random(Seed), -1));
    }

    // Классы героя (DESIGN.md, 6.6): своего кода у выбора нет. В места для оружия встаёт только оружие класса,
    // а фильтр «оружие этого типа надето» уже есть, поэтому лучнику не предлагаются способности меча, щита и посоха.
    [Fact]
    public void Archer_WithBow_NoMeleeShieldOrMagicAbilities()
    {
        AbilitySpec knockback = Bound("knockback", WeaponType.Melee);
        AbilitySpec shieldThorns = Bound("shield_thorns", WeaponType.Melee);
        var pool = new AbilityPool([CritChance, WideSwing, knockback, shieldThorns, SplitArrow, ChainLightning]);
        ProfileRules rules = TestClasses.Rules(
            new StatRules(new Dictionary<StatId, DerivedStatRule>()),
            new LevelRules(100, 50, 3),
            new DifficultyRules([new TierSpec(1, 1, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })]),
            backpackCapacity: 5);
        var catalog = new ItemCatalog([TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield], []);
        HeroProfile archer = HeroProfile.CreateNew(rules, catalog, HeroClass.Archer);
        // Меч в рюкзаке лучника не надеть: в местах для оружия только лук.
        Assert.False(archer.Equipment.CanEquip(TestItems.Make(TestItems.Sword), EquipSlot.Weapon2));
        WeaponType[] weapons = new[] { EquipSlot.Weapon1, EquipSlot.Weapon2 }
            .Select(archer.Equipment.Get)
            .Where(item => item?.WeaponType is not null)
            .Select(item => item!.WeaponType!.Value)
            .ToArray();

        IReadOnlyList<AbilitySpec> all = RegularAll(pool, new RunAbilities(), weapons);

        AssertSameIds([CritChance, SplitArrow], all);
    }
}
