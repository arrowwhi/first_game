using Godot;

namespace Game.Shared;

/// <summary>
/// Общие числа дерева талантов (DESIGN.md, 6.7), одинаковые у всех классов. Экземпляр один —
/// data/talents/talent_rules.tres, на него ссылается каждое дерево (<see cref="TalentTreeDef.Rules"/>).
/// </summary>
[GlobalClass]
public partial class TalentRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Сколько очков в ветке открывают её ключевой узел (ЧЕРНОВИК: 5).</summary>
    [Export] public int KeystoneBranchPoints { get; set; } = 5;

    /// <summary>Сколько опыта захода до множителя ступени даёт одно временное очко (ЧЕРНОВИК: 350).</summary>
    [Export] public int RunExperiencePerPoint { get; set; } = 350;
}
