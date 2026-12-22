using System.Collections.Generic;
using Game.Core.Items;
using Godot;

namespace Game.Items;

/// <summary>
/// Таблица добычи одного вида монстра: золото, шансы зелий, усиления и предмета, веса усилений и редкостей
/// (DESIGN.md, 8). Экземпляры лежат в data/loot/. В Core уходит через <see cref="ToSpec"/> как
/// <see cref="LootTableSpec"/>, бросает её <see cref="LootRoller"/>. Во время игры только читается.
/// Веса заданы отдельными полями, а не словарём: так их проще править в инспекторе.
/// Уровня предмета и длительности усиления здесь нет: уровень — ступень сложности, длительность задаёт тот, кто применяет усиление.
/// Опыт за убийство (<see cref="Experience"/>) лежит здесь же: он тоже «что даёт этот вид монстра», а карта
/// <see cref="LootTableMapDef"/> уже связывает врага с таблицей. В <see cref="LootTableSpec"/> опыт не попадает:
/// бросок добычи его не касается, его читает <see cref="LootController.ExperienceFor"/>.
/// </summary>
[GlobalClass]
public partial class LootTableDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>
    /// Опыт героя за убийство такого монстра, не меньше 0. ЧЕРНОВИК: обычный 10, элитный 50, босс 200 при стоимости
    /// первого уровня 100 (data/progression/level_rules.tres): первый уровень — примерно за 10 обычных врагов.
    /// </summary>
    [Export] public int Experience { get; set; }

    [ExportGroup("Золото")]
    [Export] public int GoldMin { get; set; }

    /// <summary>Наибольшее золото, включительно.</summary>
    [Export] public int GoldMax { get; set; }

    // PropertyHint.Range — подсказка инспектору: ползунок от 0 до 1 с шагом 0,001. На загрузку из .tres не влияет.
    [ExportGroup("Зелья")]
    [Export(PropertyHint.Range, "0,1,0.001")] public float HealthPotionChance { get; set; }
    [Export(PropertyHint.Range, "0,1,0.001")] public float ManaPotionChance { get; set; }

    [ExportGroup("Усиление")]
    [Export(PropertyHint.Range, "0,1,0.001")] public float BuffChance { get; set; }

    /// <summary>Вес двойного урона среди усилений.</summary>
    [Export] public float DoubleDamageWeight { get; set; } = 1f;

    /// <summary>Вес ускорения среди усилений.</summary>
    [Export] public float SpeedWeight { get; set; } = 1f;

    [ExportGroup("Предмет")]
    [Export(PropertyHint.Range, "0,1,0.001")] public float ItemChance { get; set; }
    [Export] public float CommonWeight { get; set; } = 1f;
    [Export] public float UncommonWeight { get; set; }
    [Export] public float RareWeight { get; set; }
    [Export] public float EpicWeight { get; set; }

    /// <summary>
    /// Шанс именного предмета, в [0, 1] (DESIGN.md, 9: только с босса, с небольшим шансом). Бросается отдельно:
    /// именной падает в дополнение к обычному предмету. 0 — именной не выпадает. ЧЕРНОВИК: у босса 0,1, у остальных 0.
    /// </summary>
    [ExportGroup("Именной предмет")]
    [Export(PropertyHint.Range, "0,1,0.001")] public float NamedChance { get; set; }

    /// <summary>Запись для Core. Неверные числа дают исключение конструктора <see cref="LootTableSpec"/>.</summary>
    public LootTableSpec ToSpec() => new(
        GoldMin,
        GoldMax,
        HealthPotionChance,
        ManaPotionChance,
        BuffChance,
        new Dictionary<BuffKind, float>
        {
            [BuffKind.DoubleDamage] = DoubleDamageWeight,
            [BuffKind.Speed] = SpeedWeight,
        },
        ItemChance,
        new Dictionary<Rarity, float>
        {
            [Rarity.Common] = CommonWeight,
            [Rarity.Uncommon] = UncommonWeight,
            [Rarity.Rare] = RareWeight,
            [Rarity.Epic] = EpicWeight,
        },
        NamedChance);
}
