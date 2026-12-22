using Game.Core.Items;
using Game.Core.Stats;
using Godot;

namespace Game.Items;

/// <summary>
/// Одно изменение характеристики от усиления: подресурс внутри <see cref="BuffDef"/>, своего файла и Id нет.
/// В Core уходит как <see cref="BuffEffect"/>.
/// </summary>
[GlobalClass]
public partial class BuffEffectDef : Resource
{
    /// <summary>Какую характеристику меняет. В .tres хранится числом (<see cref="StatId"/>).</summary>
    [Export] public StatId Stat { get; set; } = StatId.MoveSpeed;

    /// <summary>Прибавка (1) или процент (2). В .tres хранится числом.</summary>
    [Export] public ModifierKind Kind { get; set; } = ModifierKind.Flat;

    /// <summary>Значение. У процента — доля: 0,5 = +50%.</summary>
    [Export] public float Value { get; set; }

    public BuffEffect ToSpec() => new(Stat, Kind, Value);
}
