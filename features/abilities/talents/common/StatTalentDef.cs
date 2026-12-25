using System.Collections.Generic;
using Game.Core.Stats;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Узел — прибавка к характеристике героя. Новый такой узел — только данные, без кода. С шагом здоровья прибавка
/// растёт за каждую недостающую долю запаса («Злость»), без него — постоянная.
/// </summary>
[GlobalClass]
public partial class StatTalentDef : RunTalentEffectDef
{
    /// <summary>Какую характеристику меняет. В .tres хранится числом <see cref="StatId"/>.</summary>
    [Export] public StatId Stat { get; set; } = StatId.CritChance;

    /// <summary>Прибавка (1) или доля (2). В .tres хранится числом.</summary>
    [Export] public ModifierKind ModifierKind { get; set; } = ModifierKind.Flat;

    /// <summary>Имя числа узла с величиной прибавки.</summary>
    [Export] public string ValueName { get; set; } = "";

    /// <summary>Имя числа узла с шагом недостающего здоровья (0,1 — каждые 10 %). Пусто — прибавка от здоровья не зависит.</summary>
    [Export] public string HealthStepName { get; set; } = "";

    public override IReadOnlyList<string> RequiredValues => HealthStepName == "" ? [ValueName] : [ValueName, HealthStepName];

    public override TalentEffect CreateEffect() => new StatTalentEffect(this);
}
