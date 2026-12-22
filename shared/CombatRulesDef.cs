using Game.Core.Combat;
using Godot;

namespace Game.Shared;

/// <summary>
/// Числа формулы урона: константа брони и множитель крита. Экземпляр лежит в data/stats/.
/// В Core уходит через <see cref="ToSpec"/> как <see cref="CombatRules"/>.
/// </summary>
[GlobalClass]
public partial class CombatRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Броня, при которой урон уменьшается вдвое. Больше нуля.</summary>
    [Export] public float ArmorConstant { get; set; } = 100f;

    /// <summary>Во сколько раз критический удар сильнее обычного. Не меньше 1.</summary>
    [Export] public float CritMultiplier { get; set; } = 2f;

    /// <summary>Запись для Core. Неверные числа дают исключение конструктора <see cref="CombatRules"/>.</summary>
    public CombatRules ToSpec() => new(ArmorConstant, CritMultiplier);
}
