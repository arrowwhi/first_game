using System;
using Game.Core.Items;
using Game.Core.Progression;
using Godot;

namespace Game.Shared;

/// <summary>
/// Правила профиля героя одним ресурсом: характеристики, уровни, ступени сложности и вместимость рюкзака.
/// Экземпляр лежит в data/progression/. В Core уходит через <see cref="ToSpec"/> как <see cref="ProfileRules"/>.
/// Читает его автозагрузка <c>Session</c>: из этих правил она создаёт новый профиль и восстанавливает сохранение.
/// </summary>
[GlobalClass]
public partial class ProfileRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Правила производных героя. Тот же файл, что у героя в <c>HeroDef.StatRules</c>.</summary>
    [Export] public StatRulesDef? Stats { get; set; }

    [Export] public LevelRulesDef? Levels { get; set; }

    [Export] public DifficultyRulesDef? Difficulty { get; set; }

    /// <summary>Ячеек в рюкзаке. Не меньше 1.</summary>
    [Export] public int BackpackCapacity { get; set; } = Backpack.DefaultCapacity;

    /// <summary>
    /// Запись для Core. Вложенные ресурсы переводятся своими <c>ToSpec()</c> при каждом вызове.
    /// </summary>
    /// <exception cref="InvalidOperationException">Не задан один из вложенных ресурсов.</exception>
    /// <exception cref="ArgumentException">Неверные числа (из конструкторов Core).</exception>
    public ProfileRules ToSpec()
    {
        if (Stats == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Stats.");
        if (Levels == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Levels.");
        if (Difficulty == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Difficulty.");

        return new ProfileRules(Stats.ToSpec(), Levels.ToSpec(), Difficulty.ToSpec(), BackpackCapacity);
    }
}
