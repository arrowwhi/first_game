using Godot;

namespace Game.Abilities;

/// <summary>
/// Раздвоение стрелы — пассивная способность дальнобойного оружия, меняет механику: на каждый обычный выстрел лука
/// вылетает вторая стрела под углом <see cref="SpreadDegrees"/>. Применяет <see cref="SplitArrowEffect"/>
/// по событию «при выстреле» (<see cref="RunCombatEvents.ShotFired"/>).
/// </summary>
[GlobalClass]
public partial class SplitArrowDef : AbilityDef
{
    /// <summary>На сколько градусов вторая стрела отклоняется от первой (вокруг вертикали, против часовой стрелки сверху).</summary>
    [Export] public float SpreadDegrees { get; set; } = 12f;

    /// <summary>Доля урона обычной стрелы у второй: 1 — такой же.</summary>
    [Export] public float DamageFactor { get; set; } = 0.6f;

    /// <summary>Эффект на заход: подписка на «при выстреле».</summary>
    public override AbilityEffect CreateEffect() => new SplitArrowEffect(this);
}
