using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Progression;
using Godot;

namespace Game.Shared;

/// <summary>
/// Числа магазина (DESIGN.md, 9): сколько предметов в ассортименте и с какими весами выпадают редкости.
/// Экземпляр лежит в data/progression/. В Core уходит через <see cref="ToSpec"/> как <see cref="ShopRules"/>.
/// Лежит в shared/ по той же причине, что <see cref="PriceRulesDef"/>: его включает <see cref="ProfileRulesDef"/>.
/// Веса заданы отдельными полями, а не словарём: так их проще править в инспекторе, как в <see cref="TierDef"/>.
/// </summary>
[GlobalClass]
public partial class ShopRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Сколько предметов в ассортименте после обновления. Не меньше 1.</summary>
    [Export] public int StockSize { get; set; } = 1;

    [ExportGroup("Веса редкостей ассортимента")]
    [Export] public float CommonWeight { get; set; } = 1f;
    [Export] public float UncommonWeight { get; set; }
    [Export] public float RareWeight { get; set; }
    [Export] public float EpicWeight { get; set; }

    /// <summary>Запись для Core. Неверные числа дают исключение конструктора <see cref="ShopRules"/>.</summary>
    public ShopRules ToSpec() => new(
        StockSize,
        new Dictionary<Rarity, float>
        {
            [Rarity.Common] = CommonWeight,
            [Rarity.Uncommon] = UncommonWeight,
            [Rarity.Rare] = RareWeight,
            [Rarity.Epic] = EpicWeight,
        });
}
