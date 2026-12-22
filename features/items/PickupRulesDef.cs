using Godot;

namespace Game.Items;

/// <summary>
/// Числа подбора на арене: притяжение монет, сила зелий, разброс и время жизни лежащих объектов.
/// Экземпляр — data/loot/pickup_rules.tres. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class PickupRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>С какого расстояния до героя (по горизонтали, м) монета летит к нему.</summary>
    [ExportGroup("Монеты")]
    [Export] public float CoinAttractRadius { get; set; } = 4f;

    /// <summary>Скорость полёта монеты к герою, м/с.</summary>
    [Export] public float CoinAttractSpeed { get; set; } = 10f;

    /// <summary>Сколько монет самое большее выпадает из одного врага; золото делится между ними.</summary>
    [Export] public int MaxCoinsPerDrop { get; set; } = 5;

    /// <summary>Доля максимума здоровья, которую лечит зелье здоровья (DESIGN.md, 8: 25%).</summary>
    [ExportGroup("Зелья")]
    [Export(PropertyHint.Range, "0,1,0.01")] public float HealthPotionFraction { get; set; } = 0.25f;

    /// <summary>Доля максимума маны, которую возвращает зелье маны. ЧЕРНОВИК.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float ManaPotionFraction { get; set; } = 0.25f;

    /// <summary>Радиус круга (м), по которому раскладываются объекты одного выпадения, чтобы не накладывались.</summary>
    [ExportGroup("Лежащие объекты")]
    [Export] public float ScatterRadius { get; set; } = 0.9f;

    /// <summary>Сколько секунд объект лежит на арене до исчезновения; 0 — не исчезает. ЧЕРНОВИК: 0.</summary>
    [Export] public float Lifetime { get; set; }
}
