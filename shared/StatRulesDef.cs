using System.Collections.Generic;
using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Как производные характеристики считаются из основных: набор правил для героя или для врагов.
/// Экземпляры лежат в data/stats/. В Core уходит через <see cref="ToSpec"/> как <see cref="StatRules"/>.
/// </summary>
[GlobalClass]
public partial class StatRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>По одному правилу на производную. Не указанная производная получает базу 0 без связи.</summary>
    // Godot.Collections.Array<T> — массив движка: его умеет хранить .tres. Для C# выглядит как обычный список.
    [Export] public Godot.Collections.Array<DerivedStatRuleDef> Rules { get; set; } = new();

    /// <summary>
    /// Запись для Core. Неверные правила (пустой элемент, основная вместо производной, повтор,
    /// связь не с основной) пропускаются с ошибкой в журнале: остальные правила работают.
    /// </summary>
    public StatRules ToSpec()
    {
        var derived = new Dictionary<StatId, DerivedStatRule>();
        foreach (DerivedStatRuleDef? rule in Rules)
        {
            if (rule == null)
            {
                GD.PushError($"{ResourcePath}: пустой элемент в Rules, пропущен.");
                continue;
            }
            if (!rule.Stat.IsDerived())
            {
                GD.PushError($"{ResourcePath}: {rule.Stat} не производная характеристика, правило пропущено.");
                continue;
            }
            if (derived.ContainsKey(rule.Stat))
            {
                GD.PushError($"{ResourcePath}: второе правило для {rule.Stat}, пропущено.");
                continue;
            }

            // (StatId)0 — «связи нет». StatId? — как std::optional<StatId>: null значит «нет значения».
            StatId? primary = rule.Primary == 0 ? null : rule.Primary;
            if (primary is { } p && !p.IsPrimary())
            {
                GD.PushError($"{ResourcePath}: {rule.Stat} связана с {p}, а связь возможна только с основной. Правило пропущено.");
                continue;
            }

            derived[rule.Stat] = new DerivedStatRule(rule.Base, primary, rule.PerPoint);
        }

        return new StatRules(derived);
    }
}
