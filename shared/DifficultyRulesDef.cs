using System;
using Game.Core.Progression;
using Godot;

namespace Game.Shared;

/// <summary>
/// Ступени сложности (DESIGN.md, 9): список <see cref="TierDef"/> по порядку, первый элемент — ступень 1.
/// Экземпляр лежит в data/difficulty/. В Core уходит через <see cref="ToSpec"/> как <see cref="DifficultyRules"/>.
/// Лежит в shared/: ступени нужны заходу (множители, уровень добычи) и лагерю (выбор ступени).
/// </summary>
[GlobalClass]
public partial class DifficultyRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Ступени по порядку, начиная со ступени 1. Не пустой, без пустых элементов.</summary>
    [Export] public Godot.Collections.Array<TierDef> Tiers { get; set; } = new();

    /// <summary>
    /// Запись для Core. Пустой элемент — исключение, а не пропуск: пропуск сдвинул бы номера следующих ступеней.
    /// </summary>
    /// <exception cref="InvalidOperationException">В <see cref="Tiers"/> пустой элемент.</exception>
    /// <exception cref="ArgumentException">Список пуст или числа ступени неверны (из конструкторов Core).</exception>
    public DifficultyRules ToSpec()
    {
        var tiers = new TierSpec[Tiers.Count];
        for (int i = 0; i < Tiers.Count; i++)
        {
            TierDef? tier = Tiers[i];
            if (tier == null)
                throw new InvalidOperationException($"{ResourcePath}: пустой элемент {i} в Tiers.");
            tiers[i] = tier.ToSpec();
        }

        return new DifficultyRules(tiers);
    }
}
