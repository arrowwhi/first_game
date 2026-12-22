using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценариев ступеней сложности (checks/tiers/, checks/items/tier_loot.gd): открывает ступени в профиле
/// <see cref="Session"/>, бросает добычу <see cref="LootController"/> пачками и считает точные доли редкостей,
/// золото и ассортимент магазина. Не автозагрузка и ни в одной сцене не стоит: сценарий создаёт её сам.
/// </summary>
public partial class TierProbe : RefCounted
{
    private static DifficultyRules Rules() =>
        GD.Load<DifficultyRulesDef>("res://data/difficulty/difficulty_rules.tres").ToSpec();

    // Setup добычи с параметрами ступени (перегрузка с TierSpec видна только из C#).
    public void SetupTier(LootController loot, Node3D scene, ItemDatabaseDef db, LootTableMapDef map, int tier, long seed)
    {
        var hero = scene.GetNode<Game.Player.Hero>("Hero");
        loot.Setup(hero, hero.Health, hero.Stats, scene.GetNode<Node3D>("Pickups"), db, map, tier, Rules().Tier(tier),
            (ulong)seed, 100000);
    }

    // count смертей врага подряд; после каждой арена очищается (раскладка не появляется).
    // Итог: [без предмета, Common, Uncommon, Rare, Epic, сумма золота, именных].
    public long[] RollBatch(LootController loot, string enemyId, int count)
    {
        var r = new long[7];
        var far = new Vector3(40, 0, 40);
        for (int i = 0; i < count; i++)
        {
            loot.DropFor(enemyId, far);
            LootDrop d = loot.LastDrop!;
            r[d.ItemRarity is { } x ? (int)x : 0]++;
            r[5] += d.Gold;
            if (d.Named) r[6]++;
            loot.ClearArena();
        }
        return r;
    }

    // Отпечаток последовательности бросков: для сравнения «без ступени» и «ступень 1».
    public string Fingerprint(LootController loot, string enemyId, int count)
    {
        var parts = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            loot.DropFor(enemyId, new Vector3(40, 0, 40));
            LootDrop d = loot.LastDrop!;
            parts.Add($"{d.Gold},{d.HealthPotion},{d.ManaPotion},{d.Buff},{d.ItemRarity},{d.Named}");
            loot.ClearArena();
        }
        return string.Join(";", parts);
    }

    // Точные доли (формула P(≤r) = Fт × Fп) для таблицы врага на ступени: [C, U, R, E].
    public double[] Expected(LootTableMapDef map, string enemyId, int tier) =>
        Shares(map.TableFor(enemyId).ItemRarityWeights, Rules().Tier(tier).LootRarityWeights);

    // Среднее золото одной смерти на ступени: среднее ScaleGold по диапазону таблицы.
    public double ExpectedGold(LootTableMapDef map, string enemyId, int tier)
    {
        LootTableSpec t = map.TableFor(enemyId);
        TierSpec s = Rules().Tier(tier);
        double sum = 0;
        for (int g = t.GoldMin; g <= t.GoldMax; g++) sum += s.ScaleGold(g);
        return sum / (t.GoldMax - t.GoldMin + 1);
    }

    public double[] ExpectedShop(int tier) =>
        Shares(GD.Load<ShopRulesDef>("res://data/progression/shop_rules.tres").ToSpec().RarityWeights, Rules().Tier(tier).LootRarityWeights);

    private static double[] Shares(IReadOnlyDictionary<Rarity, float> table, IReadOnlyDictionary<Rarity, float> floor)
    {
        double Cdf(IReadOnlyDictionary<Rarity, float> w, Rarity r) =>
            w.Where(p => p.Key <= r).Sum(p => (double)p.Value) / w.Values.Sum(v => (double)v);
        var res = new double[4];
        double below = 0;
        foreach (Rarity r in Enum.GetValues<Rarity>())
        {
            double at = Cdf(table, r) * Cdf(floor, r);
            res[(int)r - 1] = at - below;
            below = at;
        }
        return res;
    }

    // ---------- Профиль и магазин ----------

    // Открывает ступени до tier на level_01 и выбирает её для следующего захода.
    public bool Unlock(Session s, int tier)
    {
        for (int t = s.Profile.Tiers.HighestUnlocked("level_01"); t < tier; t++)
            s.Profile.Tiers.MarkCleared("level_01", t);
        return s.TrySelectRun("level_01", tier);
    }

    public int HighestOverall(Session s) => s.Profile.Tiers.HighestOverall;
    public int Highest(Session s) => s.Profile.Tiers.HighestUnlocked("level_01");
    public int MaxTier(Session s) => s.Profile.Tiers.Rules.MaxTier;
    public int Experience(Session s) => s.Profile.HeroLevel.Experience;

    // Весь опыт с уровня 1: стоимости пройденных уровней плюс опыт внутри текущего.
    public int TotalExperience(Session s)
    {
        var h = s.Profile.HeroLevel;
        int total = h.Experience;
        for (int l = 1; l < h.Level; l++)
            total += h.Rules.CostToNext(l);
        return total;
    }

    public int ItemLevel(Pickup p) => p.Item?.Level ?? -1;
    public int Gold(Session s) => s.Profile.Wallet.Amount;
    public int BagCount(Session s) => s.Profile.Backpack.Count;
    public int[] BagLevels(Session s) => s.Profile.Backpack.Items.Select(i => i.Level).ToArray();
    public int[] ShopLevels(Session s) => s.Profile.Shop!.Stock.Select(i => i.Level).ToArray();
    public int[] ShopRarities(Session s) => s.Profile.Shop!.Stock.Select(i => (int)i.Rarity).ToArray();

    // n обновлений ассортимента профиля тем же путём, что лагерь: доли редкостей [C, U, R, E] и уровни (мин, макс).
    public double[] RestockShares(Session s, ItemDatabaseDef db, int n, int seed)
    {
        var rng = new Random(seed);
        var counts = new double[4];
        int total = 0, minLevel = int.MaxValue, maxLevel = 0;
        var source = new ShopStockSource(db.BaseSpecs(), db.AffixesFor);
        for (int i = 0; i < n; i++)
        {
            s.Profile.RestockShop(source, rng);
            foreach (ItemInstance item in s.Profile.Shop!.Stock)
            {
                counts[(int)item.Rarity - 1]++;
                total++;
                minLevel = Math.Min(minLevel, item.Level);
                maxLevel = Math.Max(maxLevel, item.Level);
            }
        }
        return [counts[0] / total, counts[1] / total, counts[2] / total, counts[3] / total, minLevel, maxLevel, total];
    }

    // Ступень 1: обновление профиля (с полом) и Shop.Restock без пола дают тот же ассортимент при одном зерне.
    public bool Tier1SameAsWithoutFloor(Session s, ItemDatabaseDef db, int seed)
    {
        var source = new ShopStockSource(db.BaseSpecs(), db.AffixesFor);
        s.Profile.RestockShop(source, new Random(seed));
        string a = string.Join(";", s.Profile.Shop!.Stock.Select(Print));
        var plain = new Shop(s.Profile.Shop.Rules, s.Profile.Shop.Prices);
        // Шаг 13: магазин профиля выбирает базы «чаще своё» по классу героя, а перегрузка без пола класса не знает.
        // Поэтому «без пола» — пол «только обычный» (Core: он не поднимает редкость и не тратит чисел генератора)
        // с тем же классом и шансом: так сравнивается именно пол ступени 1 из данных.
        var noFloor = new Dictionary<Rarity, float> { [Rarity.Common] = 1f };
        plain.Restock(1, noFloor, source, new Random(seed), s.Profile.Class, s.Profile.Rules.OwnClassItemChance);
        string b = string.Join(";", plain.Stock.Select(Print));
        return a == b;
    }

    private static string Print(ItemInstance i) =>
        $"{i.Base.Id}/{i.Level}/{i.Rarity}/{string.Join(",", i.Affixes.Select(x => $"{x.AffixId}={x.Value:R}"))}";

    public int LastDropGold(LootController loot) => loot.LastDrop?.Gold ?? -1;
    public int[] RunItemLevels(LootController loot) => loot.RunItems.Select(i => i.Level).ToArray();
}
