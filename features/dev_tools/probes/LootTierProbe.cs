using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проба сценария <c>checks/items/loot_tier_switch.gd</c> (шаг 14): <see cref="LootController.SetLootTier"/> принимает
/// <see cref="TierSpec"/>, а этот класс C# из GDScript не виден. Проба собирает запись ступени из данных
/// (<c>difficulty_rules.tres</c>) или из чисел и зовёт метод; заодно читает то, чего GDScript не видит: последний бросок
/// (<see cref="LootDrop"/>) и уровень предмета на арене. Сценарий создаёт её сам через <c>load(...).new()</c>.
/// </summary>
public partial class LootTierProbe : RefCounted
{
    private static DifficultyRules Rules() =>
        GD.Load<DifficultyRulesDef>("res://data/difficulty/difficulty_rules.tres").ToSpec();

    /// <summary>Setup добычи с параметрами ступени <paramref name="tierIndex"/> из данных (перегрузка видна только из C#).</summary>
    public void SetupTier(LootController loot, Node3D hero, HealthComponent health, StatsComponent stats, Node3D pickupsRoot,
        ItemDatabaseDef db, LootTableMapDef map, int tierIndex, long seed, int freeSlots)
    {
        loot.Setup(hero, health, stats, pickupsRoot, db, map, tierIndex, Rules().Tier(tierIndex), (ulong)seed, freeSlots);
    }

    /// <summary><see cref="LootController.SetLootTier"/> со ступенью <paramref name="tierIndex"/> из данных.</summary>
    public void SetTierFromRules(LootController loot, int itemLevel, int tierIndex) =>
        loot.SetLootTier(itemLevel, Rules().Tier(tierIndex));

    /// <summary>
    /// <see cref="LootController.SetLootTier"/> со ступенью из чисел: веса пола редкости (обычный, необычный, редкий,
    /// эпический) и множитель золота. Множители врагов и опыта — 1: добыча их не читает.
    /// </summary>
    public void SetCustomTier(LootController loot, int itemLevel, float common, float uncommon, float rare, float epic,
        float goldMultiplier)
    {
        var weights = new Dictionary<Rarity, float>
        {
            [Rarity.Common] = common,
            [Rarity.Uncommon] = uncommon,
            [Rarity.Rare] = rare,
            [Rarity.Epic] = epic,
        };
        loot.SetLootTier(itemLevel, new TierSpec(1f, 1f, weights, 1f, goldMultiplier));
    }

    /// <summary><see cref="LootController.SetLootTier"/> с <c>null</c>: проверка отказа.</summary>
    public void SetNullTier(LootController loot, int itemLevel) => loot.SetLootTier(itemLevel, null!);

    /// <summary>Веса пола редкости ступени <paramref name="tierIndex"/> из данных: [обычный, необычный, редкий, эпический].</summary>
    public float[] RulesWeights(int tierIndex)
    {
        IReadOnlyDictionary<Rarity, float> w = Rules().Tier(tierIndex).LootRarityWeights;
        return new[] { w[Rarity.Common], w[Rarity.Uncommon], w[Rarity.Rare], w[Rarity.Epic] };
    }

    /// <summary>Множитель золота ступени <paramref name="tierIndex"/> из данных.</summary>
    public float RulesGoldMultiplier(int tierIndex) => Rules().Tier(tierIndex).GoldMultiplier;

    /// <summary>
    /// <paramref name="count"/> смертей врага в точке <paramref name="position"/> подряд, без очистки арены: добыча
    /// появится в конце кадра. Итог — по два числа на смерть: золото броска (уже с множителем) и редкость предмета
    /// (число <see cref="Rarity"/>, 0 — без предмета).
    /// </summary>
    public int[] Drops(LootController loot, string enemyId, Vector3 position, int count)
    {
        var r = new int[count * 2];
        for (int i = 0; i < count; i++)
        {
            loot.DropFor(enemyId, position);
            LootDrop d = loot.LastDrop!;
            r[2 * i] = d.Gold;
            r[2 * i + 1] = d.ItemRarity is { } rarity ? (int)rarity : 0;
        }
        return r;
    }

    /// <summary>Уровень предмета на арене; 0 — не предмет.</summary>
    public int ItemLevel(Pickup pickup) => pickup.Item?.Level ?? 0;
}
