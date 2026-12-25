using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;

namespace Game.Core.Tests.Balance;

/// <summary>Добыча одного захода: опыт, золото (уже с множителем ступени), предметы и зелья здоровья.</summary>
internal sealed record RunReward(int Experience, int Gold, IReadOnlyList<ItemInstance> Items, int HealthPotions, int Kills);

/// <summary>
/// Комната бесконечного режима на глубине: состав (Id → число), опыт и золото (с множителями ступени глубины), предметы,
/// зелья здоровья, суммарное здоровье врагов и их давление (урон в секунду по <see cref="BalanceEnemy.Pressure"/>),
/// оба уже с множителями глубины.
/// </summary>
internal sealed record EndlessRoomReward(int Depth, IReadOnlyDictionary<string, int> Enemies, int Experience, int Gold,
    IReadOnlyList<ItemInstance> Items, int HealthPotions, double EnemyHealth, double EnemyPressure, bool IsBoss)
{
    public int Count => Enemies.Values.Sum();
}

/// <summary>Сборка героя для расчёта силы экипировки: какое оружие в руках и в какую основную идут очки.</summary>
internal enum Build
{
    Melee = 1,
    Bow = 2,
    Staff = 3,
}

/// <summary>
/// Расчёт экономики захода без движка: тот же порядок, что в игре, на функциях Core.
/// <para>
/// Дублирование слоя Godot (повторено здесь, а не вызвано): <c>LootController.DropFor</c> — бросок
/// <c>LootRoller.Roll(таблица, пол ступени, rng)</c>, золото <c>TierSpec.ScaleGold</c>, база <c>LootRoller.PickBase</c>
/// по всем базам, предмет <c>ItemGenerator.Generate</c> уровня ступени, именной <c>PickNamed(...).Create(уровень)</c>;
/// <c>Main.AddExperience</c> — опыт таблицы × <c>TierSpec.ScaleExperience</c> за каждое убийство;
/// <c>RunController</c> — с призванных боссом ни добычи, ни опыта. Все броски — функции Core, повторён только порядок.
/// </para>
/// </summary>
internal sealed class EconomyModel
{
    public EconomyModel(BalanceData data)
    {
        Data = data;
    }

    public BalanceData Data { get; }

    public DifficultyRules Tiers => Data.Profile.Difficulty;

    /// <summary>
    /// Заход на ступени <paramref name="tier"/>, в котором пройдены первые <paramref name="wavesCleared"/> волн
    /// (10 — победа). Поражение на волне W считается как W − 1 пройденных волн без убийств на волне W: нижняя оценка,
    /// в игре опыт и подобранное за убитых на волне W тоже остаются. Всё выпавшее подобрано.
    /// </summary>
    public RunReward Run(int tier, int wavesCleared, Random rng)
    {
        TierSpec spec = Tiers.Tier(tier);
        int itemLevel = Tiers.ItemLevelForTier(tier);
        int experience = 0, gold = 0, potions = 0, kills = 0;
        var items = new List<ItemInstance>();
        foreach (IReadOnlyList<(string EnemyId, int Count)> wave in Data.Waves.Take(wavesCleared))
        {
            foreach ((string enemyId, int count) in wave)
            {
                BalanceLootTable table = Data.TableFor(enemyId);
                for (int i = 0; i < count; i++)
                {
                    kills++;
                    LootDrop drop = LootRoller.Roll(table.Spec, spec.LootRarityWeights, rng);
                    gold += spec.ScaleGold(drop.Gold);
                    if (drop.HealthPotion)
                        potions++;
                    if (drop.ItemRarity is { } rarity)
                    {
                        ItemBaseSpec itemBase = LootRoller.PickBase(Data.Bases, rng);
                        items.Add(ItemGenerator.Generate(itemBase, itemLevel, rarity, Data.Pools[itemBase.Id], rng));
                    }

                    if (drop.Named)
                        items.Add(LootRoller.PickNamed(Data.Named, rng).Create(itemLevel));
                    experience += spec.ScaleExperience(table.Experience);
                }
            }
        }

        return new RunReward(experience, gold, items, potions, kills);
    }

    /// <summary>
    /// Комната бесконечного режима на глубине <paramref name="depth"/>: состав — настоящий <see cref="EndlessRules.EncounterAt"/>
    /// (генератор <paramref name="encounterRng"/>, как у захода), добыча и опыт — как у <c>Main</c> в бесконечном режиме:
    /// ступень глубины <see cref="EndlessRules.TierAt"/> (пол редкости, множители опыта и золота) и уровень предметов
    /// <see cref="EndlessRules.ItemLevelAt"/>. Все враги убиты, всё выпавшее подобрано; призванные боссом — без добычи
    /// и опыта, как в игре, и в здоровье комнаты не входят.
    /// </summary>
    public EndlessRoomReward EndlessRoom(EndlessRules rules, int depth, Random encounterRng, Random lootRng)
    {
        EncounterSpec encounter = rules.EncounterAt(depth, encounterRng);
        TierSpec spec = rules.TierAt(depth);
        int itemLevel = rules.ItemLevelAt(depth);
        int experience = 0, gold = 0, potions = 0;
        double health = 0, pressure = 0;
        var items = new List<ItemInstance>();
        var enemies = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (EncounterGroup group in encounter.Groups)
        {
            enemies[group.EnemyId] = enemies.GetValueOrDefault(group.EnemyId) + group.Count;
            BalanceEnemy enemy = Data.Enemies[group.EnemyId];
            BalanceLootTable table = Data.TableFor(group.EnemyId);
            health += group.Count * enemy.MaxHealth * encounter.HealthMultiplier;
            pressure += group.Count * enemy.Pressure * encounter.DamageMultiplier;
            for (int i = 0; i < group.Count; i++)
            {
                LootDrop drop = LootRoller.Roll(table.Spec, spec.LootRarityWeights, lootRng);
                gold += spec.ScaleGold(drop.Gold);
                if (drop.HealthPotion)
                    potions++;
                if (drop.ItemRarity is { } rarity)
                {
                    ItemBaseSpec itemBase = LootRoller.PickBase(Data.Bases, lootRng);
                    items.Add(ItemGenerator.Generate(itemBase, itemLevel, rarity, Data.Pools[itemBase.Id], lootRng));
                }

                if (drop.Named)
                    items.Add(LootRoller.PickNamed(Data.Named, lootRng).Create(itemLevel));
                experience += spec.ScaleExperience(table.Experience);
            }
        }

        return new EndlessRoomReward(depth, enemies, experience, gold, items, potions, health, pressure, encounter.IsBoss);
    }

    /// <summary>Опыт без бросков: он не случаен.</summary>
    public int Experience(int tier, int wavesCleared)
    {
        TierSpec spec = Tiers.Tier(tier);
        return Data.Waves.Take(wavesCleared).SelectMany(w => w)
            .Sum(e => e.Count * spec.ScaleExperience(Data.TableFor(e.EnemyId).Experience));
    }

    /// <summary>Сколько всего опыта нужно с уровня 1 до уровня <paramref name="level"/>.</summary>
    public int ExperienceToReach(int level)
    {
        int total = 0;
        for (int l = 1; l < level; l++)
            total += Data.Profile.Levels.CostToNext(l);
        return total;
    }
}

/// <summary>
/// Герой в расчёте силы экипировки: уровень и очки (правило раскладки ниже), надетые предметы, кошелёк, магазин.
/// <para>
/// Правила (простые и записаны в отчёте):
/// герой одного класса: оружие (в обоих местах) только своего типа, щит только у мечника;
/// очки — половина (с округлением вверх) в основную характеристику оружия сборки, остальное в Выносливость;
/// надевание — жадно по местам, лучший предмет на место по оценке «атака × запас здоровья»;
/// после захода всё ненадетое продаётся, затем магазин обновляется и покупается лучший по приросту оценки
/// доступный товар, пока прирост больше нуля и хватает золота.
/// </para>
/// </summary>
internal sealed class HeroModel
{
    private static readonly EquipSlot[] SlotOrder =
        [EquipSlot.Weapon1, EquipSlot.Weapon2, EquipSlot.Shield, EquipSlot.Helmet, EquipSlot.Chest, EquipSlot.Boots, EquipSlot.Amulet];

    private readonly BalanceData _data;
    private readonly Dictionary<EquipSlot, ItemInstance?> _equipped = new();

    // Класс сборки: его стартовая база основных (шаг 13) и стартовый набор.
    private readonly HeroClassSpec _heroClass;

    // Чем играет класс: сборка расчёта — одно оружие одного класса из снимка.
    private static string ClassOf(Build build) => build switch
    {
        Build.Melee => ClassIds.Warrior,
        Build.Bow => ClassIds.Archer,
        Build.Staff => ClassIds.Mage,
        _ => throw new ArgumentOutOfRangeException(nameof(build), build, "Сборка без класса."),
    };

    public HeroModel(BalanceData data, Build build)
    {
        _data = data;
        Build = build;
        Level = new HeroLevel(data.Profile.Levels);
        Wallet = new Wallet();
        Shop = new Shop(data.Profile.Shop!, data.Profile.Prices!);
        foreach (EquipSlot slot in SlotOrder)
            _equipped[slot] = null;

        // Герой одного класса (DESIGN.md, 6.6, шаг 13): стартовый набор — набор класса сборки (ClassOf). Fits оставлен: оружие чужого типа и щит не мечнику
        // в набор не попадают ни в какое место.
        HeroClassSpec heroClass = data.Profile.FindClass(ClassOf(build))
            ?? throw new InvalidDataException($"В снимке нет класса для сборки {Build}.");
        _heroClass = heroClass;
        foreach (StartingItem start in heroClass.StartingItems)
        {
            data.Catalog.TryGetBase(start.BaseId, out ItemBaseSpec? b);
            var item = new ItemInstance(b!, start.Level, start.Rarity, []);
            if (!Fits(item, start.Slot.IsWeapon() ? EquipSlot.Weapon1 : start.Slot))
                continue;
            if (!start.Slot.IsWeapon())
                _equipped[start.Slot] = item;
            else if (_equipped[EquipSlot.Weapon1] == null)
                _equipped[EquipSlot.Weapon1] = item;
        }

        // В наборе класса нет оружия: обычное оружие своего типа 1-го уровня.
        if (_equipped[EquipSlot.Weapon1] == null)
        {
            data.Catalog.TryGetBase(MainBaseId, out ItemBaseSpec? b);
            _equipped[EquipSlot.Weapon1] = new ItemInstance(b!, 1, Rarity.Common, []);
        }
    }

    public Build Build { get; }

    public HeroLevel Level { get; }

    public Wallet Wallet { get; }

    public Shop Shop { get; }

    /// <summary>Высшая открытая ступень: по ней магазин выбирает уровень и пол редкости товаров.</summary>
    public int ShopTier { get; set; } = 1;

    public int Bought { get; private set; }

    public int GoldSpent { get; private set; }

    public int GoldFromSales { get; private set; }

    public IReadOnlyDictionary<EquipSlot, ItemInstance?> Equipped => _equipped;

    public string MainBaseId => Build switch
    {
        Build.Melee => "sword",
        Build.Bow => "bow",
        _ => "staff",
    };

    public StatId Primary => Build switch
    {
        Build.Melee => StatId.Strength,
        Build.Bow => StatId.Agility,
        _ => StatId.Intelligence,
    };

    public WeaponType WeaponType => Build switch
    {
        Build.Melee => WeaponType.Melee,
        Build.Bow => WeaponType.Ranged,
        _ => WeaponType.Magic,
    };

    /// <summary>Добыча захода: опыт, раскладка очков, золото, переодевание, продажа ненадетого, магазин.</summary>
    public void TakeRun(RunReward reward, Random rng)
    {
        Level.AddExperience(reward.Experience);
        AllocatePoints();
        Wallet.Add(reward.Gold);
        var pool = new List<ItemInstance>(reward.Items);
        EquipBest(pool);
        SellAll(pool);

        // Как HeroProfile.RestockShop: уровень и пол редкости — высшей открытой ступени (в расчёте герой на ступени 1).
        DifficultyRules tiers = _data.Profile.Difficulty;
        Shop.Restock(tiers.ItemLevelForTier(ShopTier), tiers.Tier(ShopTier).LootRarityWeights, _data.ShopSource, rng);
        while (true)
        {
            double now = Score(_equipped);
            ItemInstance? best = null;
            double bestGain = 1e-9;
            foreach (ItemInstance item in Shop.Stock)
            {
                if (!Wallet.CanAfford(Shop.BuyPrice(item)))
                    continue;
                double gain = BestScoreWith(item) - now;
                if (gain > bestGain)
                {
                    bestGain = gain;
                    best = item;
                }
            }

            if (best == null)
                break;
            int price = Shop.BuyPrice(best);
            var bag = new Backpack(1);
            if (Shop.TryBuy(best, Wallet, bag) != PurchaseResult.Bought)
                throw new InvalidOperationException("Покупка не прошла.");
            Bought++;
            GoldSpent += price;
            var bought = new List<ItemInstance> { best };
            EquipBest(bought);
            SellAll(bought);
        }
    }

    /// <summary>Половина очков (вверх) в основную сборки, остальное в Выносливость.</summary>
    public void AllocatePoints()
    {
        Level.ResetAllocation();
        int points = Level.UnspentPoints;
        int primary = (points + 1) / 2;
        if (primary > 0)
            Level.TryAllocate(Primary, primary);
        if (points - primary > 0)
            Level.TryAllocate(StatId.Endurance, points - primary);
    }

    public StatBlock Stats() => Stats(_equipped);

    public StatBlock Stats(IReadOnlyDictionary<EquipSlot, ItemInstance?> equipped)
    {
        var block = new StatBlock(_data.Profile.Stats);
        // База основных — класса сборки, как у профиля игры (HeroProfile.StartingPrimary), а не общая из правил уровней.
        Level.ApplyTo(block, primary => _heroClass.StartingPrimary(primary, _data.Profile.Levels));
        block.Batch(() =>
        {
            foreach ((EquipSlot slot, ItemInstance? item) in equipped)
            {
                // Щит действует только с оружием ближнего боя в руках (DESIGN.md, 6.3).
                if (item == null || (slot == EquipSlot.Shield && Build != Build.Melee))
                    continue;
                foreach (Modifier m in item.Modifiers())
                    block.AddModifier(m);
            }
        });
        return block;
    }

    /// <summary>Урон в секунду по цели без брони: урон оружия × (1 + сила типа) × крит × скорость атаки.</summary>
    public double Offense(IReadOnlyDictionary<EquipSlot, ItemInstance?> equipped, StatBlock stats)
    {
        ItemInstance? weapon = equipped[EquipSlot.Weapon1];
        if (weapon == null)
            return 0;
        double crit = Math.Clamp(stats.Get(StatId.CritChance), 0f, 1f);
        return weapon.Damage * (1 + stats.Get(DamageCalculator.PowerStat(WeaponType)))
            * (1 + crit * (_data.Combat.CritMultiplier - 1)) * weapon.AttackSpeed * stats.Get(StatId.AttackSpeed);
    }

    /// <summary>Запас здоровья с бронёй: здоровье × (K + броня) / K.</summary>
    public double Toughness(StatBlock stats) =>
        stats.Get(StatId.MaxHealth) * (_data.Combat.ArmorConstant + Math.Max(0f, stats.Get(StatId.Armor))) / _data.Combat.ArmorConstant;

    public double Score(IReadOnlyDictionary<EquipSlot, ItemInstance?> equipped)
    {
        StatBlock stats = Stats(equipped);
        return Offense(equipped, stats) * Toughness(stats);
    }

    private bool Fits(ItemInstance item, EquipSlot slot)
    {
        if (!slot.Accepts(item.Slot))
            return false;
        // Щит — только мечнику; оружие в обоих местах — только своего типа (класс героя, шаг 13).
        if (slot == EquipSlot.Shield)
            return Build == Build.Melee;
        return !slot.IsWeapon() || item.WeaponType == WeaponType;
    }

    private double BestScoreWith(ItemInstance item)
    {
        double best = double.MinValue;
        foreach (EquipSlot slot in SlotOrder)
        {
            if (!Fits(item, slot))
                continue;
            var trial = new Dictionary<EquipSlot, ItemInstance?>(_equipped) { [slot] = item };
            best = Math.Max(best, Score(trial));
        }

        return best;
    }

    // Жадно по местам, два прохода: на место — лучший из надетого и пула. Снятое возвращается в пул.
    private void EquipBest(List<ItemInstance> pool)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            foreach (EquipSlot slot in SlotOrder)
            {
                ItemInstance? current = _equipped[slot];
                double bestScore = Score(_equipped);
                ItemInstance? best = null;
                foreach (ItemInstance candidate in pool)
                {
                    if (!Fits(candidate, slot))
                        continue;
                    _equipped[slot] = candidate;
                    double s = Score(_equipped);
                    if (s > bestScore + 1e-9)
                    {
                        bestScore = s;
                        best = candidate;
                    }
                }

                _equipped[slot] = current;
                if (best != null)
                {
                    pool.Remove(best);
                    if (current != null)
                        pool.Add(current);
                    _equipped[slot] = best;
                }
            }
        }
    }

    private void SellAll(List<ItemInstance> pool)
    {
        foreach (ItemInstance item in pool)
        {
            int price = _data.Profile.Prices!.SellPrice(item);
            Wallet.Add(price);
            GoldFromSales += price;
        }

        pool.Clear();
    }
}
