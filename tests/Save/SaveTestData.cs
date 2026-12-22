using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Core.Tests.Items;

namespace Game.Core.Tests.Save;

/// <summary>Правила, справочник и проверки для тестов сохранения. Числа свои и простые, баланс тут ни при чём.</summary>
internal static class SaveTestData
{
    // Стоимость уровней: 1→2 — 100, 2→3 — 150, 3→4 — 200, 4→5 — 250, 5→6 — 300. Три очка за уровень.
    public static readonly LevelRules Levels = new(baseCost: 100, costPerLevel: 50, pointsPerLevel: 3,
        new Dictionary<StatId, float> { [StatId.Endurance] = 2f, [StatId.Strength] = 1f });

    public static readonly StatRules Stats = new(new Dictionary<StatId, DerivedStatRule>
    {
        [StatId.MaxHealth] = new(100f, StatId.Endurance, 10f),
        [StatId.MeleePower] = new(0f, StatId.Strength, 0.02f),
        [StatId.AttackSpeed] = new(1f, StatId.Agility, 0.01f),
        [StatId.CritChance] = new(0.05f),
    });

    // Три ступени.
    public static readonly DifficultyRules Difficulty = new(Enumerable.Range(1, 3)
        .Select(i => new TierSpec(i, i, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })));

    // Магазин на три товара: тест лишнего товара в сохранении упирается в этот размер.
    public static readonly ShopRules Shop = new(3, new Dictionary<Rarity, float> { [Rarity.Common] = 1f, [Rarity.Rare] = 1f });

    public static readonly PriceRules Prices = new(100, 0.25f, new Dictionary<Rarity, float>
    {
        [Rarity.Common] = 1f,
        [Rarity.Uncommon] = 2f,
        [Rarity.Rare] = 4f,
        [Rarity.Epic] = 8f,
    }, 0.25f);

    public static readonly ProfileRules Rules = new(Stats, Levels, Difficulty, backpackCapacity: 6, Shop, Prices);

    /// <summary>Те же правила без магазина: так собирают профиль проверки, которым магазин не нужен.</summary>
    public static readonly ProfileRules RulesWithoutShop = new(Stats, Levels, Difficulty, backpackCapacity: 6);

    /// <summary>Источник ассортимента: все базы справочника, у каждой общий набор бонусов.</summary>
    public static ShopStockSource StockSource() => new(
        [TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield,
         TestItems.Helmet, TestItems.Chest, TestItems.Boots, TestItems.Amulet],
        _ => AffixPool);

    public static readonly AffixSpec Strength = new("strength", StatId.Strength, ModifierKind.Flat, 1f, 5f);
    public static readonly AffixSpec Agility = new("agility", StatId.Agility, ModifierKind.Flat, 1f, 5f);
    public static readonly AffixSpec Health = new("max_health_pct", StatId.MaxHealth, ModifierKind.Percent, 0.05f, 0.15f);
    public static readonly AffixSpec Crit = new("crit", StatId.CritChance, ModifierKind.Flat, 0.01f, 0.05f);
    public static readonly AffixSpec Armor = new("armor", StatId.Armor, ModifierKind.Flat, 1f, 3f);

    /// <summary>Набор бонусов для всех слотов сразу: генератору всё равно, тестам так проще.</summary>
    public static readonly AffixSpec[] AffixPool = [Strength, Agility, Health, Crit, Armor];

    public static readonly ItemCatalog Catalog = new(
        [TestItems.Sword, TestItems.Bow, TestItems.Staff, TestItems.Shield,
         TestItems.Helmet, TestItems.Chest, TestItems.Boots, TestItems.Amulet],
        AffixPool);

    /// <summary>Случайный предмет из общего набора бонусов.</summary>
    public static ItemInstance Generate(ItemBaseSpec itemBase, int level, Rarity rarity, Random rng) =>
        ItemGenerator.Generate(itemBase, level, rarity, AffixPool, rng);

    /// <summary>Профиль → данные → JSON → данные → профиль. Оба шага чтения должны пройти.</summary>
    public static SaveResult<HeroProfile> RoundTrip(HeroProfile profile, out string json)
    {
        json = SaveSerializer.ToJson(SaveMapper.Capture(profile));
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(json);
        Assert.True(read.IsSuccess, read.ErrorMessage);
        return SaveMapper.Restore(read.Value, Rules, Catalog);
    }

    /// <summary>Тот же предмет по содержанию: база, уровень, редкость, бонусы в том же порядке.</summary>
    public static void AssertSameItem(ItemInstance? expected, ItemInstance? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Same(expected.Base, actual.Base);
        Assert.Equal(expected.Level, actual.Level);
        Assert.Equal(expected.Rarity, actual.Rarity);
        // AffixRoll — record: Equal сравнивает Id, характеристику, вид и значение (float точно).
        Assert.Equal(expected.Affixes, actual.Affixes);
    }

    /// <summary>Минимальное верное сохранение: новый герой без предметов. Тесты правят его под свой случай.</summary>
    public static SaveData Minimal() => new()
    {
        Version = SaveData.CurrentVersion,
        Hero = new HeroSave { Level = 1, Experience = 0, UnspentPoints = 0 },
        Gold = 0,
    };

    public static ItemSave ItemSave(string baseId, int rarity = (int)Rarity.Common, int level = 1, params (string Id, float Value)[] affixes) => new()
    {
        BaseId = baseId,
        Level = level,
        Rarity = rarity,
        Affixes = affixes.Select(a => new AffixSave { AffixId = a.Id, Value = a.Value }).ToList(),
    };

    /// <summary>Восстанавливает и проверяет, что загрузка прошла.</summary>
    public static (HeroProfile Profile, IReadOnlyList<SaveWarning> Warnings) RestoreOk(SaveData data)
    {
        SaveResult<HeroProfile> result = SaveMapper.Restore(data, Rules, Catalog);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        return (result.Value, result.Warnings);
    }

    /// <summary>Виды предупреждений по порядку: так тесты сравнивают их без текста.</summary>
    public static SaveWarningKind[] Kinds(IReadOnlyList<SaveWarning> warnings) => warnings.Select(w => w.Kind).ToArray();
}
