using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Правило одной производной характеристики: <c>Base + PerPoint × итог Primary</c>.
/// Вложенный подресурс <see cref="StatRulesDef"/>, своего файла не имеет. В Core уходит как <see cref="DerivedStatRule"/>.
/// </summary>
[GlobalClass]
public partial class DerivedStatRuleDef : Resource
{
    /// <summary>Какую производную описывает правило. В .tres хранится числом <see cref="StatId"/>.</summary>
    [Export] public StatId Stat { get; set; } = StatId.MaxHealth;

    /// <summary>Постоянная часть базы.</summary>
    [Export] public float Base { get; set; }

    /// <summary>
    /// От какой основной зависит база; 0 («Нет») — база постоянна. Подсказка редактора перечисляет только
    /// основные: связь с производной StatRules всё равно отвергнет.
    /// </summary>
    [Export(PropertyHint.Enum, "Нет:0,Strength:1,Agility:2,Intelligence:3,Endurance:4")]
    public StatId Primary { get; set; }

    /// <summary>Прибавка к базе за единицу итога основной.</summary>
    [Export] public float PerPoint { get; set; }
}
