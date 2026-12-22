using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Core.Stats;
using Game.Enemies;
using Game.Shared;
using Godot;

namespace Game.Items;

/// <summary>
/// Проверочная сцена данных предметов: грузит базу предметов и таблицы добычи, проверяет, что из них строятся
/// записи Core, генератор проходит по всем базам, редкостям и уровням, предметы переживают круг сохранения,
/// а Id совпадают с именами файлов. Шаг 9: карта добычи по врагам, правила подбора и усиления из сцены добычи. Пишет сводку в журнал и выходит: 0 — всё прошло, 1 — есть провалы.
/// В игру не входит. Запуск: godot-mono --headless --path . res://features/items/item_data_check.tscn
/// </summary>
public partial class ItemDataCheck : Node
{
    [Export] private ItemDatabaseDef _database = null!;
    [Export] private LootTableDef _commonTable = null!;
    [Export] private LootTableDef _eliteTable = null!;
    [Export] private LootTableDef _bossTable = null!;

    /// <summary>Правила характеристик героя: нужны профилю для круга сохранения.</summary>
    [Export] private StatRulesDef _heroStatRules = null!;

    [Export] private int _seed = 12345;

    /// <summary>Карта «враг → таблица добычи».</summary>
    [Export] private LootTableMapDef _lootMap = null!;

    [Export] private PickupRulesDef _pickupRules = null!;

    /// <summary>
    /// Папка с ресурсами врагов. Проверка обходит её целиком: это проверка полноты карты добычи, а не набор данных
    /// (наборы задаются явными списками, CLAUDE.md, «Данные», правило 5).
    /// </summary>
    [Export(PropertyHint.Dir)] private string _enemiesDir = "res://data/enemies";

    /// <summary>
    /// Id врагов, которые сознательно получают таблицу по умолчанию и поэтому в карте не записаны.
    /// Враг, которого нет ни в карте, ни здесь, — предупреждение в сводке (не провал): новые враги приходят из своих
    /// веток раньше, чем их запишут в карту, а в игре они получают таблицу по умолчанию.
    /// </summary>
    [Export] private string[] _enemiesOnDefaultTable = [];

    /// <summary>Сцена добычи: из неё берётся список усилений, тот же, что в игре.</summary>
    [Export] private PackedScene _lootControllerScene = null!;

    /// <summary>Уровни предметов 1.._maxLevel: столько ступеней сложности ожидается в игре.</summary>
    [Export] private int _maxLevel = 10;

    /// <summary>Сколько раз бросать каждую таблицу добычи.</summary>
    [Export] private int _lootRolls = 5000;

    private int _failures;
    private int _warnings;

    public override void _Ready()
    {
        // Каждый шаг ловит свои исключения: провал одного не скрывает остальные.
        Step("Id и имена файлов", CheckIds);
        Step("Записи и генератор", CheckGenerator);
        Step("Круг сохранения", CheckSaveRoundTrip);
        Step("Таблицы добычи", CheckLoot);
        Step("Карта добычи, подбор и усиления", CheckLootMapAndBuffs);

        if (_warnings > 0)
            GD.Print($"предупреждений: {_warnings}");
        GD.Print(_failures == 0 ? "ItemDataCheck: OK" : $"ItemDataCheck: провалов {_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void Step(string name, Action check)
    {
        GD.Print($"--- {name}");
        try
        {
            check();
        }
        // Неверные данные приходят исключениями из конструкторов записей Core: это провал, а не падение сцены.
        catch (Exception e)
        {
            Fail($"{name}: {e.GetType().Name}: {e.Message}");
        }
    }

    private void Fail(string message)
    {
        _failures++;
        GD.PushError($"ItemDataCheck: {message}");
    }

    // Предупреждение: в сводку и в журнал движка, но провалом не считается.
    private void Warn(string message)
    {
        _warnings++;
        GD.Print($"предупреждение: {message}");
        GD.PushWarning($"ItemDataCheck: {message}");
    }

    private void Expect(bool condition, string message)
    {
        if (!condition)
            Fail(message);
    }

    private void CheckIds()
    {
        CheckIdsOf("база данных", [_database], d => d.Id);
        CheckIdsOf("базы", _database.Bases, d => d.Id);
        CheckIdsOf("бонусы", AllAffixDefs(), d => d.Id);
        CheckIdsOf("таблицы добычи", [_commonTable, _eliteTable, _bossTable], d => d.Id);
        CheckBaseDefLookup();
    }

    // Ветка экипировки найдёт по item.Base.Id оружие и щит предмета: каждая база должна находиться
    // и вести к своему ресурсу поведения.
    private void CheckBaseDefLookup()
    {
        foreach (ItemBaseSpec spec in _database.BaseSpecs())
        {
            if (!_database.TryGetBaseDef(spec.Id, out ItemBaseDef? def))
            {
                Fail($"база {spec.Id}: TryGetBaseDef её не нашёл.");
                continue;
            }

            Expect(def.Id == spec.Id, $"база {spec.Id}: TryGetBaseDef вернул {def.Id}.");
            if (spec.Slot == ItemSlot.Weapon)
                Expect(def.Weapon?.Type == spec.WeaponType, $"база {spec.Id}: у оружия нет WeaponDef нужного типа.");
            if (spec.Slot == ItemSlot.Shield)
                Expect(def.Shield != null, $"база {spec.Id}: у щита нет ShieldDef.");
        }

        Expect(!_database.TryGetBaseDef("no_such_base", out _), "TryGetBaseDef нашёл несуществующую базу.");
        GD.Print($"TryGetBaseDef: найдены все {_database.BaseSpecs().Count} баз");
    }

    // Id уникален внутри своего вида и равен имени файла без расширения.
    private void CheckIdsOf<T>(string kind, IEnumerable<T?> defs, Func<T, string> id)
        where T : Resource
    {
        var seen = new HashSet<string>();
        int count = 0;
        foreach (T? def in defs)
        {
            if (def == null)
            {
                Fail($"{kind}: пустой элемент.");
                continue;
            }

            count++;
            string fileName = def.ResourcePath.GetFile().GetBaseName();
            Expect(id(def) == fileName, $"{kind}: Id «{id(def)}» не равен имени файла {def.ResourcePath}.");
            Expect(seen.Add(id(def)), $"{kind}: Id «{id(def)}» повторяется.");
        }

        GD.Print($"{kind}: {count}, Id = имя файла");
    }

    // Все ресурсы бонусов из всех наборов, каждый один раз (сравнение по ссылке).
    private List<AffixDef?> AllAffixDefs()
    {
        Godot.Collections.Array<AffixDef>[] pools =
        [
            _database.MeleeWeaponAffixes, _database.RangedWeaponAffixes, _database.MagicWeaponAffixes,
            _database.ShieldAffixes, _database.HelmetAffixes, _database.ChestAffixes,
            _database.BootsAffixes, _database.AmuletAffixes,
        ];
        var seen = new HashSet<AffixDef>(ReferenceEqualityComparer.Instance);
        var result = new List<AffixDef?>();
        foreach (AffixDef? def in pools.SelectMany(p => p))
        {
            if (def == null)
                result.Add(null);
            else if (seen.Add(def))
                result.Add(def);
        }

        return result;
    }

    private void CheckGenerator()
    {
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();
        Expect(bases.Count > 0, "в базе данных нет ни одной базы.");

        foreach ((string name, IReadOnlyList<AffixSpec> pool) in _database.AllPools())
        {
            Expect(pool.Count > 0, $"набор {name} пуст.");
            Expect(pool.Select(a => a.Id).Distinct().Count() == pool.Count, $"в наборе {name} Id повторяется.");
            GD.Print($"набор {name}: {string.Join(", ", pool.Select(a => a.Id))}");
        }

        var rng = new Random(_seed);
        int generated = 0;
        foreach (ItemBaseSpec itemBase in bases)
        {
            IReadOnlyList<AffixSpec> pool = _database.AffixesFor(itemBase);
            foreach (Rarity rarity in Enum.GetValues<Rarity>())
            {
                for (int level = 1; level <= _maxLevel; level++)
                {
                    ItemInstance item = ItemGenerator.Generate(itemBase, level, rarity, pool, rng);
                    generated++;
                    int expected = Math.Min(rarity.AffixCount(), pool.Count);
                    Expect(item.Affixes.Count == expected,
                        $"{itemBase.Id} {rarity} ур. {level}: бонусов {item.Affixes.Count}, ожидалось {expected}.");
                    Expect(item.Modifiers().All(m => float.IsFinite(m.Value)), $"{itemBase.Id} {rarity} ур. {level}: не конечное значение.");
                }
            }

            // Пример для сводки: эпический предмет уровня 1 и уровня _maxLevel.
            GD.Print($"{Describe(ItemGenerator.Generate(itemBase, 1, Rarity.Epic, pool, rng))}");
            GD.Print($"{Describe(ItemGenerator.Generate(itemBase, _maxLevel, Rarity.Epic, pool, rng))}");
        }

        GD.Print($"сгенерировано {generated} предметов: {bases.Count} баз × {Enum.GetValues<Rarity>().Length} редкости × {_maxLevel} уровней");
    }

    private void CheckSaveRoundTrip()
    {
        ItemCatalog catalog = _database.BuildCatalog();
        var rng = new Random(_seed);
        var items = new List<ItemInstance>();
        foreach (ItemBaseSpec itemBase in _database.BaseSpecs())
        {
            foreach (Rarity rarity in Enum.GetValues<Rarity>())
            {
                for (int level = 1; level <= _maxLevel; level++)
                    items.Add(ItemGenerator.Generate(itemBase, level, rarity, _database.AffixesFor(itemBase), rng));
            }
        }

        // Уровни и ступени к предметам отношения не имеют: это подмостки, без которых профиль не собрать.
        // Рюкзак вмещает все предметы проверки.
        var rules = new ProfileRules(
            _heroStatRules.ToSpec(),
            new LevelRules(baseCost: 1, costPerLevel: 0, pointsPerLevel: 0),
            new DifficultyRules([new TierSpec(1f, 1f, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })]),
            backpackCapacity: items.Count);
        var profile = new HeroProfile(rules);
        foreach (ItemInstance item in items)
            Expect(profile.Backpack.TryAdd(item), $"предмет {item.Base.Id} не лёг в рюкзак.");

        string json = SaveSerializer.ToJson(SaveMapper.Capture(profile));
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(json);
        if (!read.IsSuccess)
        {
            Fail($"JSON не читается: {read.ErrorMessage}");
            return;
        }

        SaveResult<HeroProfile> restored = SaveMapper.Restore(read.Value, rules, catalog);
        if (!restored.IsSuccess)
        {
            Fail($"профиль не восстановлен: {restored.ErrorMessage}");
            return;
        }

        foreach (SaveWarning warning in restored.Warnings)
            Fail($"предупреждение загрузки {warning.Kind}: {warning.Message}");

        IReadOnlyList<ItemInstance> back = restored.Value.Backpack.Items;
        Expect(back.Count == items.Count, $"после загрузки предметов {back.Count}, было {items.Count}.");
        for (int i = 0; i < Math.Min(back.Count, items.Count); i++)
        {
            ItemInstance a = items[i];
            ItemInstance b = back[i];
            // ItemBaseSpec и AffixRoll — record: Equals сравнивает все поля, float точно.
            bool same = a.Base.Equals(b.Base) && a.Level == b.Level && a.Rarity == b.Rarity && a.Affixes.SequenceEqual(b.Affixes);
            Expect(same, $"предмет {i} ({a.Base.Id}) после загрузки другой: {Describe(a)} → {Describe(b)}.");
        }

        GD.Print($"сохранено и загружено {items.Count} предметов, JSON {json.Length} символов, предупреждений {restored.Warnings.Count}");
    }

    private void CheckLoot()
    {
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();
        var averageRarity = new Dictionary<LootTableDef, double>();
        var averageGold = new Dictionary<LootTableDef, double>();

        foreach (LootTableDef def in new[] { _commonTable, _eliteTable, _bossTable })
        {
            LootTableSpec table = def.ToSpec();
            var rng = new Random(_seed);
            var drops = new List<LootDrop>(_lootRolls);
            for (int i = 0; i < _lootRolls; i++)
            {
                LootDrop drop = LootRoller.Roll(table, rng);
                drops.Add(drop);
                if (drop.ItemRarity is not { } rarity)
                    continue;

                // Полная цепочка выпадения: база, затем предмет уровня ступени (здесь по кругу 1.._maxLevel).
                ItemBaseSpec itemBase = LootRoller.PickBase(bases, rng);
                ItemGenerator.Generate(itemBase, 1 + i % _maxLevel, rarity, _database.AffixesFor(itemBase), rng);
            }

            // Одно зерно — один результат: новый генератор с тем же зерном даёт тот же первый бросок.
            var again = new Random(_seed);
            Expect(LootRoller.Roll(table, again) == drops[0], $"{def.Id}: при том же зерне первый бросок другой.");

            Expect(drops.All(d => d.Gold >= table.GoldMin && d.Gold <= table.GoldMax), $"{def.Id}: золото вне диапазона.");
            if (table.ItemChance >= 1f)
                Expect(drops.All(d => d.HasItem), $"{def.Id}: шанс предмета 1, а предмет выпал не всегда.");

            List<LootDrop> withItem = drops.Where(d => d.HasItem).ToList();
            averageGold[def] = drops.Average(d => d.Gold);
            averageRarity[def] = withItem.Count == 0 ? 0 : withItem.Average(d => (int)d.ItemRarity!.Value);

            string rarities = string.Join(", ", Enum.GetValues<Rarity>()
                .Select(r => $"{r} {Percent(withItem.Count(d => d.ItemRarity == r), withItem.Count)}"));
            GD.Print($"{def.Id}: {_lootRolls} бросков; золото в среднем {averageGold[def]:0.##}; " +
                     $"зелье здоровья {Percent(drops.Count(d => d.HealthPotion), drops.Count)}, " +
                     $"маны {Percent(drops.Count(d => d.ManaPotion), drops.Count)}, " +
                     $"усиление {Percent(drops.Count(d => d.Buff is not null), drops.Count)}, " +
                     $"предмет {Percent(withItem.Count, drops.Count)} ({rarities})");
        }

        Expect(_eliteTable.ItemChance >= 1f, $"{_eliteTable.Id}: предмет должен быть гарантирован.");
        Expect(_bossTable.ItemChance >= 1f, $"{_bossTable.Id}: предмет должен быть гарантирован.");
        Expect(averageRarity[_commonTable] < averageRarity[_eliteTable] && averageRarity[_eliteTable] < averageRarity[_bossTable],
            "редкость предметов должна расти: обычный монстр < усиленный < босс.");
        Expect(averageGold[_commonTable] < averageGold[_eliteTable] && averageGold[_eliteTable] < averageGold[_bossTable],
            "золото должно расти: обычный монстр < усиленный < босс.");
    }

    private void CheckLootMapAndBuffs()
    {
        CheckIdsOf("карта добычи", [_lootMap], d => d.Id);
        CheckIdsOf("правила подбора", [_pickupRules], d => d.Id);

        foreach (string error in _lootMap.Validate())
            Fail($"карта добычи: {error}");
        foreach (LootTableEntryDef entry in _lootMap.Entries)
            GD.Print($"враг {entry.EnemyId} → {entry.Table?.Id}");
        GD.Print($"по умолчанию → {_lootMap.DefaultTable?.Id}");
        CheckLootMapCoversEnemies();
        // Одна запись на один ресурс таблицы: elite_warrior ведёт к той же записи, что и в кеше карты.
        Expect(ReferenceEquals(_lootMap.TableFor("no_such_enemy"), _lootMap.TableFor("")),
            "карта добычи: неизвестный и пустой Id ведут к разным таблицам.");

        Expect(_pickupRules.CoinAttractRadius > 0f && _pickupRules.CoinAttractSpeed > 0f, "подбор: притяжение монет не положительное.");
        Expect(_pickupRules.MaxCoinsPerDrop >= 1, "подбор: монет на выпадение меньше одной.");
        Expect(_pickupRules.HealthPotionFraction is > 0f and <= 1f, "подбор: доля лечения зелья вне (0, 1].");
        Expect(_pickupRules.ManaPotionFraction is > 0f and <= 1f, "подбор: доля маны зелья вне (0, 1].");
        Expect(_pickupRules.ScatterRadius >= 0f && _pickupRules.Lifetime >= 0f, "подбор: отрицательный разброс или время жизни.");

        // Список усилений читаем из самой сцены добычи, не создавая узел: свойства сцены лежат в её SceneState.
        SceneState state = _lootControllerScene.GetState();
        var buffs = new List<BuffDef>();
        for (int i = 0; i < state.GetNodePropertyCount(0); i++)
        {
            if (state.GetNodePropertyName(0, i) == "_buffs")
                buffs.AddRange(state.GetNodePropertyValue(0, i).AsGodotArray<BuffDef>());
        }

        CheckIdsOf("усиления", buffs, d => d.Id);
        foreach (BuffKind kind in Enum.GetValues<BuffKind>())
            Expect(buffs.Count(b => b.Kind == kind) == 1, $"усиление вида {kind}: должно быть ровно одно в сцене добычи.");
        foreach (BuffDef buff in buffs)
        {
            BuffSpec spec = buff.ToSpec();
            GD.Print($"усиление {buff.Id}: {spec.Kind}, {spec.Duration} с, " +
                     string.Join(", ", spec.Effects.Select(e => $"{e.Stat} {e.Kind} {e.Value:+0.##;-0.##}")));
        }
    }

    // Каждый враг из папки врагов должен быть записан в карте добычи или явно перечислен в _enemiesOnDefaultTable;
    // если нет — предупреждение в сводке. Провалы: враг и в карте, и в списке; запись о несуществующем враге (опечатка).
    private void CheckLootMapCoversEnemies()
    {
        var enemyIds = new HashSet<string>();
        foreach (string file in DirAccess.GetFilesAt(_enemiesDir))
        {
            // В экспортированной игре рядом лежат .remap; здесь важно только имя ресурса.
            string name = file.TrimSuffix(".remap");
            if (name.GetExtension() != "tres")
                continue;

            string path = _enemiesDir.PathJoin(name);
            if (ResourceLoader.Load(path) is not EnemyDef enemy)
            {
                Fail($"враги: {path} не EnemyDef.");
                continue;
            }

            enemyIds.Add(enemy.Id);
        }

        Expect(enemyIds.Count > 0, $"враги: в {_enemiesDir} нет ни одного EnemyDef.");

        var mapped = new HashSet<string>(_lootMap.Entries.Where(e => e != null).Select(e => e.EnemyId));
        var onDefault = new HashSet<string>(_enemiesOnDefaultTable);
        int unmapped = 0;
        foreach (string id in enemyIds.Order())
        {
            if (!mapped.Contains(id) && !onDefault.Contains(id))
            {
                unmapped++;
                Warn($"карта добычи: враг {id} не записан в карте и не перечислен в «по умолчанию сознательно», " +
                     "в игре у него таблица по умолчанию.");
            }

            Expect(!(mapped.Contains(id) && onDefault.Contains(id)),
                $"карта добычи: враг {id} и записан в карте, и перечислен в «по умолчанию сознательно».");
        }

        foreach (string id in mapped.Concat(onDefault).Where(id => !enemyIds.Contains(id)).Distinct())
            Fail($"карта добычи: враг {id} есть в карте или в списке по умолчанию, но его нет в {_enemiesDir}.");

        GD.Print($"враги в {_enemiesDir}: {enemyIds.Count}, в карте {enemyIds.Count(mapped.Contains)}, " +
                 $"по умолчанию сознательно {enemyIds.Count(onDefault.Contains)}, без записи {unmapped}");
    }

    private static string Percent(int part, int total) => total == 0 ? "—" : $"{100.0 * part / total:0.#}%";

    private static string Describe(ItemInstance item)
    {
        string main = item.Slot switch
        {
            ItemSlot.Weapon => $"урон {item.Damage:0.##}",
            ItemSlot.Shield => $"прочность {item.ShieldDurability:0.##}, угол блока {item.BlockAngle:0}°",
            _ when item.Slot.IsArmor() => $"броня {item.Armor:0.##}",
            _ => "без главного свойства",
        };
        // Процент показывается в процентах (0,05 → +5%), прибавка — как есть.
        string affixes = string.Join(", ", item.Affixes.Select(a => a.Kind == ModifierKind.Percent
            ? $"{a.AffixId} {a.Value * 100f:+0.#;-0.#}%"
            : $"{a.AffixId} {a.Value:+0.###;-0.###}"));
        return $"  {item.Base.Id} ур. {item.Level} {item.Rarity}: {main}; {(affixes.Length == 0 ? "без бонусов" : affixes)}";
    }
}
