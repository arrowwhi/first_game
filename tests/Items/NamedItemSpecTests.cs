using Game.Core.Items;
using Game.Core.Stats;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Items;

public class NamedItemSpecTests
{
    private static readonly AffixRoll Crit = new("crit_chance", StatId.CritChance, ModifierKind.Flat, 0.04f);
    private static readonly AffixRoll Strength = new("strength", StatId.Strength, ModifierKind.Flat, 4f);
    private static readonly AffixRoll ManaRegen = new("mana_regen", StatId.ManaRegen, ModifierKind.Flat, 0.5f);
    private static readonly AffixRoll MovePct = new("move_speed", StatId.MoveSpeed, ModifierKind.Percent, 0.08f);

    private static NamedItemSpec Blade() => new("dawn_blade", Sword, Rarity.Epic, [Crit, Strength]);

    [Fact]
    public void Constructor_KeepsValues()
    {
        NamedItemSpec spec = Blade();

        Assert.Equal("dawn_blade", spec.Id);
        Assert.Same(Sword, spec.Base);
        Assert.Equal(Rarity.Epic, spec.Rarity);
        Assert.Equal([Crit, Strength], spec.Affixes);
    }

    [Fact]
    public void Create_Level1_SameValues_NamedIdSet()
    {
        ItemInstance item = Blade().Create(1);

        Assert.Equal("dawn_blade", item.NamedId);
        Assert.True(item.IsNamed);
        Assert.Same(Sword, item.Base);
        Assert.Equal(1, item.Level);
        Assert.Equal(Rarity.Epic, item.Rarity);
        Assert.Equal([Crit, Strength], item.Affixes);
        Assert.Equal(10f, item.Damage);
    }

    [Fact]
    public void Create_HigherLevel_AffixesAndDamageGrowByBaseFormula()
    {
        // Рост меча 0,1: уровень 4 — ×1,3, как у случайного предмета и главного свойства.
        ItemInstance item = Blade().Create(4);

        Assert.Equal(4, item.Level);
        Assert.Equal(Sword.AtLevel(10f, 4), item.Damage);
        Assert.Equal(Sword.AtLevel(0.04f, 4), item.Affixes[0].Value);
        Assert.Equal(Sword.AtLevel(4f, 4), item.Affixes[1].Value);
        // Характеристика и вид не меняются, порядок тот же.
        Assert.Equal(["crit_chance", "strength"], item.Affixes.Select(a => a.AffixId));
        Assert.Equal(StatId.CritChance, item.Affixes[0].Stat);
        Assert.Equal(ModifierKind.Flat, item.Affixes[0].Kind);
    }

    [Fact]
    public void Create_ModifiersComeFromAffixes()
    {
        ItemInstance item = new NamedItemSpec("courier_boots", Boots, Rarity.Epic, [MovePct]).Create(2);

        // У сапог первым идёт броня, затем бонус.
        Assert.Equal(2, item.Modifiers().Count);
        Assert.Equal(StatId.MoveSpeed, item.Modifiers()[1].Stat);
        Assert.Equal(ModifierKind.Percent, item.Modifiers()[1].Kind);
        Assert.Equal(Boots.AtLevel(0.08f, 2), item.Modifiers()[1].Value);
    }

    [Fact]
    public void Create_EachCallNewInstance_ComparedByReference()
    {
        NamedItemSpec spec = Blade();
        ItemInstance a = spec.Create(2);
        ItemInstance b = spec.Create(2);

        // Одинаковые числа, но два разных предмета: модификаторы снимаются по ссылке на источник.
        Assert.NotSame(a, b);
        Assert.NotEqual(a, b);
        Assert.Equal(a.Affixes, b.Affixes);
    }

    [Fact]
    public void AffixCount_NotTiedToRarity_AnyAffix()
    {
        // Эпический с четырьмя бонусами, один из них не из набора амулета (восстановление маны).
        var spec = new NamedItemSpec("deep_well_amulet", Amulet, Rarity.Epic, [Crit, Strength, ManaRegen, MovePct]);

        Assert.Equal(4, spec.Create(1).Affixes.Count);
        Assert.Empty(new NamedItemSpec("plain", Amulet, Rarity.Rare, []).Create(1).Affixes);
    }

    [Fact]
    public void Affixes_CopiedFromCallerList()
    {
        var list = new List<AffixRoll> { Crit };
        var spec = new NamedItemSpec("x", Sword, Rarity.Rare, list);
        list.Add(Strength);

        Assert.Single(spec.Affixes);
    }

    [Fact]
    public void BadInput_Throws()
    {
        Assert.Throws<ArgumentException>(() => new NamedItemSpec("", Sword, Rarity.Epic, []));
        Assert.Throws<ArgumentException>(() => new NamedItemSpec("  ", Sword, Rarity.Epic, []));
        Assert.Throws<ArgumentNullException>(() => new NamedItemSpec(null!, Sword, Rarity.Epic, []));
        Assert.Throws<ArgumentNullException>(() => new NamedItemSpec("x", null!, Rarity.Epic, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NamedItemSpec("x", Sword, (Rarity)0, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NamedItemSpec("x", Sword, (Rarity)99, []));
        Assert.Throws<ArgumentNullException>(() => new NamedItemSpec("x", Sword, Rarity.Epic, null!));
        Assert.Throws<ArgumentNullException>(() => new NamedItemSpec("x", Sword, Rarity.Epic, [Crit, null!]));
        Assert.Throws<ArgumentException>(() => new NamedItemSpec("x", Sword, Rarity.Epic, [Crit, Crit]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Blade().Create(0));
    }
}
