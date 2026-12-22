using System.Linq;
using Game.Core.Abilities;
using Godot;
using Godot.Collections;

namespace Game.Abilities;

/// <summary>
/// Набор способностей захода: явный список, а не сканирование папки (CLAUDE.md, «Данные», п. 5).
/// Порядок важен: от него зависит, какое предложение даст выборка при одном зерне.
/// Экземпляр — data/abilities/ability_pool.tres. В Core уходит через <see cref="ToPool"/>.
/// </summary>
[GlobalClass]
public partial class AbilityPoolDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Способности набора по порядку.</summary>
    [Export] public Array<AbilityDef> Abilities { get; set; } = new();

    /// <summary>Набор для правил выбора. Пустые элементы пропускаются; неверные данные — исключение AbilityPool.</summary>
    // Where/Select — LINQ: ленивый фильтр и преобразование последовательности, как std::views::filter | transform.
    public AbilityPool ToPool() => new(Abilities.Where(def => def != null).Select(def => def.ToSpec()));
}
