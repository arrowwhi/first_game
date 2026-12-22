using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>
/// Стартовые числа героя: базы четырёх основных характеристик и правила производных.
/// Экземпляр лежит в data/heroes/, герой получает его через поле _def. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class HeroDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    [ExportGroup("Основные характеристики")]
    [Export] public float Strength { get; set; }
    [Export] public float Agility { get; set; }
    [Export] public float Intelligence { get; set; }
    [Export] public float Endurance { get; set; }

    /// <summary>Как производные считаются из основных.</summary>
    [ExportGroup("")]
    [Export] public StatRulesDef? StatRules { get; set; }
}
