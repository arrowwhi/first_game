using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Progression;
using Godot;

namespace Game.Shared;

/// <summary>
/// Параметры одной ступени сложности (DESIGN.md, 9): множители монстров, множитель опыта и веса редкостей добычи.
/// Вложенный подресурс <see cref="DifficultyRulesDef"/>, своего файла и Id не имеет: ступень определяется
/// местом в списке. В Core уходит через <see cref="ToSpec"/> как <see cref="TierSpec"/>.
/// Веса заданы отдельными полями, а не словарём: так их проще править в инспекторе.
/// </summary>
[GlobalClass]
public partial class TierDef : Resource
{
    /// <summary>Множитель здоровья монстров. Больше нуля.</summary>
    [Export] public float EnemyHealthMultiplier { get; set; } = 1f;

    /// <summary>Множитель урона монстров. Больше нуля.</summary>
    [Export] public float EnemyDamageMultiplier { get; set; } = 1f;

    /// <summary>Множитель опыта за убийство монстра (опыт из таблицы добычи врага). Больше нуля.</summary>
    [Export] public float ExperienceMultiplier { get; set; } = 1f;

    [ExportGroup("Веса редкостей добычи")]
    [Export] public float CommonWeight { get; set; } = 1f;
    [Export] public float UncommonWeight { get; set; }
    [Export] public float RareWeight { get; set; }
    [Export] public float EpicWeight { get; set; }

    /// <summary>Запись для Core. Неверные числа дают исключение конструктора <see cref="TierSpec"/>.</summary>
    public TierSpec ToSpec() => new(
        EnemyHealthMultiplier,
        EnemyDamageMultiplier,
        new Dictionary<Rarity, float>
        {
            [Rarity.Common] = CommonWeight,
            [Rarity.Uncommon] = UncommonWeight,
            [Rarity.Rare] = RareWeight,
            [Rarity.Epic] = EpicWeight,
        },
        ExperienceMultiplier);
}
