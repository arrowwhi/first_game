using Game.Core.Items;
using Game.Core.Stats;
using static Game.Core.Tests.Items.TestItems;

namespace Game.Core.Tests.Items;

public class EquipmentTests
{
    private readonly StatBlock _stats = new(Rules);
    private readonly Equipment _equipment;

    // Конструктор тестового класса xUnit вызывает перед каждым тестом: у каждого теста свой блок и своя экипировка.
    public EquipmentTests() => _equipment = new Equipment(_stats);

    private void Equip(ItemInstance item, EquipSlot slot) =>
        Assert.True(_equipment.TryEquip(item, slot, out _));

    [Fact]
    public void Equip_AddsModifiers_Unequip_RestoresStats()
    {
        Dictionary<StatId, float> before = Snapshot(_stats);
        ItemInstance helmet = Make(Helmet, strength: 3f);

        Assert.True(_equipment.TryEquip(helmet, EquipSlot.Helmet, out ItemInstance? previous));

        Assert.Null(previous);
        Assert.Same(helmet, _equipment.Get(EquipSlot.Helmet));
        Assert.Equal(5f, _stats.Get(StatId.Armor));
        Assert.Equal(3f, _stats.Get(StatId.Strength));

        Assert.Same(helmet, _equipment.Unequip(EquipSlot.Helmet));

        Assert.Null(_equipment.Get(EquipSlot.Helmet));
        Assert.Equal(before, Snapshot(_stats));
    }

    [Fact]
    public void Equip_Replace_ReturnsOld_AndRemovesOnlyItsModifiers()
    {
        ItemInstance helmet = Make(Helmet, strength: 3f);
        ItemInstance oldChest = Make(Chest, strength: 2f);
        ItemInstance newChest = Make(Chest, strength: 5f);
        Equip(helmet, EquipSlot.Helmet);
        Equip(oldChest, EquipSlot.Chest);

        Assert.True(_equipment.TryEquip(newChest, EquipSlot.Chest, out ItemInstance? previous));

        Assert.Same(oldChest, previous);
        Assert.Same(newChest, _equipment.Get(EquipSlot.Chest));
        Assert.Equal(8f, _stats.Get(StatId.Strength)); // 3 шлема + 5 нового нагрудника
        Assert.Equal(15f, _stats.Get(StatId.Armor)); // 5 шлема + 10 нагрудника
    }

    [Theory]
    [InlineData(EquipSlot.Helmet)]
    [InlineData(EquipSlot.Shield)]
    [InlineData(EquipSlot.Amulet)]
    public void Equip_WeaponIntoWrongSlot_Refused_NothingChanges(EquipSlot slot)
    {
        Equip(Make(Helmet, strength: 1f), EquipSlot.Helmet);
        Dictionary<StatId, float> before = Snapshot(_stats);
        ItemInstance? current = _equipment.Get(slot);
        int events = 0;
        _equipment.SlotChanged += (_, _) => events++;

        Assert.False(_equipment.TryEquip(Make(Sword, strength: 4f), slot, out ItemInstance? previous));

        Assert.Null(previous);
        Assert.Same(current, _equipment.Get(slot));
        Assert.Equal(before, Snapshot(_stats));
        Assert.Equal(0, events);
    }

    [Theory]
    [InlineData(EquipSlot.Weapon1)]
    [InlineData(EquipSlot.Weapon2)]
    [InlineData(EquipSlot.Chest)]
    public void Equip_ArmorIntoWrongSlot_Refused(EquipSlot slot)
    {
        Assert.False(_equipment.TryEquip(Make(Helmet), slot, out _));
        Assert.Null(_equipment.Get(slot));
    }

    [Fact]
    public void Equip_SameInstanceInTwoPlaces_Refused()
    {
        ItemInstance sword = Make(Sword, strength: 2f);
        Equip(sword, EquipSlot.Weapon1);
        Dictionary<StatId, float> before = Snapshot(_stats);

        Assert.False(_equipment.TryEquip(sword, EquipSlot.Weapon2, out _));
        Assert.False(_equipment.TryEquip(sword, EquipSlot.Weapon1, out _));

        Assert.Same(sword, _equipment.Get(EquipSlot.Weapon1));
        Assert.Null(_equipment.Get(EquipSlot.Weapon2));
        Assert.Equal(before, Snapshot(_stats));
        Assert.Equal(EquipSlot.Weapon1, _equipment.SlotOf(sword));
    }

    [Fact]
    public void BothWeapons_BonusesAlwaysApply()
    {
        Equip(Make(Sword, strength: 2f), EquipSlot.Weapon1);
        Equip(Make(Bow, strength: 3f), EquipSlot.Weapon2);
        Assert.Equal(5f, _stats.Get(StatId.Strength));

        _equipment.SetActiveWeapon(EquipSlot.Weapon2);

        Assert.Equal(5f, _stats.Get(StatId.Strength));
    }

    [Fact]
    public void Shield_FollowsActiveWeapon_InAllTransitions()
    {
        var shieldEvents = new List<bool>();
        _equipment.ShieldActiveChanged += shieldEvents.Add;
        ItemInstance sword = Make(Sword);
        ItemInstance shield = Make(Shield, strength: 4f);

        // Лук в активном месте, меч во втором: щит надет, но выключен целиком, вместе с бонусами.
        Equip(Make(Bow), EquipSlot.Weapon1);
        Equip(sword, EquipSlot.Weapon2);
        Equip(shield, EquipSlot.Shield);
        Assert.False(_equipment.IsShieldActive);
        Assert.Equal(0f, _stats.Get(StatId.ShieldDurability));
        Assert.Equal(0f, _stats.Get(StatId.Strength));

        // Переключились на меч: щит включился.
        _equipment.SetActiveWeapon(EquipSlot.Weapon2);
        Assert.True(_equipment.IsShieldActive);
        Assert.Equal(50f, _stats.Get(StatId.ShieldDurability));
        Assert.Equal(4f, _stats.Get(StatId.Strength));

        // Сняли меч из активного места: руки пусты, щит выключен.
        _equipment.Unequip(EquipSlot.Weapon2);
        Assert.False(_equipment.IsShieldActive);
        Assert.Equal(0f, _stats.Get(StatId.ShieldDurability));

        // Надели меч обратно в активное место: включился.
        Equip(sword, EquipSlot.Weapon2);
        Assert.True(_equipment.IsShieldActive);

        // Заменили меч посохом в активном месте: выключился.
        Equip(Make(Staff), EquipSlot.Weapon2);
        Assert.False(_equipment.IsShieldActive);
        Assert.Equal(0f, _stats.Get(StatId.ShieldDurability));

        Assert.Equal(new[] { true, false, true, false }, shieldEvents);
    }

    [Fact]
    public void Shield_WithoutAnyWeapon_IsOff()
    {
        Equip(Make(Shield), EquipSlot.Shield);

        Assert.False(_equipment.IsShieldActive);
        Assert.Equal(0f, _stats.Get(StatId.ShieldDurability));
    }

    [Fact]
    public void Shield_EquipAndUnequip_WhileMeleeActive()
    {
        Equip(Make(Sword), EquipSlot.Weapon1);
        Dictionary<StatId, float> before = Snapshot(_stats);
        var shieldEvents = new List<bool>();
        _equipment.ShieldActiveChanged += shieldEvents.Add;

        Equip(Make(Shield), EquipSlot.Shield);
        Assert.True(_equipment.IsShieldActive);
        Assert.Equal(50f, _stats.Get(StatId.ShieldDurability));

        _equipment.Unequip(EquipSlot.Shield);
        Assert.False(_equipment.IsShieldActive);
        Assert.Equal(before, Snapshot(_stats));
        Assert.Equal(new[] { true, false }, shieldEvents);
    }

    [Fact]
    public void Shield_Inactive_UnequipLeavesStatsIntact()
    {
        Equip(Make(Bow), EquipSlot.Weapon1);
        Dictionary<StatId, float> before = Snapshot(_stats);
        Equip(Make(Shield, strength: 2f), EquipSlot.Shield);

        Assert.NotNull(_equipment.Unequip(EquipSlot.Shield));

        Assert.Equal(before, Snapshot(_stats));
    }

    [Fact]
    public void SetActiveWeapon_NotWeaponSlot_Throws_NothingChanges()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => _equipment.SetActiveWeapon(EquipSlot.Shield));

        Assert.Equal("slot", ex.ParamName);
        Assert.Equal(EquipSlot.Weapon1, _equipment.ActiveWeapon);
    }

    [Fact]
    public void SetActiveWeapon_RaisesEventOnlyOnChange()
    {
        var events = new List<EquipSlot>();
        _equipment.ActiveWeaponChanged += events.Add;

        _equipment.SetActiveWeapon(EquipSlot.Weapon1);
        _equipment.SetActiveWeapon(EquipSlot.Weapon2);

        Assert.Equal(new[] { EquipSlot.Weapon2 }, events);
        Assert.Equal(EquipSlot.Weapon2, _equipment.ActiveWeapon);
        Assert.Null(_equipment.ActiveWeaponItem);
    }

    [Fact]
    public void SlotChanged_AfterStatsUpdated()
    {
        ItemInstance helmet = Make(Helmet);
        var events = new List<(EquipSlot, ItemInstance?, float)>();
        _equipment.SlotChanged += (slot, item) => events.Add((slot, item, _stats.Get(StatId.Armor)));

        Equip(helmet, EquipSlot.Helmet);
        _equipment.Unequip(EquipSlot.Helmet);

        Assert.Equal(new (EquipSlot, ItemInstance?, float)[]
        {
            (EquipSlot.Helmet, helmet, 5f),
            (EquipSlot.Helmet, null, 0f),
        }, events);
    }

    [Fact]
    public void Replace_OneChangedPerStat_NoIntermediateValues()
    {
        var stats = new StatBlock(new StatRules(new Dictionary<StatId, DerivedStatRule>
        {
            [StatId.MaxHealth] = new(100f),
        }));
        var equipment = new Equipment(stats);
        var oldAmulet = new ItemInstance(Amulet, 1, Rarity.Common,
            [new AffixRoll("health_pct", StatId.MaxHealth, ModifierKind.Percent, 0.5f)]);
        var newAmulet = new ItemInstance(Amulet, 1, Rarity.Common,
        [
            new AffixRoll("health_pct", StatId.MaxHealth, ModifierKind.Percent, 0.5f),
            new AffixRoll("health", StatId.MaxHealth, ModifierKind.Flat, 10f),
        ]);
        Assert.True(equipment.TryEquip(oldAmulet, EquipSlot.Amulet, out _));
        Assert.Equal(150f, stats.Get(StatId.MaxHealth));
        var seen = new List<(StatId, float)>();
        stats.Changed += id => seen.Add((id, stats.Get(id)));

        Assert.True(equipment.TryEquip(newAmulet, EquipSlot.Amulet, out _));

        // Без пакетной правки было бы 100, 150, 165.
        Assert.Equal([(StatId.MaxHealth, 165f)], seen);
    }

    [Fact]
    public void Replace_WithEqualBonuses_NoChangedAtAll()
    {
        Equip(Make(Helmet, strength: 2f), EquipSlot.Helmet);
        var events = new List<StatId>();
        _stats.Changed += events.Add;

        Equip(Make(Helmet, strength: 2f), EquipSlot.Helmet);

        Assert.Empty(events);
    }

    [Fact]
    public void Unequip_EmptySlot_ReturnsNull_NoEvents()
    {
        int events = 0;
        _equipment.SlotChanged += (_, _) => events++;

        Assert.Null(_equipment.Unequip(EquipSlot.Boots));
        Assert.Equal(0, events);
    }

    [Fact]
    public void UnknownSlot_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _equipment.Get((EquipSlot)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => _equipment.TryEquip(Make(Sword), (EquipSlot)99, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => _equipment.Unequip((EquipSlot)99));
    }

    [Fact]
    public void NullItem_Throws_EvenForWrongSlot()
    {
        Assert.Throws<ArgumentNullException>(() => _equipment.TryEquip(null!, EquipSlot.Helmet, out _));
        Assert.Throws<ArgumentNullException>(() => _equipment.CanEquip(null!, EquipSlot.Helmet));
        Assert.Throws<ArgumentNullException>(() => _equipment.SlotOf(null!));
    }

    [Fact]
    public void Constructor_NullStats_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Equipment(null!));
    }
}
