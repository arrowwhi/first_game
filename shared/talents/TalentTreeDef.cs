using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Talents;
using Godot;

namespace Game.Shared;

/// <summary>
/// Дерево талантов класса (DESIGN.md, 6.7): ветки и общие числа. Экземпляры — data/talents/&lt;класс&gt;_talents.tres,
/// ссылается на дерево его класс (<see cref="HeroClassDef.Talents"/>). Id класса в дереве нет: его даёт класс
/// в <see cref="ToSpec"/>, поэтому копия класса из админки работает с деревом исходного.
/// </summary>
[GlobalClass]
public partial class TalentTreeDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Порог ключевого узла и цена временного очка в опыте; файл общий для всех деревьев.</summary>
    [Export] public TalentRulesDef? Rules { get; set; }

    /// <summary>Ветки в порядке показа.</summary>
    [Export] public Godot.Collections.Array<TalentBranchDef> Branches { get; set; } = new();

    /// <summary>Есть ли узлы, которые в бою ничего не делают: тогда лагерь и панель захода показывают пометку.</summary>
    public bool HasNodesWithoutEffect => Branches.Any(branch => branch != null && branch.Nodes.Any(node => node.Effect == null));

    /// <summary>Запись для Core.</summary>
    /// <param name="heroClass">Id класса, которому принадлежит дерево.</param>
    /// <exception cref="InvalidOperationException">Не заданы правила или ветка в списке пустая.</exception>
    /// <exception cref="ArgumentException">Неверные данные (из конструкторов Core).</exception>
    public TalentTreeSpec ToSpec(string heroClass)
    {
        if (Rules == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Rules.");
        var branches = new List<TalentBranchSpec>();
        foreach (TalentBranchDef branch in Branches)
        {
            if (branch == null)
                throw new InvalidOperationException($"{ResourcePath}: пустой элемент в Branches.");
            branches.Add(branch.ToSpec());
        }

        return new TalentTreeSpec(heroClass, branches, Rules.KeystoneBranchPoints, Rules.RunExperiencePerPoint);
    }
}
