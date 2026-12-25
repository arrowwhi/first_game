using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Enemies;
using Game.Items;
using Game.Player;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Снимок чисел баланса для расчёта экономики без движка (шаг 11, проход по балансу): настоящие ресурсы игры
/// переводятся в записи Core через <c>ToSpec()</c>, числа из записей пишутся в JSON
/// <c>tests/Balance/balance_data.json</c>. Расчёт в <c>tests/Balance/</c> читает этот файл и собирает из него те же
/// записи Core, поэтому у данных один источник — <c>.tres</c>.
/// <para>
/// Шаг 14: в снимке и правила бесконечного режима (раздел <c>endless</c>, версия 4): уровень <c>endless.tres</c> и его
/// <see cref="EndlessRulesDef"/>, Id врагов — из сцен. Враги правил в разделе <c>enemies</c> есть: все они стоят
/// и в волнах уровня арены.
/// </para>
/// <para>
/// Общий код двух мест: пробы <see cref="BalanceDataProbe"/> (сценарий <c>checks/balance/export_balance_data.gd</c>:
/// запись и сверка) и админки данных (<see cref="DataAdminScreen"/>: после записи <c>.tres</c> она перезаписывает
/// снимок, чтобы сверка в <c>checks/run.sh</c> не падала). Ресурсы берутся функцией <c>load</c>: проба читает кеш
/// ресурсов (свежий процесс), админка — свою свежую копию данных с диска (<see cref="AdminGraph"/>), потому что
/// записи Core в кешированных списках (<see cref="ItemDatabaseDef"/>) построены до правки.
/// </para>
/// В игру не входит: зовут его только проба и админка, обе доступны лишь при запуске из проекта.
/// </summary>
public sealed class BalanceSnapshot
{
    // Корневые ресурсы: из них по ссылкам доходим до всего остального (правила профиля → характеристики, уровни,
    // ступени, магазин, цены; база предметов → базы, бонусы, именные; карта добычи → таблицы; уровень → волны → враги).
    public const string ProfileRulesPath = "res://data/progression/profile_rules.tres";
    public const string ItemDatabasePath = "res://data/items/item_database.tres";
    public const string LootMapPath = "res://data/loot/loot_map.tres";
    public const string LevelPath = "res://data/levels/level_01/level_01.tres";
    // Уровень бесконечного режима (шаг 14): его правила (EndlessRulesDef) и восстановление между комнатами.
    // В список sources не входит, чтобы прежние поля снимка не менялись: путь записан в разделе endless.
    public const string EndlessLevelPath = "res://data/levels/endless/endless.tres";
    private const string CombatRulesPath = "res://data/stats/combat_rules.tres";
    private const string HeroPath = "res://data/heroes/hero.tres";
    private const string HeroShieldPath = "res://data/shields/hero_shield.tres";
    private const string PickupRulesPath = "res://data/loot/pickup_rules.tres";

    /// <summary>Путь снимка в репозитории. Папка tests/ скрыта от Godot файлом .gdignore, путь — обычный файловый.</summary>
    public const string SnapshotPath = "res://tests/Balance/balance_data.json";

    /// <summary>Версия формата снимка: меняется вместе с полями, расчёт сверяет её при чтении.</summary>
    public const int FormatVersion = 4;

    /// <summary>Команда, которая перезаписывает снимок из командной строки (для напоминаний).</summary>
    public const string RewriteCommand =
        "HOME=$(mktemp -d) godot-mono --headless --path . -s res://checks/balance/export_balance_data.gd";

    private readonly Func<string, Resource?> _load;

    /// <param name="load">
    /// Чем грузить ресурс по пути <c>res://</c>; <c>null</c> — обычный <see cref="GD.Load{T}(string)"/> через кеш.
    /// </param>
    public BalanceSnapshot(Func<string, Resource?>? load = null)
    {
        _load = load ?? (path => GD.Load<Resource>(path));
    }

    /// <summary>
    /// Пишет снимок в <see cref="SnapshotPath"/>. <c>null</c> — записан; иначе текст ошибки (данные не собрались
    /// или файл не записался). Ошибку в журнал движка не пишет: решает вызывающий.
    /// </summary>
    public string? Write()
    {
        string json;
        try
        {
            json = BuildJson();
        }
        // Неверные данные приходят исключениями из конструкторов записей Core.
        catch (Exception e)
        {
            return $"данные не собрались: {e.GetType().Name}: {e.Message}";
        }

        string path = ProjectSettings.GlobalizePath(SnapshotPath);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return $"файл {path} не записан: {e.Message}";
        }

        return null;
    }

    /// <summary>Собирает JSON снимка. Порядок полей и элементов постоянный: снимок сравнивается как текст.</summary>
    public string BuildJson()
    {
        var profileDef = Load<ProfileRulesDef>(ProfileRulesPath);
        var database = Load<ItemDatabaseDef>(ItemDatabasePath);
        var lootMap = Load<LootTableMapDef>(LootMapPath);
        var level = Load<LevelDef>(LevelPath);
        var combatDef = Load<CombatRulesDef>(CombatRulesPath);
        var heroDef = Load<HeroDef>(HeroPath);
        var shieldDef = Load<ShieldDef>(HeroShieldPath);
        var pickupRules = Load<PickupRulesDef>(PickupRulesPath);
        var endlessLevel = Load<LevelDef>(EndlessLevelPath);

        ProfileRules profile = profileDef.ToSpec();
        CombatRules combat = combatDef.ToSpec();

        var root = new JsonObject
        {
            ["version"] = FormatVersion,
            ["sources"] = new JsonArray(ProfileRulesPath, ItemDatabasePath, LootMapPath, LevelPath, CombatRulesPath,
                HeroPath, HeroShieldPath, PickupRulesPath),
            ["heroStats"] = StatRulesJson(profile.Stats),
            ["combat"] = new JsonObject
            {
                ["armorConstant"] = combat.ArmorConstant,
                ["critMultiplier"] = combat.CritMultiplier,
            },
            ["levels"] = LevelsJson(profile.Levels),
            ["tiers"] = TiersJson(profile.Difficulty),
            ["shop"] = new JsonObject
            {
                ["stockSize"] = profile.Shop!.StockSize,
                ["rarityWeights"] = RarityJson(profile.Shop.RarityWeights),
            },
            ["prices"] = PricesJson(profile.Prices!),
            ["backpackCapacity"] = profile.BackpackCapacity,
            // Классы героя (шаг 13): стартовый набор у каждого класса свой (версия 2 снимка)
            // и своя стартовая база основных basePrimaries (версия 3; null — база из levels.startingPrimaries).
            // Класс записан Id ресурса (версия 4); пустая строка у базы — без класса.
            ["defaultClass"] = profile.DefaultClass,
            ["ownClassItemChance"] = profile.OwnClassItemChance,
            ["classes"] = new JsonArray(profile.Classes.Select(c => (JsonNode)new JsonObject
            {
                ["class"] = c.Class,
                ["hasShieldSlot"] = c.HasShieldSlot,
                ["basePrimaries"] = c.BasePrimaries is null ? null : PrimariesJson(c.BasePrimaries),
                ["startingItems"] = new JsonArray(c.StartingItems.Select(s => (JsonNode)new JsonObject
                {
                    ["slot"] = s.Slot.ToString(),
                    ["baseId"] = s.BaseId,
                    ["rarity"] = s.Rarity.ToString(),
                    ["level"] = s.Level,
                }).ToArray()),
            }).ToArray()),
            ["heroShield"] = new JsonObject
            {
                ["blockAngle"] = shieldDef.BlockAngle,
                ["regenDelay"] = shieldDef.RegenDelay,
                ["regenPerSecond"] = shieldDef.RegenPerSecond,
                ["breakDuration"] = shieldDef.BreakDuration,
                ["moveSpeedFactor"] = shieldDef.MoveSpeedFactor,
            },
            ["heroReviveInvulnerability"] = heroDef.ReviveInvulnerability,
            ["pickups"] = new JsonObject
            {
                ["healthPotionFraction"] = pickupRules.HealthPotionFraction,
                ["manaPotionFraction"] = pickupRules.ManaPotionFraction,
            },
            ["affixes"] = AffixesJson(database),
            ["bases"] = BasesJson(database),
            ["named"] = NamedJson(database),
            ["lootTables"] = LootTablesJson(lootMap),
            ["enemies"] = EnemiesJson(level, lootMap),
            ["level"] = LevelJson(level),
            // Правила бесконечного режима (версия 4 снимка, шаг 14): враги с ценой, глубиной и ролью, бюджет,
            // потолок врагов, период босса, элита, длина ступени, рост за последней ступенью, расписание групп.
            ["endless"] = EndlessJson(endlessLevel, profile.Difficulty),
        };

        var options = new JsonSerializerOptions { WriteIndented = true };
        return root.ToJsonString(options).Replace("\r\n", "\n") + "\n";
    }

    private T Load<T>(string path)
        where T : Resource =>
        _load(path) as T ?? throw new InvalidOperationException($"ресурс {path} не загрузился как {typeof(T).Name}");

    private static JsonObject RarityJson(IReadOnlyDictionary<Rarity, float> weights)
    {
        var o = new JsonObject();
        foreach (Rarity r in Enum.GetValues<Rarity>())
            o[r.ToString()] = weights.GetValueOrDefault(r);
        return o;
    }

    private static JsonArray StatRulesJson(StatRules rules)
    {
        var a = new JsonArray();
        foreach (StatId id in Enum.GetValues<StatId>().Where(s => s.IsDerived()))
        {
            DerivedStatRule rule = rules.For(id);
            a.Add(new JsonObject
            {
                ["stat"] = id.ToString(),
                ["base"] = rule.Base,
                ["primary"] = rule.Primary?.ToString(),
                ["perPoint"] = rule.PerPoint,
            });
        }

        return a;
    }

    // Все четыре основные по порядку перечисления: не указанная — 0, как у HeroClassSpec.StartingPrimary.
    private static JsonObject PrimariesJson(IReadOnlyDictionary<StatId, float> primaries)
    {
        var o = new JsonObject();
        foreach (StatId id in Enum.GetValues<StatId>().Where(s => s.IsPrimary()))
            o[id.ToString()] = primaries.GetValueOrDefault(id);
        return o;
    }

    private static JsonObject LevelsJson(LevelRules levels)
    {
        var starting = new JsonObject();
        foreach (StatId id in Enum.GetValues<StatId>().Where(s => s.IsPrimary()))
            starting[id.ToString()] = levels.StartingPrimary(id);
        return new JsonObject
        {
            ["baseCost"] = levels.BaseCost,
            ["costPerLevel"] = levels.CostPerLevel,
            ["pointsPerLevel"] = levels.PointsPerLevel,
            ["startingPrimaries"] = starting,
        };
    }

    private static JsonArray TiersJson(DifficultyRules rules)
    {
        var a = new JsonArray();
        for (int t = 1; t <= rules.MaxTier; t++)
        {
            TierSpec tier = rules.Tier(t);
            a.Add(new JsonObject
            {
                ["tier"] = t,
                ["itemLevel"] = rules.ItemLevelForTier(t),
                ["enemyHealthMultiplier"] = tier.EnemyHealthMultiplier,
                ["enemyDamageMultiplier"] = tier.EnemyDamageMultiplier,
                ["experienceMultiplier"] = tier.ExperienceMultiplier,
                ["goldMultiplier"] = tier.GoldMultiplier,
                ["rarityFloor"] = RarityJson(tier.LootRarityWeights),
            });
        }

        return a;
    }

    private static JsonObject PricesJson(PriceRules prices)
    {
        var multipliers = new JsonObject();
        foreach (Rarity r in Enum.GetValues<Rarity>())
            multipliers[r.ToString()] = prices.RarityMultiplier(r);
        return new JsonObject
        {
            ["basePrice"] = prices.BasePrice,
            ["levelGrowth"] = prices.LevelGrowth,
            ["sellFraction"] = prices.SellFraction,
            ["rarityMultipliers"] = multipliers,
        };
    }

    // Все бонусы из наборов слотов и у именных, каждый один раз, по Id.
    private static JsonArray AffixesJson(ItemDatabaseDef database)
    {
        var byId = new SortedDictionary<string, AffixSpec>(StringComparer.Ordinal);
        foreach (ItemBaseSpec b in database.BaseSpecs())
        {
            foreach (AffixSpec spec in database.AffixesFor(b))
                byId[spec.Id] = spec;
        }

        var a = new JsonArray();
        foreach (AffixSpec spec in byId.Values)
        {
            a.Add(new JsonObject
            {
                ["id"] = spec.Id,
                ["stat"] = spec.Stat.ToString(),
                ["kind"] = spec.Kind.ToString(),
                ["min"] = spec.Min,
                ["max"] = spec.Max,
            });
        }

        return a;
    }

    private static JsonArray BasesJson(ItemDatabaseDef database)
    {
        var a = new JsonArray();
        foreach (ItemBaseSpec b in database.BaseSpecs())
        {
            a.Add(new JsonObject
            {
                ["id"] = b.Id,
                ["slot"] = b.Slot.ToString(),
                ["levelGrowth"] = b.LevelGrowth,
                ["weaponType"] = b.WeaponType?.ToString(),
                ["damage"] = b.Damage,
                ["attackSpeed"] = b.AttackSpeed,
                ["range"] = b.Range,
                ["armor"] = b.Armor,
                ["shieldDurability"] = b.ShieldDurability,
                ["blockAngle"] = b.BlockAngle,
                ["heroClass"] = b.HeroClass,
                ["affixPool"] = new JsonArray(database.AffixesFor(b).Select(s => (JsonNode)s.Id).ToArray()),
            });
        }

        return a;
    }

    private static JsonArray NamedJson(ItemDatabaseDef database)
    {
        var a = new JsonArray();
        foreach (NamedItemSpec n in database.NamedSpecs())
        {
            a.Add(new JsonObject
            {
                ["id"] = n.Id,
                ["baseId"] = n.Base.Id,
                ["rarity"] = n.Rarity.ToString(),
                ["affixes"] = new JsonArray(n.Affixes.Select(r => (JsonNode)new JsonObject
                {
                    ["affixId"] = r.AffixId,
                    ["stat"] = r.Stat.ToString(),
                    ["kind"] = r.Kind.ToString(),
                    ["value"] = r.Value,
                }).ToArray()),
            });
        }

        return a;
    }

    // Таблицы, на которые ссылается карта (по Id, каждая один раз), и таблица по умолчанию.
    private static JsonArray LootTablesJson(LootTableMapDef map)
    {
        var defs = new SortedDictionary<string, LootTableDef>(StringComparer.Ordinal);
        foreach (LootTableEntryDef? entry in map.Entries)
        {
            if (entry?.Table != null)
                defs[entry.Table.Id] = entry.Table;
        }

        if (map.DefaultTable != null)
            defs[map.DefaultTable.Id] = map.DefaultTable;

        var a = new JsonArray();
        foreach (LootTableDef def in defs.Values)
        {
            LootTableSpec spec = def.ToSpec();
            var buffs = new JsonObject();
            foreach (BuffKind k in Enum.GetValues<BuffKind>())
                buffs[k.ToString()] = spec.BuffWeights.GetValueOrDefault(k);
            a.Add(new JsonObject
            {
                ["id"] = def.Id,
                // Опыт за убийство лежит в таблице, но в запись Core не входит: его читает LootController.ExperienceFor.
                ["experience"] = def.Experience,
                ["goldMin"] = spec.GoldMin,
                ["goldMax"] = spec.GoldMax,
                ["healthPotionChance"] = spec.HealthPotionChance,
                ["manaPotionChance"] = spec.ManaPotionChance,
                ["buffChance"] = spec.BuffChance,
                ["buffWeights"] = buffs,
                ["itemChance"] = spec.ItemChance,
                ["rarityWeights"] = RarityJson(spec.ItemRarityWeights),
                ["namedChance"] = spec.NamedChance,
            });
        }

        return a;
    }

    // Враги, которые встречаются в волнах уровня, и призванные боссом. Id и числа — из EnemyDef сцены врага.
    private static JsonArray EnemiesJson(LevelDef level, LootTableMapDef map)
    {
        var defs = new SortedDictionary<string, EnemyDef>(StringComparer.Ordinal);
        foreach ((EnemyDef def, PackedScene _) in WaveEnemies(level))
            defs[def.Id] = def;

        var a = new JsonArray();
        foreach (EnemyDef def in defs.Values)
        {
            if (def.StatRules == null)
                throw new InvalidOperationException($"у врага {def.Id} не заданы StatRules");
            var stats = new StatBlock(def.StatRules.ToSpec());
            stats.Batch(() =>
            {
                stats.SetBase(StatId.Strength, def.Strength);
                stats.SetBase(StatId.Agility, def.Agility);
                stats.SetBase(StatId.Intelligence, def.Intelligence);
                stats.SetBase(StatId.Endurance, def.Endurance);
            });

            var o = new JsonObject
            {
                ["id"] = def.Id,
                ["lootTable"] = map.TableDefFor(def.Id).Id,
                ["isBoss"] = def.IsBoss,
                ["maxHealth"] = stats.Get(StatId.MaxHealth),
                ["armor"] = def.Armor,
                ["moveSpeed"] = def.MoveSpeed,
                ["attackRange"] = def.AttackRange,
                ["attackDamage"] = def.AttackDamage,
                ["attackWindup"] = def.AttackWindup,
                ["attackCooldown"] = def.AttackCooldown,
            };
            switch (def)
            {
                case EliteWarriorDef e:
                    o["dashDamage"] = e.DashDamage;
                    o["dashCooldown"] = e.DashCooldown;
                    break;
                case BossDef b:
                    o["dashDamage"] = b.DashDamage;
                    o["dashCooldown"] = b.DashCooldown;
                    o["areaDamage"] = b.AreaDamage;
                    o["summonCount"] = b.SummonCount;
                    o["summonCooldown"] = b.SummonCooldown;
                    break;
                case MageDef m:
                    o["areaRadius"] = m.AreaRadius;
                    break;
                case ArcherDef r:
                    o["shotPause"] = r.ShotPause;
                    break;
            }

            a.Add(o);
        }

        return a;
    }

    private static JsonObject LevelJson(LevelDef level)
    {
        var waves = new JsonArray();
        foreach (WaveDef? wave in level.Waves)
        {
            if (wave == null)
                throw new InvalidOperationException($"в уровне {level.Id} пустая волна");
            // Число врагов каждого вида в волне, в порядке первого появления вида в группах.
            var counts = new JsonObject();
            foreach (WaveGroupDef? group in wave.Groups)
            {
                string id = EnemyDefOf(group?.EnemyScene).Id;
                counts[id] = (counts[id]?.GetValue<int>() ?? 0) + group!.Count;
            }

            waves.Add(new JsonObject { ["id"] = wave.Id, ["enemies"] = counts });
        }

        return new JsonObject
        {
            ["id"] = level.Id,
            ["intermissionHealFraction"] = level.IntermissionHealFraction,
            ["maxAliveSummoned"] = level.MaxAliveSummoned,
            ["waves"] = waves,
        };
    }

    // Числа берутся из записи Core (ToSpec): Id врагов — из сцен, как у захода. Ошибки правил
    // (EndlessRulesDef.FindErrors) — исключение: неверный снимок расчёту не нужен.
    private static JsonObject EndlessJson(LevelDef level, DifficultyRules difficulty)
    {
        EndlessRulesDef rules = level.Endless
            ?? throw new InvalidOperationException($"у уровня {level.Id} не заданы правила бесконечного режима (Endless)");
        IReadOnlyList<string> errors = rules.FindErrors(difficulty);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        EndlessRulesSpec spec = rules.ToSpec();
        return new JsonObject
        {
            ["source"] = EndlessLevelPath,
            ["levelId"] = level.Id,
            ["rulesId"] = rules.Id,
            ["intermissionHealFraction"] = level.IntermissionHealFraction,
            ["enemies"] = new JsonArray(spec.Enemies.Select(e => (JsonNode)new JsonObject
            {
                ["id"] = e.EnemyId,
                ["cost"] = e.Cost,
                ["minDepth"] = e.MinDepth,
                ["role"] = e.Role.ToString(),
            }).ToArray()),
            ["firstRoomBudget"] = spec.FirstRoomBudget,
            ["budgetPerRoom"] = spec.BudgetPerRoom,
            ["maxEnemiesPerRoom"] = spec.MaxEnemiesPerRoom,
            ["bossPeriod"] = spec.BossPeriod,
            ["eliteFromDepth"] = spec.EliteFromDepth,
            ["roomsPerTier"] = spec.RoomsPerTier,
            ["healthGrowthPastLastTier"] = spec.HealthGrowthPastLastTier,
            ["damageGrowthPastLastTier"] = spec.DamageGrowthPastLastTier,
            ["groupDelay"] = spec.GroupDelay,
            ["spawnInterval"] = spec.SpawnInterval,
            ["exitCountWeights"] = new JsonArray(spec.ExitCountWeights.Select(w => (JsonNode)w).ToArray()),
        };
    }

    /// <summary>
    /// Враги, которые встречаются в волнах уровня, и призванные боссом, каждый со сценой, из которой он появляется;
    /// по порядку первого появления. Один вид врага может прийти из нескольких групп: он возвращается каждый раз.
    /// </summary>
    /// <exception cref="InvalidOperationException">В группе нет сцены или корень сцены не <see cref="Enemy"/>.</exception>
    public static IEnumerable<(EnemyDef Def, PackedScene Scene)> WaveEnemies(LevelDef level)
    {
        foreach (WaveDef? wave in level.Waves)
        {
            foreach (WaveGroupDef? group in wave?.Groups ?? new Godot.Collections.Array<WaveGroupDef>())
            {
                EnemyDef def = EnemyDefOf(group?.EnemyScene);
                yield return (def, group!.EnemyScene!);
                if (def is BossDef boss && boss.SummonScene != null)
                    yield return (EnemyDefOf(boss.SummonScene), boss.SummonScene);
            }
        }
    }

    /// <summary>
    /// <see cref="EnemyDef"/> сцены врага. Сцена создаётся вне дерева только ради него и сразу удаляется:
    /// <c>_Ready</c> не вызывается.
    /// </summary>
    /// <exception cref="InvalidOperationException">Сцены нет или корень не <see cref="Enemy"/> с <see cref="EnemyDef"/>.</exception>
    public static EnemyDef EnemyDefOf(PackedScene? scene)
    {
        if (scene == null)
            throw new InvalidOperationException("в группе волны не задана сцена врага");
        Node node = scene.Instantiate();
        try
        {
            return (node as Enemy)?.Def
                ?? throw new InvalidOperationException($"{scene.ResourcePath}: корень не Enemy или у него нет EnemyDef");
        }
        finally
        {
            node.Free();
        }
    }
}
