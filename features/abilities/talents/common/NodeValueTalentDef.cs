using System.Collections.Generic;
using Game.Core.Talents;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Узел меняет число другого узла той же ветки: «Длинная рука» — радиус кругового удара, «Ураган» — на котором взмахе
/// он бьёт. Новый такой узел — только данные, без кода.
/// </summary>
[GlobalClass]
public partial class NodeValueTalentDef : RunTalentEffectDef
{
    /// <summary>Id узла, чьё число меняется. У него должен быть эффект.</summary>
    [Export] public string TargetNode { get; set; } = "";

    /// <summary>Имя меняемого числа в том узле.</summary>
    [Export] public string TargetValue { get; set; } = "";

    /// <summary>Доля (1), прибавка (2) или замена (3). В .tres хранится числом.</summary>
    [Export] public TalentValueChange Change { get; set; } = TalentValueChange.Scale;

    /// <summary>Имя числа этого узла: на сколько меняется.</summary>
    [Export] public string ValueName { get; set; } = "";

    public override IReadOnlyList<string> RequiredValues => [ValueName];

    public override TalentEffect CreateEffect() => new NodeValueTalentEffect(this);
}
