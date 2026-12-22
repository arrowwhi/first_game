using Game.Core.Stats;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Числовая пассивная способность: каждое взятие вешает на героя модификатор характеристики <see cref="Stat"/>
/// вида <see cref="ModifierKind"/> на <see cref="ValuePerTake"/>. Одна схема на все такие способности
/// (шанс крита, скорость атаки, запас здоровья, скорость бега, броня, восстановление маны, дополнительная жизнь):
/// новая числовая пассивная — новый .tres, без кода. Предел взятий и вес — общие поля <see cref="AbilityDef"/>.
/// Применяет <see cref="StatModifierEffect"/>.
/// </summary>
[GlobalClass]
public partial class StatModifierAbilityDef : AbilityDef
{
    /// <summary>Какую характеристику меняет. В .tres хранится числом <see cref="StatId"/>.</summary>
    [Export] public StatId Stat { get; set; } = StatId.CritChance;

    /// <summary>Прибавка (1) или доля (2). В .tres хранится числом.</summary>
    [Export] public ModifierKind ModifierKind { get; set; } = ModifierKind.Flat;

    /// <summary>Значение модификатора за одно взятие: 0,05 при Flat к CritChance — +5%, 0,08 при Percent — +8%.</summary>
    [Export] public float ValuePerTake { get; set; }

    /// <summary>Эффект на заход: модификатор на каждое взятие.</summary>
    public override AbilityEffect CreateEffect() => new StatModifierEffect(this);
}
