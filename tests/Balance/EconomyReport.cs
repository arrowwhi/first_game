using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Xunit.Abstractions;

namespace Game.Core.Tests.Balance;

/// <summary>
/// Расчёт экономики по снимку данных (шаг 11, проход по балансу): опыт и золото за заход и за поражение, заходы до
/// уровней, добыча по редкостям, покупательная сила магазина, сила экипировки после N заходов. Числа — Монте-Карло
/// с фиксированным зерном, поэтому одинаковы при каждом запуске.
/// <para>
/// Таблицы печатаются в вывод теста. Чтобы получить их файлом и наборы экипировки для бота-замерщика
/// (<c>checks/balance/</c>), задайте пути в переменных окружения:
/// <c>BALANCE_REPORT=/путь/economy.md BALANCE_KITS=/путь/kits.json dotnet test tests/Game.Core.Tests.csproj
/// --filter Balance --logger "console;verbosity=detailed"</c>.
/// Снимок данных обновляет <c>checks/balance/export_balance_data.gd</c>.
/// </para>
/// </summary>
public sealed class EconomyReport
{
    private const int Seed = 20261222;
    private const int RunsPerTier = 4000;
    private const int GearSeeds = 200;
    private static readonly int[] GearCheckpoints = [1, 3, 5, 8, 12];
    private static readonly int[] DefeatWaves = [3, 5, 8];

    /// <summary>Сценарий захода ступени 1 для силы экипировки: два поражения (на волнах 5 и 8), дальше победы.</summary>
    private static int WavesClearedInRun(int run) => run switch
    {
        1 => 4,
        2 => 7,
        _ => 10,
    };

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private readonly ITestOutputHelper _output;

    public EconomyReport(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Balance_SnapshotBuildsCoreRecordsAndHoldsInvariants()
    {
        BalanceData data = BalanceData.Load();
        var model = new EconomyModel(data);
        int fullRun = data.Waves.Count;

        Assert.Equal(10, fullRun);
        Assert.Equal(5, data.Profile.Difficulty.MaxTier);
        for (int tier = 1; tier <= data.Profile.Difficulty.MaxTier; tier++)
        {
            // Опыт за полный заход больше, чем за любое поражение, и растёт со ступенью.
            Assert.True(model.Experience(tier, fullRun) > model.Experience(tier, fullRun - 1));
            if (tier > 1)
                Assert.True(model.Experience(tier, fullRun) >= model.Experience(tier - 1, fullRun));
        }

        // Стоимость уровня не падает.
        for (int l = 1; l < 30; l++)
            Assert.True(data.Profile.Levels.CostToNext(l + 1) >= data.Profile.Levels.CostToNext(l));

        // Элита и босс гарантированно дают предмет: за полный заход их не меньше трёх.
        var rng = new Random(Seed);
        for (int i = 0; i < 200; i++)
            Assert.True(model.Run(1, fullRun, rng).Items.Count >= 3);

        // Бесконечный режим (шаг 14): правила верны, первую комнату есть чем заполнить, бюджет растёт, сложность по глубине
        // не убывает, в комнате босса есть босс, а все враги правил есть в разделе enemies (для расчёта здоровья и добычи).
        EndlessRules endless = data.Endless;
        Assert.Empty(endless.Validate());
        Assert.Contains(data.EndlessSpec.Enemies, e => e is { Role: EndlessEnemyRole.Regular, MinDepth: 1 });
        Assert.All(data.EndlessSpec.Enemies, e => Assert.True(data.Enemies.ContainsKey(e.EnemyId), $"враг {e.EnemyId} не в разделе enemies"));
        for (int depth = 1; depth < 60; depth++)
        {
            Assert.True(endless.BudgetAt(depth + 1) > endless.BudgetAt(depth), $"бюджет не растёт на глубине {depth}");
            Assert.True(endless.TierAt(depth + 1).EnemyHealthMultiplier >= endless.TierAt(depth).EnemyHealthMultiplier);
            Assert.True(endless.TierAt(depth + 1).EnemyDamageMultiplier >= endless.TierAt(depth).EnemyDamageMultiplier);
        }

        Assert.Equal(1f, endless.TierAt(1).EnemyHealthMultiplier);
        if (data.EndlessSpec.BossPeriod > 0)
        {
            EncounterSpec bossRoom = endless.EncounterAt(data.EndlessSpec.BossPeriod, new Random(Seed));
            Assert.True(bossRoom.IsBoss);
            Assert.Contains(bossRoom.Groups, g => data.Enemies[g.EnemyId].IsBoss);
        }

        // Стартовый герой собирается для всех трёх сборок, у каждой в руках её оружие.
        foreach (Build build in Enum.GetValues<Build>())
        {
            var hero = new HeroModel(data, build);
            Assert.Equal(hero.MainBaseId, hero.Equipped[EquipSlot.Weapon1]!.Base.Id);
            Assert.True(hero.Score(hero.Equipped) > 0);
        }
    }

    [Fact]
    public void Balance_EconomyTables()
    {
        BalanceData data = BalanceData.Load();
        var model = new EconomyModel(data);
        var sb = new StringBuilder();
        sb.AppendLine("# Экономика по снимку данных");
        sb.AppendLine();
        sb.AppendLine($"Монте-Карло, зерно {Seed}: {RunsPerTier} заходов на точку, сила экипировки — {GearSeeds} героев на сборку. "
            + "Поражение на волне W = пройдены волны 1…W−1, на волне W убийств нет (нижняя оценка). Всё выпавшее подобрано.");
        sb.AppendLine();

        TierTable(model, sb);
        LevelTable(model, sb);
        double tier1ItemsPerRun = ShopTable(model, sb);
        JsonObject kits = GearTable(model, sb);
        EndlessTables(model, sb, kits["kits"]!.AsArray());

        string text = sb.ToString();
        _output.WriteLine(text);
        if (Environment.GetEnvironmentVariable("BALANCE_REPORT") is { Length: > 0 } reportPath)
            File.WriteAllText(reportPath, text);
        if (Environment.GetEnvironmentVariable("BALANCE_KITS") is { Length: > 0 } kitsPath)
            File.WriteAllText(kitsPath, kits.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");

        // Таблицы выше только печатаются. Два грубых инварианта ловят поломку чисел в data/:
        // стоимость каждого следующего уровня не меньше предыдущей, и полный заход ступени 1 покупает хотя бы один товар.
        for (int level = 1, prevCost = 0; level < 30; level++)
        {
            int cost = model.Data.Profile.Levels.CostToNext(level);
            Assert.True(cost > 0 && cost >= prevCost, $"стоимость уровня {level} → {level + 1}: {cost}, предыдущая {prevCost}");
            prevCost = cost;
        }

        Assert.True(tier1ItemsPerRun >= 1, $"за полный заход ступени 1 покупается {tier1ItemsPerRun:0.00} товара, нужно не меньше одного");
    }

    // ---------- Опыт, золото и добыча по ступеням ----------

    private static void TierTable(EconomyModel model, StringBuilder sb)
    {
        int full = model.Data.Waves.Count;
        sb.AppendLine("## Опыт, золото и предметы по ступеням");
        sb.AppendLine();
        sb.AppendLine("| Ступень | Опыт: заход | пор. В3 | В5 | В8 | Золото: заход (±σ) | пор. В3 | В5 | В8 | Предметов: О / Н / Р / Э | Именных | Зелий здоровья |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
        for (int tier = 1; tier <= model.Tiers.MaxTier; tier++)
        {
            var rng = new Random(Seed + tier);
            var gold = new List<double>();
            var rarity = new double[5];
            double named = 0, potions = 0;
            for (int i = 0; i < RunsPerTier; i++)
            {
                RunReward r = model.Run(tier, full, rng);
                gold.Add(r.Gold);
                potions += r.HealthPotions;
                foreach (ItemInstance item in r.Items)
                {
                    if (item.IsNamed)
                        named++;
                    else
                        rarity[(int)item.Rarity]++;
                }
            }

            var defeatGold = DefeatWaves.Select(w =>
            {
                var rr = new Random(Seed + 100 * tier + w);
                return Enumerable.Range(0, RunsPerTier / 4).Average(_ => model.Run(tier, w - 1, rr).Gold);
            }).ToArray();

            string items = string.Join(" / ", Enumerable.Range(1, 4).Select(k => N(rarity[k] / RunsPerTier, 2)));
            sb.AppendLine($"| {tier} | {model.Experience(tier, full)} | {model.Experience(tier, 2)} | {model.Experience(tier, 4)} | "
                + $"{model.Experience(tier, 7)} | {N(gold.Average(), 0)} ± {N(Sd(gold), 0)} | {N(defeatGold[0], 0)} | {N(defeatGold[1], 0)} | "
                + $"{N(defeatGold[2], 0)} | {items} | {N(named / RunsPerTier, 2)} | {N(potions / RunsPerTier, 1)} |");
        }

        sb.AppendLine();
    }

    // ---------- Уровни ----------

    private static void LevelTable(EconomyModel model, StringBuilder sb)
    {
        int full = model.Data.Waves.Count;
        int points = model.Data.Profile.Levels.PointsPerLevel;
        sb.AppendLine("## Заходы до уровня героя");
        sb.AppendLine();
        sb.AppendLine("Полные заходы одной ступени с нуля (дробное — доля захода) и сценарий ступени 1 «поражение на В5, поражение на В8, "
            + "дальше победы» (номер захода, в котором уровень взят).");
        sb.AppendLine();
        var header = new StringBuilder("| Уровень | Опыт с нуля | Очков |");
        var line = new StringBuilder("|---|---|---|");
        for (int t = 1; t <= model.Tiers.MaxTier; t++)
        {
            header.Append($" Ступень {t} |");
            line.Append("---|");
        }

        header.Append(" Сценарий ст. 1 |");
        line.Append("---|");
        sb.AppendLine(header.ToString());
        sb.AppendLine(line.ToString());

        var scenario = new List<int>();
        int cumulative = 0;
        for (int run = 1; run <= 40; run++)
        {
            cumulative += model.Experience(1, WavesClearedInRun(run));
            scenario.Add(cumulative);
        }

        foreach (int level in new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 15, 20 })
        {
            int need = model.ExperienceToReach(level);
            var row = new StringBuilder($"| {level} | {need} | {points * (level - 1)} |");
            for (int t = 1; t <= model.Tiers.MaxTier; t++)
                row.Append($" {N((double)need / model.Experience(t, full), 2)} |");
            int at = scenario.FindIndex(x => x >= need);
            row.Append($" {(at < 0 ? ">40" : (at + 1).ToString(Ru))} |");
            sb.AppendLine(row.ToString());
        }

        sb.AppendLine();
        sb.Append("Уровень героя после N заходов сценария ступени 1: ");
        var hero = new HeroLevel(model.Data.Profile.Levels);
        var parts = new List<string>();
        for (int run = 1; run <= 12; run++)
        {
            hero.AddExperience(model.Experience(1, WavesClearedInRun(run)));
            if (GearCheckpoints.Contains(run))
                parts.Add($"N={run}: уровень {hero.Level}");
        }

        sb.AppendLine(string.Join("; ", parts) + ".");
        sb.AppendLine();
    }

    // ---------- Магазин ----------

    /// <returns>Товаров за полный заход ступени 1 без продажи добычи (золото / средний товар).</returns>
    private static double ShopTable(EconomyModel model, StringBuilder sb)
    {
        double tier1ItemsPerRun = 0;
        BalanceData d = model.Data;
        int full = d.Waves.Count;
        PriceRules prices = d.Profile.Prices!;
        sb.AppendLine("## Магазин: цены и покупательная сила");
        sb.AppendLine();
        sb.AppendLine("Ступень — высшая открытая (уровень и пол редкости товаров). Средний товар и самый дешёвый в ассортименте — "
            + $"по {RunsPerTier} обновлениям. «Продажа добычи» — сколько дала бы продажа всего выпавшего за полный заход.");
        sb.AppendLine();
        sb.AppendLine("| Ступень | Цена О / Н / Р / Э | Средний товар | Самый дешёвый в ассортименте | Золото за заход | Товаров за заход | + продажа добычи | Товаров с продажей | Золото пор. В5 / дешёвый |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        for (int tier = 1; tier <= model.Tiers.MaxTier; tier++)
        {
            int level = model.Tiers.ItemLevelForTier(tier);
            string byRarity = string.Join(" / ", Enum.GetValues<Rarity>().Select(r => prices.BuyPrice(level, r).ToString(Ru)));
            var rng = new Random(Seed + 7 * tier);
            var shop = new Shop(d.Profile.Shop!, prices);
            double mean = 0, cheapest = 0;
            for (int i = 0; i < RunsPerTier; i++)
            {
                shop.Restock(level, model.Tiers.Tier(tier).LootRarityWeights, d.ShopSource, rng);
                mean += shop.Stock.Average(x => prices.BuyPrice(x));
                cheapest += shop.Stock.Min(x => prices.BuyPrice(x));
            }

            mean /= RunsPerTier;
            cheapest /= RunsPerTier;
            double gold = 0, sales = 0, goldW5 = 0;
            var rr = new Random(Seed + 11 * tier);
            for (int i = 0; i < RunsPerTier / 2; i++)
            {
                RunReward r = model.Run(tier, full, rr);
                gold += r.Gold;
                sales += r.Items.Sum(prices.SellPrice);
                goldW5 += model.Run(tier, 4, rr).Gold;
            }

            gold /= RunsPerTier / 2;
            sales /= RunsPerTier / 2;
            goldW5 /= RunsPerTier / 2;
            sb.AppendLine($"| {tier} | {byRarity} | {N(mean, 0)} | {N(cheapest, 0)} | {N(gold, 0)} | {N(gold / mean, 2)} | {N(sales, 0)} | "
                + $"{N((gold + sales) / mean, 2)} | {N(goldW5, 0)} / {N(cheapest, 0)} |");
            if (tier == 1)
                tier1ItemsPerRun = gold / mean;
        }

        sb.AppendLine();
        return tier1ItemsPerRun;
    }

    // ---------- Сила экипировки ----------

    private static JsonObject GearTable(EconomyModel model, StringBuilder sb)
    {
        BalanceData d = model.Data;
        sb.AppendLine("## Сила экипировки после N заходов (ступень 1, сценарий «В5, В8, дальше победы»)");
        sb.AppendLine();
        sb.AppendLine("Правила героя: очки — половина (вверх) в основную оружия сборки (Сила / Ловкость / Интеллект), остальное в "
            + "Выносливость. Надевание — жадно по местам по оценке «атака × запас»: атака = урон оружия × (1 + сила типа) × "
            + "(1 + крит × (множитель − 1)) × скорость оружия × скорость атаки героя; запас = здоровье × (K + броня) / K. В руках "
            + "всегда оружие сборки (меч, лук, посох; метеор-посох — только вторым ради бонусов), второе место — оружие того же типа (герой одного класса). "
            + "После захода всё ненадетое продаётся за четверть цены, магазин обновляется, покупается лучший по приросту оценки "
            + "доступный товар, пока прирост > 0. Щит есть только у мечника. Стартовый набор — оружие своего типа из набора профиля (магу — обычный посох 1-го уровня), щит мечнику.");
        sb.AppendLine();
        sb.AppendLine("| Сборка | N | Уровень | Урон оружия | Сила типа | Крит | Скорость атаки | Здоровье | Броня | Атака × | Запас × | Оценка × (p10–p90) | Куплено | Редкости надетого (Н/Р/Э/имен.) |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");

        var kits = new JsonArray();
        foreach (Build build in Enum.GetValues<Build>())
        {
            var start = new HeroModel(d, build);
            StatBlock s0 = start.Stats();
            double off0 = start.Offense(start.Equipped, s0), tough0 = start.Toughness(s0);
            kits.Add(Kit(start, build, 0));

            // [чекпоинт][зерно]
            var rows = GearCheckpoints.ToDictionary(n => n, _ => new List<(HeroModel Hero, double Off, double Tough, double Score)>());
            var snapshots = GearCheckpoints.ToDictionary(n => n, _ => new List<JsonObject>());
            for (int seed = 0; seed < GearSeeds; seed++)
            {
                var rng = new Random(Seed * 31 + seed * 7 + (int)build);
                var hero = new HeroModel(d, build);
                for (int run = 1; run <= GearCheckpoints.Max(); run++)
                {
                    hero.TakeRun(model.Run(1, WavesClearedInRun(run), rng), rng);
                    if (rows.TryGetValue(run, out var list))
                    {
                        StatBlock st = hero.Stats();
                        double off = hero.Offense(hero.Equipped, st), tough = hero.Toughness(st);
                        list.Add((hero, off, tough, off * tough));
                        snapshots[run].Add(Kit(hero, build, run));
                    }
                }
            }

            foreach (int n in GearCheckpoints)
            {
                var list = rows[n];
                // Средние характеристики — по снимкам в момент N (герой дальше менялся, поэтому из JSON-снимков).
                var kitsAtN = snapshots[n];
                double Mean(string key) => kitsAtN.Average(k => D(k["stats"]![key]!));
                var scores = list.Select(x => x.Score).OrderBy(x => x).ToList();
                double p10 = scores[(int)(0.1 * (scores.Count - 1))] / (off0 * tough0);
                double p90 = scores[(int)(0.9 * (scores.Count - 1))] / (off0 * tough0);
                double rarityUnc = kitsAtN.Average(k => k["items"]!.AsArray().Count(i => i!["rarity"]!.GetValue<string>() == "Uncommon" && i["namedId"] is null));
                double rarityRare = kitsAtN.Average(k => k["items"]!.AsArray().Count(i => i!["rarity"]!.GetValue<string>() == "Rare" && i["namedId"] is null));
                double rarityEpic = kitsAtN.Average(k => k["items"]!.AsArray().Count(i => i!["rarity"]!.GetValue<string>() == "Epic" && i["namedId"] is null));
                double namedN = kitsAtN.Average(k => k["items"]!.AsArray().Count(i => i!["namedId"] is not null));
                sb.AppendLine($"| {build} | {n} | {N(Mean("level"), 1)} | {N(Mean("weaponDamage"), 1)} | {N(Mean("power"), 2)} | "
                    + $"{N(Mean("crit"), 3)} | {N(Mean("attackSpeed"), 2)} | {N(Mean("maxHealth"), 0)} | {N(Mean("armor"), 1)} | "
                    + $"{N(Mean("offense") / off0, 2)} | {N(Mean("toughness") / tough0, 2)} | {N(scores.Average() / (off0 * tough0), 2)} "
                    + $"({N(p10, 2)}–{N(p90, 2)}) | {N(kitsAtN.Average(k => k["bought"]!.GetValue<int>()), 1)} | "
                    + $"{N(rarityUnc, 1)}/{N(rarityRare, 1)}/{N(rarityEpic, 1)}/{N(namedN, 2)} |");

                // Набор для бота: герой с медианной оценкой в момент N.
                if (n is 3 or 5 or 8)
                {
                    double median = scores[scores.Count / 2];
                    int index = kitsAtN.FindIndex(k => Math.Abs(D(k["stats"]!["offense"]!) * D(k["stats"]!["toughness"]!) - median) < 1e-6 * median);
                    kits.Add(kitsAtN[Math.Max(index, 0)].DeepClone());
                }
            }

            sb.AppendLine($"| {build} | старт | 1 | {N(start.Equipped[EquipSlot.Weapon1]!.Damage, 1)} | 0 | {N(s0.Get(StatId.CritChance), 3)} | "
                + $"{N(s0.Get(StatId.AttackSpeed), 2)} | {N(s0.Get(StatId.MaxHealth), 0)} | {N(s0.Get(StatId.Armor), 1)} | 1 | 1 | 1 | 0 | — |");
        }

        sb.AppendLine();
        ClimbTable(model, sb, kits);
        sb.AppendLine("Наборы для бота (`kits.json`): стартовый и герой с медианной оценкой после 3, 5 и 8 заходов каждой сборки; "
            + "герой с медианной оценкой после победы на ступенях 3 и 5 в сценарии подъёма (`*_t3`, `*_t5`).");
        sb.AppendLine();
        foreach (JsonNode? k in kits)
        {
            JsonObject kit = k!.AsObject();
            string items = string.Join(", ", kit["items"]!.AsArray().Select(i =>
                $"{i!["slot"]}: {i["namedId"]?.GetValue<string>() ?? i["baseId"]!.GetValue<string>()} {i["rarity"]} "
                + $"[{string.Join(", ", i["affixes"]!.AsArray().Select(a => $"{a!["affixId"]} {N(D(a["value"]!), 3)}"))}]"));
            sb.AppendLine($"- `{kit["name"]}`: уровень {kit["heroLevel"]}, очки {kit["allocation"]!.ToJsonString()}; {items}");
        }

        sb.AppendLine();
        return new JsonObject
        {
            ["generatedBy"] = "tests/Balance/EconomyReport.cs (Balance_EconomyTables), BALANCE_KITS",
            ["kits"] = kits,
        };
    }

    /// <summary>
    /// Сценарий подъёма по ступеням (шаг 14, наборы «одет под ступень T» для бесконечного режима): ступень 1 — сценарий
    /// «В5, В8, победа» (<see cref="WavesClearedInRun"/>), на каждой следующей ступени t — поражение на волне 8, затем
    /// победа. Победа открывает ступень t + 1, по ней магазин выбирает уровень и пол редкости товаров. Набор `*_tT` —
    /// герой с медианной оценкой сразу после победы на ступени T.
    /// </summary>
    internal static IEnumerable<(int Tier, int WavesCleared)> ClimbRuns(int maxTier)
    {
        for (int run = 1; run <= 3; run++)
            yield return (1, WavesClearedInRun(run));
        for (int tier = 2; tier <= maxTier; tier++)
        {
            yield return (tier, 7);
            yield return (tier, 10);
        }
    }

    private static void ClimbTable(EconomyModel model, StringBuilder sb, JsonArray kits)
    {
        BalanceData d = model.Data;
        int full = d.Waves.Count;
        int maxTier = model.Tiers.MaxTier;
        sb.AppendLine("## Подъём по ступеням (наборы `*_t3`, `*_t5`)");
        sb.AppendLine();
        sb.AppendLine("Ступень 1 — сценарий «В5, В8, победа», на каждой следующей — поражение на В8, затем победа; победа открывает "
            + "следующую ступень (магазин — по высшей открытой). Те же правила героя, что выше. Строка — сразу после победы на ступени.");
        sb.AppendLine();
        sb.AppendLine("| Сборка | Ступень | Заходов | Уровень | Урон оружия | Здоровье | Броня | Атака × | Запас × | Оценка × (p10–p90) |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        foreach (Build build in Enum.GetValues<Build>())
        {
            var start = new HeroModel(d, build);
            StatBlock s0 = start.Stats();
            double off0 = start.Offense(start.Equipped, s0), tough0 = start.Toughness(s0);
            var snapshots = Enumerable.Range(1, maxTier).ToDictionary(t => t, _ => new List<JsonObject>());
            var runsAt = new Dictionary<int, int>();
            for (int seed = 0; seed < GearSeeds; seed++)
            {
                // Своё зерно: наборы n3/n5/n8 выше от этого расчёта не меняются.
                var rng = new Random(Seed * 37 + seed * 11 + (int)build);
                var hero = new HeroModel(d, build);
                int run = 0;
                foreach ((int tier, int waves) in ClimbRuns(maxTier))
                {
                    run++;
                    if (waves == full)
                        hero.ShopTier = Math.Min(tier + 1, maxTier);
                    hero.TakeRun(model.Run(tier, waves, rng), rng);
                    if (waves == full)
                    {
                        snapshots[tier].Add(Kit(hero, build, run, $"t{tier}"));
                        runsAt[tier] = run;
                    }
                }
            }

            for (int tier = 1; tier <= maxTier; tier++)
            {
                List<JsonObject> list = snapshots[tier];
                double Mean(string key) => list.Average(k => D(k["stats"]![key]!));
                var scores = list.Select(k => D(k["stats"]!["offense"]!) * D(k["stats"]!["toughness"]!)).OrderBy(x => x).ToList();
                double p10 = scores[(int)(0.1 * (scores.Count - 1))] / (off0 * tough0);
                double p90 = scores[(int)(0.9 * (scores.Count - 1))] / (off0 * tough0);
                sb.AppendLine($"| {build} | {tier} | {runsAt[tier]} | {N(Mean("level"), 1)} | {N(Mean("weaponDamage"), 1)} | "
                    + $"{N(Mean("maxHealth"), 0)} | {N(Mean("armor"), 1)} | {N(Mean("offense") / off0, 2)} | "
                    + $"{N(Mean("toughness") / tough0, 2)} | {N(scores.Average() / (off0 * tough0), 2)} ({N(p10, 2)}–{N(p90, 2)}) |");
                if (tier is 3 or 5)
                {
                    double median = scores[scores.Count / 2];
                    int index = list.FindIndex(k => Math.Abs(D(k["stats"]!["offense"]!) * D(k["stats"]!["toughness"]!) - median) < 1e-6 * median);
                    kits.Add(list[Math.Max(index, 0)].DeepClone());
                }
            }
        }

        sb.AppendLine();
    }

    // ---------- Бесконечный режим (шаг 14) ----------

    private const int EndlessSeeds = 500;
    private static readonly int[] EndlessDepths = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 15, 18, 20, 24, 25, 28, 30, 35, 40];
    private static readonly int[] EndlessCheckpoints = [5, 10, 20, 30];
    private const int EndlessMaxDepth = 60;

    /// <summary>
    /// Доля урона «здоровье комнаты × давление / атака» (см. <see cref="EndlessSurvival"/>), которая доходит до героя,
    /// по сборке. Подобрана по замеру бота <c>combat_bot.gd --mode=endless</c> на правилах до правки (README,
    /// раздел «Бесконечный режим»): сумма измеренного урона по комнатам без босса, делённая на сумму расчётного,
    /// у всех наборов сборки. Внутри сборки у наборов она одна и та же с точностью до 1,5 раза. У мечника (стиль
    /// stand) она в 15–20 раз больше, чем у лука и посоха (kite): он стоит в толпе.
    /// </summary>
    private static double EndlessLoadFactor(Build build) => build switch
    {
        Build.Melee => 0.43,
        Build.Bow => 0.025,
        _ => 0.02,
    };

    /// <summary>
    /// Во сколько раз комната босса тяжелее расчёта по давлению: площадные удары, рывки и призыв в давление не входят.
    /// По тому же замеру — у лука и посоха около двух (урон комнат босса, делённый на расчётный, к тому же отношению
    /// обычных комнат).
    /// </summary>
    private const double EndlessBossRoomFactor = 2;

    private static string ShortName(string enemyId) => enemyId switch
    {
        "skeleton_minion" => "мл",
        "skeleton_warrior" => "вн",
        "skeleton_archer" => "лк",
        "skeleton_mage" => "мг",
        "elite_warrior" => "эл",
        "skeleton_boss" => "бс",
        _ => enemyId,
    };

    /// <summary>Средняя комната глубины по <see cref="EndlessSeeds"/> зёрнам.</summary>
    private sealed record EndlessRoomMean(int Depth, int Tier, float HealthMul, float DamageMul, int Budget, double Count,
        IReadOnlyDictionary<string, double> Enemies, double Health, double Pressure, double Experience, double Gold,
        double Items, double Potions, int ItemLevel, bool IsBoss);

    private static List<EndlessRoomMean> EndlessMeans(EconomyModel model, EndlessRules rules)
    {
        var means = new List<EndlessRoomMean>();
        for (int depth = 1; depth <= EndlessMaxDepth; depth++)
        {
            var encounterRng = new Random(Seed + depth);
            var lootRng = new Random(Seed * 3 + depth);
            var enemies = new Dictionary<string, double>(StringComparer.Ordinal);
            double count = 0, health = 0, pressure = 0, xp = 0, gold = 0, items = 0, potions = 0;
            for (int i = 0; i < EndlessSeeds; i++)
            {
                EndlessRoomReward r = model.EndlessRoom(rules, depth, encounterRng, lootRng);
                foreach ((string id, int n) in r.Enemies)
                    enemies[id] = enemies.GetValueOrDefault(id) + n;
                count += r.Count;
                health += r.EnemyHealth;
                pressure += r.EnemyPressure;
                xp += r.Experience;
                gold += r.Gold;
                items += r.Items.Count;
                potions += r.HealthPotions;
            }

            TierSpec tier = rules.TierAt(depth);
            means.Add(new EndlessRoomMean(depth, rules.TierNumberAt(depth), tier.EnemyHealthMultiplier, tier.EnemyDamageMultiplier,
                rules.BudgetAt(depth), count / EndlessSeeds, enemies.ToDictionary(p => p.Key, p => p.Value / EndlessSeeds),
                health / EndlessSeeds, pressure / EndlessSeeds, xp / EndlessSeeds, gold / EndlessSeeds, items / EndlessSeeds,
                potions / EndlessSeeds, rules.ItemLevelAt(depth), rules.IsBossRoom(depth)));
        }

        return means;
    }

    /// <summary>
    /// Оценка глубины смерти набора без движка. Нагрузка комнаты в долях запаса героя —
    /// <c>k × здоровье врагов × давление врагов / (атака × запас)</c>: здоровье / атака — время боя, давление × время —
    /// урон, запас (здоровье с бронёй) — сколько герой выдерживает. Коэффициент <c>k</c> (<see cref="EndlessLoadFactor"/>)
    /// подобран по боту. Между комнатами запас пополняется на долю восстановления уровня и на зелья комнаты
    /// (каждое — доля зелья, все подобраны, не выше полного). Возвращает глубину смерти или 0 — дожил до предела.
    /// </summary>
    private static int EndlessSurvival(IReadOnlyList<EndlessRoomMean> means, double offense, double toughness, double k,
        double heal, double potionFraction)
    {
        double pool = 1;
        foreach (EndlessRoomMean room in means)
        {
            double boss = room.IsBoss ? EndlessBossRoomFactor : 1;
            pool -= boss * k * room.Health * room.Pressure / (offense * toughness);
            if (pool <= 0)
                return room.Depth;
            pool = Math.Min(1, pool + heal + room.Potions * potionFraction);
        }

        return 0;
    }

    private static void EndlessTables(EconomyModel model, StringBuilder sb, JsonArray kits)
    {
        BalanceData d = model.Data;
        EndlessRules rules = d.Endless;
        EndlessRulesSpec spec = d.EndlessSpec;
        List<EndlessRoomMean> means = EndlessMeans(model, rules);

        sb.AppendLine("## Бесконечный режим: комната по глубине");
        sb.AppendLine();
        sb.AppendLine($"Правила `{d.EndlessSpec.Enemies.Count}` врагов: " + string.Join(", ", spec.Enemies.Select(e =>
            $"{ShortName(e.EnemyId)} — цена {e.Cost}, с глубины {e.MinDepth}, {e.Role}")) + ". "
            + $"Бюджет {spec.FirstRoomBudget} + {spec.BudgetPerRoom} за комнату, потолок {spec.MaxEnemiesPerRoom} врагов, босс каждые "
            + $"{spec.BossPeriod}, элита с глубины {spec.EliteFromDepth}, {spec.RoomsPerTier} комнат на ступень, за последней ступенью "
            + $"здоровье × {N(spec.HealthGrowthPastLastTier, 3)}, урон × {N(spec.DamageGrowthPastLastTier, 3)} за комнату.");
        sb.AppendLine();
        sb.AppendLine($"Среднее по {EndlessSeeds} зёрнам состава (`EndlessRules.EncounterAt`). Здоровье и давление врагов — с множителями "
            + "глубины; давление — урон удара / (замах + перезарядка), без рывков, площадных ударов и призыва. Опыт и золото — по "
            + "ступени глубины, как в игре; призванные боссом — без добычи.");
        sb.AppendLine();
        sb.AppendLine("| Глубина | Ступень | Здоровье × | Урон × | Бюджет | Врагов | Состав | Здоровье врагов | Давление, урон/с | Опыт | Золото | Предметов (ур.) | Зелий |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (int depth in EndlessDepths)
        {
            EndlessRoomMean m = means[depth - 1];
            string comp = string.Join(" ", m.Enemies.OrderBy(p => spec.Enemies.ToList().FindIndex(e => e.EnemyId == p.Key))
                .Select(p => $"{ShortName(p.Key)} {N(p.Value, 1)}"));
            sb.AppendLine($"| {depth}{(m.IsBoss ? " (босс)" : "")} | {m.Tier} | "
                + $"{N(m.HealthMul, 2)} | {N(m.DamageMul, 2)} | {m.Budget} | {N(m.Count, 1)} | {comp} | {N(m.Health, 0)} | {N(m.Pressure, 1)} | "
                + $"{N(m.Experience, 0)} | {N(m.Gold, 0)} | {N(m.Items, 2)} ({m.ItemLevel}) | {N(m.Potions, 2)} |");
        }

        sb.AppendLine();
        sb.AppendLine("### Накоплено к глубине");
        sb.AppendLine();
        sb.AppendLine($"Пройдены комнаты 1…N, всё выпавшее подобрано. Для сравнения: полный заход арены на ступени 1 — опыт "
            + $"{model.Experience(1, d.Waves.Count)}, на ступени 5 — {model.Experience(5, d.Waves.Count)}. Уровень — нового героя с уровня 1.");
        sb.AppendLine();
        sb.AppendLine("| Глубина | Опыт | Уровень нового героя | Золото | Предметов | Зелий |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (int depth in EndlessCheckpoints)
        {
            var upTo = means.Take(depth).ToList();
            var level = new HeroLevel(d.Profile.Levels);
            level.AddExperience((int)Math.Round(upTo.Sum(m => m.Experience)));
            sb.AppendLine($"| {depth} | {N(upTo.Sum(m => m.Experience), 0)} | {level.Level} | {N(upTo.Sum(m => m.Gold), 0)} | "
                + $"{N(upTo.Sum(m => m.Items), 1)} | {N(upTo.Sum(m => m.Potions), 1)} |");
        }

        sb.AppendLine();
        sb.AppendLine("### Оценка глубины смерти наборов");
        sb.AppendLine();
        sb.AppendLine("Нагрузка комнаты в долях запаса героя — k × здоровье врагов × давление / (атака × запас): атака и запас — те же, "
            + $"что в оценке экипировки. Между комнатами + {N(d.EndlessIntermissionHealFraction, 2)} запаса и зелья комнаты по "
            + $"{N(d.HealthPotionFraction, 2)}. k по сборке (меч / лук / посох) — {N(EndlessLoadFactor(Build.Melee), 2)} / "
            + $"{N(EndlessLoadFactor(Build.Bow), 3)} / {N(EndlessLoadFactor(Build.Staff), 3)}, подобран по боту; комната босса — "
            + $"× {N(EndlessBossRoomFactor, 1)}. "
            + $"Дополнительные жизни не учтены. «—» — дожил до глубины {EndlessMaxDepth}.");
        sb.AppendLine();
        sb.AppendLine("| Набор | Атака | Запас | Глубина смерти (оценка) |");
        sb.AppendLine("|---|---|---|---|");
        foreach (JsonNode? node in kits)
        {
            JsonObject kit = node!.AsObject();
            Build build = Enum.Parse<Build>(kit["build"]!.GetValue<string>());
            double offense = D(kit["stats"]!["offense"]!), toughness = D(kit["stats"]!["toughness"]!);
            int death = EndlessSurvival(means, offense, toughness, EndlessLoadFactor(build), d.EndlessIntermissionHealFraction,
                d.HealthPotionFraction);
            sb.AppendLine($"| `{kit["name"]}` | {N(offense, 1)} | {N(toughness, 0)} | {(death == 0 ? "—" : death.ToString(Ru))} |");
        }

        sb.AppendLine();
    }

    private static JsonObject Kit(HeroModel hero, Build build, int runs, string? suffix = null)
    {
        StatBlock st = hero.Stats();
        var allocation = new JsonObject();
        foreach ((StatId id, int points) in hero.Level.Allocated.OrderBy(p => p.Key))
        {
            if (points > 0)
                allocation[id.ToString()] = points;
        }

        var items = new JsonArray();
        foreach ((EquipSlot slot, ItemInstance? item) in hero.Equipped)
        {
            if (item == null)
                continue;
            items.Add(new JsonObject
            {
                ["slot"] = slot.ToString(),
                ["baseId"] = item.Base.Id,
                ["level"] = item.Level,
                ["rarity"] = item.Rarity.ToString(),
                ["namedId"] = item.NamedId,
                ["affixes"] = new JsonArray(item.Affixes.Select(a => (JsonNode)new JsonObject
                {
                    ["affixId"] = a.AffixId,
                    // Значение на уровне предмета. Именной бот строит заново через NamedItemSpec.Create(уровень), значения справочные.
                    ["value"] = a.Value,
                }).ToArray()),
            });
        }

        string weapon = build switch
        {
            Build.Melee => "sword",
            Build.Bow => "bow",
            _ => "staff",
        };
        return new JsonObject
        {
            ["name"] = $"{weapon}_{suffix ?? (runs == 0 ? "start" : "n" + runs)}",
            ["build"] = build.ToString(),
            ["runs"] = runs,
            ["heroLevel"] = hero.Level.Level,
            ["allocation"] = allocation,
            ["bought"] = hero.Bought,
            ["items"] = items,
            ["stats"] = new JsonObject
            {
                ["level"] = hero.Level.Level,
                ["weaponDamage"] = hero.Equipped[EquipSlot.Weapon1]?.Damage ?? 0f,
                ["power"] = st.Get(Game.Core.Combat.DamageCalculator.PowerStat(hero.WeaponType)),
                ["crit"] = st.Get(StatId.CritChance),
                ["attackSpeed"] = st.Get(StatId.AttackSpeed),
                ["maxHealth"] = st.Get(StatId.MaxHealth),
                ["armor"] = st.Get(StatId.Armor),
                ["offense"] = hero.Offense(hero.Equipped, st),
                ["toughness"] = hero.Toughness(st),
            },
        };
    }

    private static double Sd(IReadOnlyCollection<double> xs)
    {
        double m = xs.Average();
        return Math.Sqrt(xs.Sum(x => (x - m) * (x - m)) / Math.Max(1, xs.Count - 1));
    }

    private static double D(JsonNode node) => double.Parse(node.ToJsonString(), CultureInfo.InvariantCulture);

    private static string N(double value, int digits) => value.ToString("F" + digits, Ru);
}
