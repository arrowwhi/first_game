using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Progression;
using Godot;

namespace Game.Shared;

/// <summary>
/// Цены магазина (DESIGN.md, 9): цена обычного предмета уровня 1, рост за уровень, множители редкостей и доля продажи.
/// Экземпляр лежит в data/progression/. В Core уходит через <see cref="ToSpec"/> как <see cref="PriceRules"/>,
/// формула — там же. Лежит в shared/, рядом с <see cref="ProfileRulesDef"/>, который его включает:
/// цены нужны профилю (магазин — часть профиля) и экрану магазина в лагере.
/// Множители заданы отдельными полями, а не словарём: так их проще править в инспекторе, как веса в <see cref="TierDef"/>.
/// </summary>
[GlobalClass]
public partial class PriceRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Цена обычного предмета уровня 1. Не меньше нуля.</summary>
    [Export] public int BasePrice { get; set; } = 100;

    /// <summary>Рост цены за уровень: 0,25 = +25% за каждый уровень сверх первого. Не меньше нуля.</summary>
    [Export] public float LevelGrowth { get; set; }

    /// <summary>Доля цены покупки, за которую предмет продаётся. В [0, 1].</summary>
    [Export] public float SellFraction { get; set; }

    [ExportGroup("Множители редкостей")]
    [Export] public float CommonMultiplier { get; set; } = 1f;
    [Export] public float UncommonMultiplier { get; set; } = 1f;
    [Export] public float RareMultiplier { get; set; } = 1f;
    [Export] public float EpicMultiplier { get; set; } = 1f;

    /// <summary>Запись для Core. Неверные числа дают исключение конструктора <see cref="PriceRules"/>.</summary>
    public PriceRules ToSpec() => new(
        BasePrice,
        LevelGrowth,
        new Dictionary<Rarity, float>
        {
            [Rarity.Common] = CommonMultiplier,
            [Rarity.Uncommon] = UncommonMultiplier,
            [Rarity.Rare] = RareMultiplier,
            [Rarity.Epic] = EpicMultiplier,
        },
        SellFraction);
}
