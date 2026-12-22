using Godot;

namespace Game.Abilities;

/// <summary>
/// Шанс критического удара — пассивная числовая способность: каждое взятие вешает на героя модификатор
/// CritChance + <see cref="BonusPerTake"/>. Применяет <see cref="RunAbilitiesController"/>.
/// </summary>
[GlobalClass]
public partial class CritChanceDef : AbilityDef
{
    /// <summary>Прибавка к шансу крита за одно взятие, доля: 0,05 = +5%.</summary>
    [Export] public float BonusPerTake { get; set; } = 0.05f;
}
