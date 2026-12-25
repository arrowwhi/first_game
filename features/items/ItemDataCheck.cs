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
/// а Id совпадают с именами файлов. Шаг 9: карта добычи по врагам, правила подбора и усиления из сцены добычи.
/// Шаг 11: именные предметы (записи, уровни, круг сохранения, шанс в таблицах); ступени в добыче (пол редкости
/// и множитель золота каждой ступени, сочетание с таблицами врагов и магазином). Шаг 13: классы героя (класс у баз,
/// стартовые наборы классов из правил профиля, доля своего класса в выборе базы). Пишет сводку в журнал и выходит:
/// 0 — всё прошло, 1 — есть провалы.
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

    /// <summary>Правила ступеней сложности: пол редкости и множитель золота каждой ступени.</summary>
    [Export] private DifficultyRulesDef _difficultyRules = null!;

    /// <summary>Правила магазина: его веса редкостей сочетаются с полом высшей открытой ступени.</summary>
    [Export] private ShopRulesDef _shopRules = null!;

    /// <summary>Правила профиля игры: классы героя и их стартовые наборы (шаг 13).</summary>
    [Export] private ProfileRulesDef _profileRules = null!;

    /// <summary>Сколько выборов базы на класс для проверки доли своего класса.</summary>
    [Export] private int _classPicks = 2000;

    private int _failures;
    private int _warnings;

    // Не null — проверка запущена кодом (RunChecks): провалы копятся сюда, а не в журнал движка.
    private List<string>? _collected;

    public override void _Ready()
    {
        RunSteps();
        if (_warnings > 0)
            GD.Print($"предупреждений: {_warnings}");
        GD.Print(_failures == 0 ? "ItemDataCheck: OK" : $"ItemDataCheck: провалов {_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>
    /// Те же проверки без выхода из игры: для админки данных перед записью <c>.tres</c>. Список предметов, карта
    /// добычи и правила профиля с классами берутся из аргументов (копии админки), остальное — из полей сцены. Узел в дерево не добавляется:
    /// сцену создают <c>Instantiate()</c> и зовут этот метод. Провалы не пишутся в журнал движка (это обычный
    /// отказ записи, а не сбой), предупреждения не считаются провалами.
    /// </summary>
    /// <returns>Тексты провалов; пусто — данные прошли.</returns>
    public IReadOnlyList<string> RunChecks(ItemDatabaseDef database, LootTableMapDef lootMap, ProfileRulesDef profileRules)
    {
        _database = database;
        _lootMap = lootMap;
        _profileRules = profileRules;
        _failures = 0;
        _warnings = 0;
        _collected = new List<string>();
        RunSteps();
        List<string> result = _collected;
        _collected = null;
        return result;
    }

    private void RunSteps()
    {
        // Каждый шаг ловит свои исключения: провал одного не скрывает остальные.
        Step("Id и имена файлов", CheckIds);
        Step("Записи и генератор", CheckGenerator);
        Step("Круг сохранения", CheckSaveRoundTrip);
        Step("Таблицы добычи", CheckLoot);
        Step("Карта добычи, подбор и усиления", CheckLootMapAndBuffs);
        Step("Именные предметы", CheckNamedItems);
        Step("Круг сохранения именных", CheckNamedSaveRoundTrip);
        Step("Ступени в добыче", CheckTierLoot);
        Step("Классы героя", CheckClasses);
        Step("Значки", CheckIcons);
    }

    private void Step(string name, Action check)
    {
        Log($"--- {name}");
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
        if (_collected != null)
            _collected.Add(message);
        else
            GD.PushError($"ItemDataCheck: {message}");
    }

    // Предупреждение: в сводку и в журнал движка, но провалом не считается.
    private void Warn(string message)
    {
        _warnings++;
        Log($"предупреждение: {message}");
        if (_collected == null)
            GD.PushWarning($"ItemDataCheck: {message}");
    }

    // Ход проверки — в журнал только при запуске сцены; из RunChecks (админка) он не нужен.
    private void Log(string message)
    {
        if (_collected == null)
            GD.Print(message);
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
        CheckIdsOf("именные", _database.NamedItems, d => d.Id);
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
        Log($"TryGetBaseDef: найдены все {_database.BaseSpecs().Count} баз");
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

        Log($"{kind}: {count}, Id = имя файла");
    }

    // Все ресурсы бонусов из всех наборов и у именных предметов, каждый один раз (сравнение по ссылке).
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
        foreach (AffixDef? def in pools.SelectMany(p => p).Concat(_database.NamedAffixDefs()))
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
            Log($"набор {name}: {string.Join(", ", pool.Select(a => a.Id))}");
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
            Log($"{Describe(ItemGenerator.Generate(itemBase, 1, Rarity.Epic, pool, rng))}");
            Log($"{Describe(ItemGenerator.Generate(itemBase, _maxLevel, Rarity.Epic, pool, rng))}");
        }

        Log($"сгенерировано {generated} предметов: {bases.Count} баз × {Enum.GetValues<Rarity>().Length} редкости × {_maxLevel} уровней");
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

        Log($"сохранено и загружено {items.Count} предметов, JSON {json.Length} символов, предупреждений {restored.Warnings.Count}");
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

            // Именной — после обычного предмета, как в LootController.DropFor.
            foreach (LootDrop drop in drops.Where(d => d.Named))
                LootRoller.PickNamed(_database.NamedSpecs(), rng).Create(1);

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
            Log($"{def.Id}: {_lootRolls} бросков; золото в среднем {averageGold[def]:0.##}; " +
                     $"зелье здоровья {Percent(drops.Count(d => d.HealthPotion), drops.Count)}, " +
                     $"маны {Percent(drops.Count(d => d.ManaPotion), drops.Count)}, " +
                     $"усиление {Percent(drops.Count(d => d.Buff is not null), drops.Count)}, " +
                     $"предмет {Percent(withItem.Count, drops.Count)} ({rarities}), " +
                     $"именной {Percent(drops.Count(d => d.Named), drops.Count)} при шансе {table.NamedChance:0.###}");
            if (table.NamedChance <= 0f)
                Expect(drops.All(d => !d.Named), $"{def.Id}: шанс именного 0, а именной выпал.");
        }

        // DESIGN.md, 9: именные выпадают только с босса.
        Expect(_commonTable.NamedChance == 0f, $"{_commonTable.Id}: у обычного монстра шанс именного должен быть 0.");
        Expect(_eliteTable.NamedChance == 0f, $"{_eliteTable.Id}: у усиленного монстра шанс именного должен быть 0.");
        Expect(_bossTable.NamedChance > 0f, $"{_bossTable.Id}: у босса шанс именного должен быть больше 0.");
        foreach (LootTableEntryDef entry in _lootMap.Entries)
        {
            if (entry?.Table is { } table && table != _bossTable && table.NamedChance > 0f)
                Warn($"таблица {table.Id} врага {entry.EnemyId}: шанс именного {table.NamedChance}, а по DESIGN.md именные только с босса.");
        }

        Expect(_eliteTable.ItemChance >= 1f, $"{_eliteTable.Id}: предмет должен быть гарантирован.");
        Expect(_bossTable.ItemChance >= 1f, $"{_bossTable.Id}: предмет должен быть гарантирован.");
        Expect(averageRarity[_commonTable] < averageRarity[_eliteTable] && averageRarity[_eliteTable] < averageRarity[_bossTable],
            "редкость предметов должна расти: обычный монстр < усиленный < босс.");
        Expect(averageGold[_commonTable] < averageGold[_eliteTable] && averageGold[_eliteTable] < averageGold[_bossTable],
            "золото должно расти: обычный монстр < усиленный < босс.");
    }

    // Ступени в добыче (шаг 11): правило «лучшая из двух» — редкость предмета равна более редкой из броска по таблице
    // врага (или весам магазина) и броска по полу ступени, P(итог ≤ r) = Fтаблицы(r) × Fпола(r).
    private void CheckTierLoot()
    {
        CheckIdsOf("правила ступеней", [_difficultyRules], d => d.Id);
        CheckIdsOf("правила магазина", [_shopRules], d => d.Id);
        // Неверные веса или множитель — исключение конструктора TierSpec, Step засчитает его провалом.
        DifficultyRules rules = _difficultyRules.ToSpec();
        ShopRules shop = _shopRules.ToSpec();
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();
        LootTableDef[] tables = [_commonTable, _eliteTable, _bossTable];
        Rarity[] rarities = Enum.GetValues<Rarity>();

        // Пол ступени 1 «только обычный»: на первой ступени добыча такая же, как по одной таблице врага.
        TierSpec first = rules.Tier(1);
        if (rarities.Any(r => r > Rarity.Common && first.LootRarityWeights.GetValueOrDefault(r) > 0f))
            Warn("ступень 1: в полу редкости есть не только обычный, добыча первой ступени лучше таблиц врагов.");

        for (int tier = 1; tier <= rules.MaxTier; tier++)
        {
            TierSpec spec = rules.Tier(tier);
            IReadOnlyDictionary<Rarity, float> floor = spec.LootRarityWeights;

            if (tier > 1)
            {
                // Доминирование: P(пол ≤ r) на этой ступени не больше, чем на предыдущей, — пол не хуже.
                TierSpec previous = rules.Tier(tier - 1);
                foreach (Rarity r in rarities)
                    Expect(Cdf(floor, r) <= Cdf(previous.LootRarityWeights, r) + 1e-9,
                        $"ступень {tier}: пол редкости хуже ступени {tier - 1} на редкости {r}.");
                if (spec.GoldMultiplier < previous.GoldMultiplier)
                    Warn($"ступень {tier}: множитель золота {spec.GoldMultiplier} меньше, чем у ступени {tier - 1}.");
            }

            var rng = new Random(_seed + tier);
            var lines = new List<string>();
            var commonCdf = new Dictionary<Rarity, double>();
            foreach (LootTableDef def in tables)
            {
                LootTableSpec table = def.ToSpec();

                // Точные доли по формуле и доли по броскам того же правила.
                var exact = new Dictionary<Rarity, double>();
                double below = 0.0;
                foreach (Rarity r in rarities)
                {
                    double atMost = Cdf(table.ItemRarityWeights, r) * Cdf(floor, r);
                    exact[r] = atMost - below;
                    below = atMost;
                    if (def == _commonTable)
                        commonCdf[r] = atMost;
                    else
                        Expect(atMost <= commonCdf[r] + 1e-9, $"ступень {tier}: {def.Id} хуже обычного врага на редкости {r}.");
                }

                var counts = new Dictionary<Rarity, int>();
                for (int i = 0; i < _lootRolls; i++)
                {
                    Rarity r = ItemGenerator.RollRarityWithFloor(table.ItemRarityWeights, floor, rng);
                    counts[r] = counts.GetValueOrDefault(r) + 1;
                }

                foreach (Rarity r in rarities)
                {
                    double share = counts.GetValueOrDefault(r) / (double)_lootRolls;
                    Expect(Math.Abs(share - exact[r]) < 0.03,
                        $"ступень {tier}, {def.Id}, {r}: по броскам {share:0.###}, по формуле {exact[r]:0.###}.");
                }

                // Полная цепочка, как в LootController.DropFor: бросок с полом, база, предмет уровня ступени.
                for (int i = 0; i < _lootRolls / 10; i++)
                {
                    LootDrop drop = LootRoller.Roll(table, floor, rng);
                    if (drop.ItemRarity is { } rarity)
                    {
                        ItemBaseSpec itemBase = LootRoller.PickBase(bases, rng);
                        ItemGenerator.Generate(itemBase, rules.ItemLevelForTier(tier), rarity, _database.AffixesFor(itemBase), rng);
                    }
                }

                // Золото: множитель ступени к каждому броску, выпавшее не пропадает.
                double gold = 0.0;
                for (int g = table.GoldMin; g <= table.GoldMax; g++)
                {
                    int scaled = spec.ScaleGold(g);
                    Expect(g == 0 || scaled >= 1, $"ступень {tier}, {def.Id}: золото {g} после множителя стало 0.");
                    gold += scaled;
                }

                gold /= table.GoldMax - table.GoldMin + 1;
                lines.Add($"{def.Id} {string.Join("/", rarities.Select(r => $"{100 * exact[r]:0.#}"))}, золото в среднем {gold:0.##}");
            }

            // Магазин на этой ступени как высшей открытой: веса магазина и пол ступени, предметы уровня ступени.
            var shopCounts = new Dictionary<Rarity, int>();
            for (int i = 0; i < _lootRolls; i++)
            {
                Rarity r = ItemGenerator.RollRarityWithFloor(shop.RarityWeights, floor, rng);
                shopCounts[r] = shopCounts.GetValueOrDefault(r) + 1;
                if (i < shop.StockSize)
                {
                    ItemBaseSpec itemBase = LootRoller.PickBase(bases, rng);
                    ItemGenerator.Generate(itemBase, rules.ItemLevelForTier(tier), r, _database.AffixesFor(itemBase), rng);
                }
            }

            lines.Add($"магазин {string.Join("/", rarities.Select(r => $"{100.0 * shopCounts.GetValueOrDefault(r) / _lootRolls:0.#}"))}");
            Log($"ступень {tier} (Обычный/Необычный/Редкий/Эпический, %; золото ×{spec.GoldMultiplier:0.##}): {string.Join("; ", lines)}");
        }
    }

    // F(r): доля весов редкостей не выше r.
    private static double Cdf(IReadOnlyDictionary<Rarity, float> weights, Rarity r)
    {
        double total = weights.Values.Sum(w => (double)w);
        return weights.Where(p => p.Key <= r).Sum(p => (double)p.Value) / total;
    }

    private void CheckLootMapAndBuffs()
    {
        CheckIdsOf("карта добычи", [_lootMap], d => d.Id);
        CheckIdsOf("правила подбора", [_pickupRules], d => d.Id);

        foreach (string error in _lootMap.Validate())
            Fail($"карта добычи: {error}");
        foreach (LootTableEntryDef entry in _lootMap.Entries)
            Log($"враг {entry.EnemyId} → {entry.Table?.Id}");
        Log($"по умолчанию → {_lootMap.DefaultTable?.Id}");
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
            Log($"усиление {buff.Id}: {spec.Kind}, {spec.Duration} с, " +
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

        Log($"враги в {_enemiesDir}: {enemyIds.Count}, в карте {enemyIds.Count(mapped.Contains)}, " +
                 $"по умолчанию сознательно {enemyIds.Count(onDefault.Contains)}, без записи {unmapped}");
    }

    // Записи именных, их базы и бонусы, создание на всех уровнях. Бонус вне набора слота — не ошибка (DESIGN.md, 6.3),
    // а строка в сводке.
    private void CheckNamedItems()
    {
        IReadOnlyList<NamedItemSpec> named = _database.NamedSpecs();
        Expect(named.Count > 0, "в базе данных нет ни одного именного предмета.");
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();

        foreach (NamedItemSpec spec in named)
        {
            Expect(bases.Any(b => ReferenceEquals(b, spec.Base)), $"именной {spec.Id}: база {spec.Base.Id} не из списка баз.");
            Expect(_database.TryGetNamedDef(spec.Id, out NamedItemDef? def) && def.Id == spec.Id, $"именной {spec.Id}: TryGetNamedDef его не нашёл.");
            Expect(def != null && def.DisplayName.Length > 0, $"именной {spec.Id}: нет названия DisplayName.");
            Expect(spec.Affixes.Count > 0, $"именной {spec.Id}: нет ни одного бонуса.");
            Expect(spec.Affixes.All(a => float.IsFinite(a.Value)), $"именной {spec.Id}: не конечное значение бонуса.");

            ItemCatalog catalog = _database.BuildCatalog();
            HashSet<string> pool = _database.AffixesFor(spec.Base).Select(a => a.Id).ToHashSet();
            foreach (AffixRoll affix in spec.Affixes)
            {
                Expect(catalog.TryGetAffix(affix.AffixId, out AffixSpec? known) && known.Stat == affix.Stat && known.Kind == affix.Kind,
                    $"именной {spec.Id}: бонуса {affix.AffixId} нет в справочнике сохранений или он другой.");
                if (!pool.Contains(affix.AffixId))
                    Log($"именной {spec.Id}: бонус {affix.AffixId} не из набора слота {spec.Base.Slot} (так можно)");
            }

            if (spec.Affixes.Count != spec.Rarity.AffixCount())
                Log($"именной {spec.Id}: бонусов {spec.Affixes.Count}, у редкости {spec.Rarity} обычно {spec.Rarity.AffixCount()} (так можно)");

            for (int level = 1; level <= _maxLevel; level++)
            {
                ItemInstance item = spec.Create(level);
                Expect(item.NamedId == spec.Id, $"именной {spec.Id} ур. {level}: NamedId {item.NamedId}.");
                Expect(item.Affixes.Count == spec.Affixes.Count, $"именной {spec.Id} ур. {level}: бонусов {item.Affixes.Count}.");
                Expect(item.Modifiers().All(m => float.IsFinite(m.Value)), $"именной {spec.Id} ур. {level}: не конечное значение.");
            }

            Log($"{def?.DisplayName}:{Describe(spec.Create(1))}");
            Log($"{def?.DisplayName}:{Describe(spec.Create(_maxLevel))}");
        }

        Log($"именных: {named.Count}, созданы на уровнях 1..{_maxLevel}");
    }

    // Значок обязателен у каждой базы: без него ячейка покажет букву. У именного он необязателен (тогда берётся
    // значок базы), но если задан, то должен отличаться от базового. Битая ссылка на файл в .tres даёт ERROR
    // при загрузке ресурса и пустое поле: у базы это провал здесь, у именного — строка ERROR в журнале.
    private void CheckIcons()
    {
        int bases = 0;
        foreach (ItemBaseDef? def in _database.Bases)
        {
            if (def == null)
                continue;
            if (def.Icon == null)
            {
                Fail($"база {def.Id}: нет значка Icon.");
                continue;
            }

            bases++;
            CheckIconTexture($"база {def.Id}", def.Icon);
        }

        int named = 0;
        foreach (NamedItemDef? def in _database.NamedItems)
        {
            if (def?.Icon == null)
                continue;
            named++;
            CheckIconTexture($"именной {def.Id}", def.Icon);
            Expect(def.Base == null || def.Icon != def.Base.Icon, $"именной {def.Id}: значок тот же, что у базы {def.Base?.Id}.");
        }

        // IconFor: именной — свой значок, обычный предмет — значок базы, неизвестная база — null.
        foreach (NamedItemSpec spec in _database.NamedSpecs())
        {
            ItemInstance item = spec.Create(1);
            _database.TryGetNamedDef(spec.Id, out NamedItemDef? def);
            Texture2D? expected = def?.Icon ?? (_database.TryGetBaseDef(spec.Base.Id, out ItemBaseDef? b) ? b.Icon : null);
            Expect(_database.IconFor(item) == expected, $"именной {spec.Id}: IconFor вернул не тот значок.");
        }

        foreach (ItemBaseSpec spec in _database.BaseSpecs())
        {
            var item = new ItemInstance(spec, 1, Rarity.Common, []);
            _database.TryGetBaseDef(spec.Id, out ItemBaseDef? def);
            Expect(_database.IconFor(item) == def?.Icon, $"база {spec.Id}: IconFor вернул не значок базы.");
        }

        Log($"значки: у баз {bases} из {_database.Bases.Count}, свои у именных {named} из {_database.NamedItems.Count}");
    }

    private void CheckIconTexture(string who, Texture2D icon)
    {
        Expect(icon.GetWidth() > 0 && icon.GetHeight() > 0, $"{who}: значок {icon.ResourcePath} пустого размера.");
        Expect(ResourceLoader.Exists(icon.ResourcePath), $"{who}: значок {icon.ResourcePath} не находится загрузчиком.");
    }

    // Все именные на всех уровнях в рюкзаке и по одному на каждое место экипировки: сохранение → JSON → загрузка
    // возвращает те же предметы с тем же NamedId и без предупреждений.
    private void CheckNamedSaveRoundTrip()
    {
        var items = new List<ItemInstance>();
        foreach (NamedItemSpec spec in _database.NamedSpecs())
        {
            for (int level = 1; level <= _maxLevel; level++)
                items.Add(spec.Create(level));
        }

        var rules = new ProfileRules(
            _heroStatRules.ToSpec(),
            new LevelRules(baseCost: 1, costPerLevel: 0, pointsPerLevel: 0),
            new DifficultyRules([new TierSpec(1f, 1f, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })]),
            backpackCapacity: items.Count);
        var profile = new HeroProfile(rules);
        foreach (ItemInstance item in items)
            Expect(profile.Backpack.TryAdd(item), $"именной {item.NamedId} не лёг в рюкзак.");

        var equipped = new List<(EquipSlot Slot, ItemInstance Item)>();
        foreach (NamedItemSpec spec in _database.NamedSpecs())
        {
            ItemInstance item = spec.Create(2);
            EquipSlot slot = profile.Equipment.PreferredSlot(item);
            if (profile.Equipment.Get(slot) == null && profile.Equipment.TryEquip(item, slot, out _))
                equipped.Add((slot, item));
        }

        string json = SaveSerializer.ToJson(SaveMapper.Capture(profile));
        SaveResult<SaveData> read = SaveSerializer.TryFromJson(json);
        if (!read.IsSuccess)
        {
            Fail($"JSON именных не читается: {read.ErrorMessage}");
            return;
        }

        SaveResult<HeroProfile> restored = SaveMapper.Restore(read.Value, rules, _database.BuildCatalog());
        if (!restored.IsSuccess)
        {
            Fail($"профиль с именными не восстановлен: {restored.ErrorMessage}");
            return;
        }

        foreach (SaveWarning warning in restored.Warnings)
            Fail($"предупреждение загрузки именных {warning.Kind}: {warning.Message}");

        IReadOnlyList<ItemInstance> back = restored.Value.Backpack.Items;
        Expect(back.Count == items.Count, $"после загрузки именных в рюкзаке {back.Count}, было {items.Count}.");
        for (int i = 0; i < Math.Min(back.Count, items.Count); i++)
            Expect(SameItem(items[i], back[i]), $"именной {i} ({items[i].NamedId}) после загрузки другой: {Describe(items[i])} → {Describe(back[i])}.");
        foreach ((EquipSlot slot, ItemInstance item) in equipped)
        {
            ItemInstance? got = restored.Value.Equipment.Get(slot);
            Expect(got != null && SameItem(item, got), $"именной {item.NamedId} в месте {slot} после загрузки другой.");
        }

        Log($"сохранено и загружено {items.Count} именных в рюкзаке и {equipped.Count} надетых, JSON {json.Length} символов");
    }

    // Шаг 13 (DESIGN.md, 6.6). У оружия и щита есть класс, у брони и амулета нет; именной — класса своей базы.
    // Каждый класс из правил профиля: Id по имени файла, название, стартовые базы есть и своего класса, новая игра
    // за него собирается; класс базы есть в списке классов. Класс без оружия — предупреждение: копия класса из админки
    // появляется раньше своего оружия. Доля своего класса в выборе базы ≈ шансу.
    private void CheckClasses()
    {
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();
        foreach (ItemBaseSpec spec in bases)
        {
            bool needsClass = spec.Slot.HasHeroClass();
            Expect(needsClass == !HeroClassId.IsNone(spec.HeroClass),
                $"база {spec.Id} ({spec.Slot}): класс «{spec.HeroClass}», а {(needsClass ? "нужен класс" : "класса быть не должно")}.");
            // Класс — строка: опечатку в Id компилятор не поймает, предмет просто никто не наденет.
            Expect(HeroClassId.IsNone(spec.HeroClass) || _profileRules.FindClass(spec.HeroClass) != null,
                $"база {spec.Id}: класса «{spec.HeroClass}» нет в списке классов.");
        }

        foreach (NamedItemDef? def in _database.NamedItems)
        {
            if (def?.Base != null)
                Expect(def.ToSpec().Base.HeroClass == def.Base.HeroClass, $"именной {def.Id}: класс не совпадает с базой {def.Base.Id}.");
        }

        CheckIdsOf("классы", _profileRules.Classes, d => d.Id);
        ProfileRules rules = _profileRules.ToSpec();
        ItemCatalog catalog = _database.BuildCatalog();
        Expect(rules.FindClass(rules.DefaultClass) != null, $"класса по умолчанию {rules.DefaultClass} нет в списке.");
        foreach (HeroClassDef def in _profileRules.Classes)
        {
            Expect(def.DisplayName.Length > 0, $"класс {def.Id}: нет названия DisplayName.");
            HeroClassSpec spec = rules.FindClass(def.Id)!;
            foreach (StartingItem start in spec.StartingItems)
            {
                bool found = catalog.TryGetBase(start.BaseId, out ItemBaseSpec? itemBase);
                Expect(found, $"класс {def.Id}: стартовой базы «{start.BaseId}» нет в базе данных предметов.");
                if (found)
                    Expect(itemBase!.HeroClass == def.Id, $"класс {def.Id}: стартовая база {start.BaseId} класса {itemBase.HeroClass}.");
            }

            if (!bases.Any(b => b.Slot == ItemSlot.Weapon && b.HeroClass == def.Id))
                Warn($"класс {def.Id}: ни одной базы оружия.");

            // Новая игра за класс: набор встаёт в места, у класса без щита место щита пусто.
            HeroProfile profile = HeroProfile.CreateNew(rules, catalog, def.Id);
            string kit = string.Join(", ", Enum.GetValues<EquipSlot>()
                .Where(slot => profile.Equipment.Get(slot) != null)
                .Select(slot => $"{slot}={profile.Equipment.Get(slot)!.Base.Id}"));
            if (profile.Equipment.Get(EquipSlot.Weapon1) == null && profile.Equipment.Get(EquipSlot.Weapon2) == null)
                Warn($"класс {def.Id}: новая игра без оружия.");
            Expect(def.HasShieldSlot || profile.Equipment.Get(EquipSlot.Shield) == null, $"класс {def.Id}: щит без слота щита.");
            // Шаг 13: приём на ПКМ есть у каждого класса; блок щитом — только у класса со слотом щита, и наоборот.
            Expect(def.SecondaryMove != null, $"класс {def.Id}: нет приёма на ПКМ SecondaryMove.");
            Expect((def.SecondaryMove is ShieldBlockMoveDef) == def.HasShieldSlot,
                $"класс {def.Id}: блок щитом ({def.SecondaryMove?.Id}) и слот щита ({def.HasShieldSlot}) не совпадают.");
            Log($"класс {def.Id} ({def.DisplayName}): щит {(def.HasShieldSlot ? "есть" : "нет")}, приём {def.SecondaryMove?.Id ?? "нет"}, набор: {kit}");

            // Стартовая база основных (шаг 13): новая игра даёт ровно числа из данных класса.
            (StatId Stat, float Value)[] primaries =
            [
                (StatId.Strength, def.BaseStrength), (StatId.Agility, def.BaseAgility),
                (StatId.Intelligence, def.BaseIntelligence), (StatId.Endurance, def.BaseEndurance),
            ];
            foreach ((StatId stat, float value) in primaries)
                Expect(profile.Stats.GetBase(stat) == value, $"класс {def.Id}: база {stat} новой игры {profile.Stats.GetBase(stat)}, в данных {value}.");
            string weapons = string.Join(", ", bases.Where(b => b.Slot == ItemSlot.Weapon && b.HeroClass == def.Id).Select(b => b.Id));
            Log($"класс {def.Id}: стартовые {string.Join(", ", primaries.Select(p => $"{p.Stat} {p.Value}"))}; оружие класса: {weapons}");

            // Своих баз нет — выпадает только чужое, доли своего класса нет.
            if (!bases.Any(b => b.HeroClass == def.Id))
                continue;

            // «Чаще своё»: среди классовых баз доля своего класса около шанса из правил.
            var rng = new Random(_seed);
            int classed = 0;
            int own = 0;
            int total = 0;
            for (int i = 0; i < _classPicks; i++)
            {
                ItemBaseSpec picked = LootRoller.PickBase(bases, def.Id, rules.OwnClassItemChance, rng);
                total++;
                if (picked.HeroClass == HeroClassId.None)
                    continue;
                classed++;
                if (picked.HeroClass == def.Id)
                    own++;
            }

            double share = classed == 0 ? 0 : (double)own / classed;
            Expect(Math.Abs(share - rules.OwnClassItemChance) <= 0.05,
                $"класс {def.Id}: своих среди классовых {share:P1}, ожидалось {rules.OwnClassItemChance:P0} ± 5%.");
            Log($"класс {def.Id}: из {total} баз классовых {Percent(classed, total)}, своих среди классовых {Percent(own, classed)}");
        }
    }

    // ItemBaseSpec и AffixRoll — record: Equals сравнивает все поля, float точно.
    private static bool SameItem(ItemInstance a, ItemInstance b) =>
        a.Base.Equals(b.Base) && a.Level == b.Level && a.Rarity == b.Rarity && a.NamedId == b.NamedId
        && a.Affixes.SequenceEqual(b.Affixes);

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
        string named = item.NamedId is { } id ? $" именной {id}" : "";
        return $"  {item.Base.Id}{named} ур. {item.Level} {item.Rarity}: {main}; {(affixes.Length == 0 ? "без бонусов" : affixes)}";
    }
}
