using System.Text.Json;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;

namespace Game.Core.Tests.Balance;

/// <summary>
/// Враг уровня: Id, таблица добычи и числа для справки (здоровье на ступени 1, урон удара, замах и перезарядка удара).
/// </summary>
internal sealed record BalanceEnemy(string Id, string LootTable, bool IsBoss, float MaxHealth, float Armor, float AttackDamage,
    float AttackWindup, float AttackCooldown)
{
    /// <summary>
    /// Грубый урон в секунду по герою на ступени 1: удар раз в «замах + перезарядка». Рывки, площадные удары и призыв
    /// не учтены: это мера давления врага для сравнения комнат, а не точный урон.
    /// </summary>
    public float Pressure => AttackDamage / MathF.Max(0.1f, AttackWindup + AttackCooldown);
}

/// <summary>Таблица добычи: запись Core и опыт за убийство (опыт в запись Core не входит).</summary>
internal sealed record BalanceLootTable(string Id, int Experience, LootTableSpec Spec);

/// <summary>
/// Числа баланса из снимка <c>tests/Balance/balance_data.json</c>, собранные обратно в записи Core.
/// Снимок пишет проба <c>features/dev_tools/probes/BalanceDataProbe.cs</c> из настоящих <c>.tres</c> через <c>ToSpec()</c>
/// (запуск — <c>checks/balance/export_balance_data.gd</c>); здесь те же записи строятся теми же конструкторами,
/// поэтому их проверки срабатывают и в расчёте.
/// </summary>
internal sealed class BalanceData
{
    public const int SupportedVersion = 4;

    private BalanceData()
    {
    }

    public required ProfileRules Profile { get; init; }

    public required CombatRules Combat { get; init; }

    public required IReadOnlyList<ItemBaseSpec> Bases { get; init; }

    public required IReadOnlyDictionary<string, AffixSpec> Affixes { get; init; }

    /// <summary>Набор бонусов каждой базы (по Id базы), как ItemDatabaseDef.AffixesFor.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<AffixSpec>> Pools { get; init; }

    public required IReadOnlyList<NamedItemSpec> Named { get; init; }

    public required IReadOnlyDictionary<string, BalanceLootTable> LootTables { get; init; }

    public required IReadOnlyDictionary<string, BalanceEnemy> Enemies { get; init; }

    /// <summary>Волны уровня: для каждой — враги и их число.</summary>
    public required IReadOnlyList<IReadOnlyList<(string EnemyId, int Count)>> Waves { get; init; }

    public required float IntermissionHealFraction { get; init; }

    public required float HealthPotionFraction { get; init; }

    public required ItemCatalog Catalog { get; init; }

    /// <summary>Числа бесконечного режима (раздел <c>endless</c> снимка, версия 4, шаг 14).</summary>
    public required EndlessRulesSpec EndlessSpec { get; init; }

    /// <summary>Правила бесконечного режима Core на ступенях профиля: тот же объект, что строит заход.</summary>
    public EndlessRules Endless => new(EndlessSpec, Profile.Difficulty);

    /// <summary>Доля максимума здоровья, восстановленная после зачищенной комнаты (уровень бесконечного режима).</summary>
    public required float EndlessIntermissionHealFraction { get; init; }

    public ShopStockSource ShopSource => new(Bases, b => Pools[b.Id]);

    public BalanceLootTable TableFor(string enemyId) => LootTables[Enemies[enemyId].LootTable];

    /// <summary>Путь снимка рядом со сборкой тестов (файл копируется при сборке, см. Game.Core.Tests.csproj).</summary>
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Balance", "balance_data.json");

    public static BalanceData Load() => Load(DefaultPath);

    public static BalanceData Load(string path)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = doc.RootElement;
        int version = root.GetProperty("version").GetInt32();
        if (version != SupportedVersion)
            throw new InvalidDataException($"Снимок версии {version}, расчёт понимает {SupportedVersion}.");

        var derived = new Dictionary<StatId, DerivedStatRule>();
        foreach (JsonElement e in root.GetProperty("heroStats").EnumerateArray())
        {
            StatId? primary = e.GetProperty("primary").ValueKind == JsonValueKind.Null ? null : E<StatId>(e, "primary");
            derived[E<StatId>(e, "stat")] = new DerivedStatRule(F(e, "base"), primary, F(e, "perPoint"));
        }

        JsonElement lv = root.GetProperty("levels");
        var starting = new Dictionary<StatId, float>();
        foreach (JsonProperty p in lv.GetProperty("startingPrimaries").EnumerateObject())
            starting[Enum.Parse<StatId>(p.Name)] = p.Value.GetSingle();
        var levels = new LevelRules(I(lv, "baseCost"), I(lv, "costPerLevel"), I(lv, "pointsPerLevel"), starting);

        var tiers = new List<TierSpec>();
        foreach (JsonElement t in root.GetProperty("tiers").EnumerateArray())
        {
            tiers.Add(new TierSpec(F(t, "enemyHealthMultiplier"), F(t, "enemyDamageMultiplier"), Rarities(t.GetProperty("rarityFloor")),
                F(t, "experienceMultiplier"), F(t, "goldMultiplier")));
        }

        JsonElement shop = root.GetProperty("shop");
        JsonElement pr = root.GetProperty("prices");
        var prices = new PriceRules(I(pr, "basePrice"), F(pr, "levelGrowth"), Rarities(pr.GetProperty("rarityMultipliers")), F(pr, "sellFraction"));

        // Классы героя (шаг 13): у каждого класса свой стартовый набор (версия 2 снимка) и своя стартовая база
        // основных (версия 3; null — база из levels.startingPrimaries).
        var classes = root.GetProperty("classes").EnumerateArray()
            .Select(c => new HeroClassSpec(E<HeroClass>(c, "class"), c.GetProperty("hasShieldSlot").GetBoolean(),
                c.GetProperty("startingItems").EnumerateArray()
                    .Select(s => new StartingItem(E<EquipSlot>(s, "slot"), S(s, "baseId"), E<Rarity>(s, "rarity"), I(s, "level")))
                    .ToList(),
                c.GetProperty("basePrimaries") is { ValueKind: JsonValueKind.Object } bases
                    ? bases.EnumerateObject().ToDictionary(p => Enum.Parse<StatId>(p.Name), p => p.Value.GetSingle())
                    : null))
            .ToList();

        var profile = new ProfileRules(new StatRules(derived), levels, new DifficultyRules(tiers), I(root, "backpackCapacity"),
            classes, E<HeroClass>(root, "defaultClass"), F(root, "ownClassItemChance"),
            new ShopRules(I(shop, "stockSize"), Rarities(shop.GetProperty("rarityWeights"))), prices);

        JsonElement cb = root.GetProperty("combat");
        var combat = new CombatRules(F(cb, "armorConstant"), F(cb, "critMultiplier"));

        var affixes = new Dictionary<string, AffixSpec>();
        foreach (JsonElement a in root.GetProperty("affixes").EnumerateArray())
        {
            affixes[S(a, "id")] = new AffixSpec(S(a, "id"), E<StatId>(a, "stat"), E<ModifierKind>(a, "kind"), F(a, "min"), F(a, "max"));
        }

        var bases = new List<ItemBaseSpec>();
        var pools = new Dictionary<string, IReadOnlyList<AffixSpec>>();
        foreach (JsonElement b in root.GetProperty("bases").EnumerateArray())
        {
            WeaponType? weaponType = b.GetProperty("weaponType").ValueKind == JsonValueKind.Null ? null : E<WeaponType>(b, "weaponType");
            var spec = new ItemBaseSpec(S(b, "id"), E<ItemSlot>(b, "slot"), F(b, "levelGrowth"), weaponType, F(b, "damage"),
                F(b, "attackSpeed"), F(b, "range"), F(b, "armor"), F(b, "shieldDurability"), F(b, "blockAngle"),
                E<HeroClass>(b, "heroClass"));
            bases.Add(spec);
            pools[spec.Id] = b.GetProperty("affixPool").EnumerateArray().Select(x => affixes[x.GetString()!]).ToArray();
        }

        var named = new List<NamedItemSpec>();
        foreach (JsonElement n in root.GetProperty("named").EnumerateArray())
        {
            ItemBaseSpec itemBase = bases.Single(b => b.Id == S(n, "baseId"));
            var rolls = n.GetProperty("affixes").EnumerateArray()
                .Select(r => new AffixRoll(S(r, "affixId"), E<StatId>(r, "stat"), E<ModifierKind>(r, "kind"), F(r, "value")));
            named.Add(new NamedItemSpec(S(n, "id"), itemBase, E<Rarity>(n, "rarity"), rolls));
        }

        var tables = new Dictionary<string, BalanceLootTable>();
        foreach (JsonElement t in root.GetProperty("lootTables").EnumerateArray())
        {
            var buffs = new Dictionary<BuffKind, float>();
            foreach (JsonProperty p in t.GetProperty("buffWeights").EnumerateObject())
                buffs[Enum.Parse<BuffKind>(p.Name)] = p.Value.GetSingle();
            var spec = new LootTableSpec(I(t, "goldMin"), I(t, "goldMax"), F(t, "healthPotionChance"), F(t, "manaPotionChance"),
                F(t, "buffChance"), buffs, F(t, "itemChance"), Rarities(t.GetProperty("rarityWeights")), F(t, "namedChance"));
            tables[S(t, "id")] = new BalanceLootTable(S(t, "id"), I(t, "experience"), spec);
        }

        var enemies = new Dictionary<string, BalanceEnemy>();
        foreach (JsonElement e in root.GetProperty("enemies").EnumerateArray())
        {
            enemies[S(e, "id")] = new BalanceEnemy(S(e, "id"), S(e, "lootTable"), e.GetProperty("isBoss").GetBoolean(),
                F(e, "maxHealth"), F(e, "armor"), F(e, "attackDamage"), F(e, "attackWindup"), F(e, "attackCooldown"));
        }

        JsonElement level = root.GetProperty("level");
        var waves = level.GetProperty("waves").EnumerateArray()
            .Select(w => (IReadOnlyList<(string, int)>)w.GetProperty("enemies").EnumerateObject()
                .Select(p => (p.Name, p.Value.GetInt32())).ToList())
            .ToList();

        // Бесконечный режим (версия 4): те же конструкторы записей, что у EndlessRulesDef.ToSpec.
        JsonElement en = root.GetProperty("endless");
        var endlessEnemies = en.GetProperty("enemies").EnumerateArray()
            .Select(e => new EndlessEnemySpec(S(e, "id"), I(e, "cost"), I(e, "minDepth"), E<EndlessEnemyRole>(e, "role")))
            .ToList();
        var endless = new EndlessRulesSpec(endlessEnemies, I(en, "firstRoomBudget"), I(en, "budgetPerRoom"),
            I(en, "maxEnemiesPerRoom"), I(en, "bossPeriod"), I(en, "eliteFromDepth"), I(en, "roomsPerTier"),
            F(en, "healthGrowthPastLastTier"), F(en, "damageGrowthPastLastTier"), F(en, "groupDelay"), F(en, "spawnInterval"),
            en.GetProperty("exitCountWeights").EnumerateArray().Select(w => w.GetSingle()).ToList());

        return new BalanceData
        {
            Profile = profile,
            Combat = combat,
            Bases = bases,
            Affixes = affixes,
            Pools = pools,
            Named = named,
            LootTables = tables,
            Enemies = enemies,
            Waves = waves,
            IntermissionHealFraction = F(level, "intermissionHealFraction"),
            HealthPotionFraction = F(root.GetProperty("pickups"), "healthPotionFraction"),
            Catalog = new ItemCatalog(bases, affixes.Values, named),
            EndlessSpec = endless,
            EndlessIntermissionHealFraction = F(en, "intermissionHealFraction"),
        };
    }

    private static Dictionary<Rarity, float> Rarities(JsonElement o) =>
        o.EnumerateObject().ToDictionary(p => Enum.Parse<Rarity>(p.Name), p => p.Value.GetSingle());

    private static float F(JsonElement e, string name) => e.GetProperty(name).GetSingle();

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    private static string S(JsonElement e, string name) => e.GetProperty(name).GetString()!;

    private static T E<T>(JsonElement e, string name)
        where T : struct, Enum => Enum.Parse<T>(S(e, name));
}
