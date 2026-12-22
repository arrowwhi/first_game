using Godot;

namespace Game.Abilities;

/// <summary>
/// Пробивание насквозь — способность дальнобойного оружия, меняет механику (одно взятие): стрела после попадания
/// летит дальше и пробивает ещё <see cref="ExtraTargets"/> врагов, каждого бьёт один раз с полным уроном.
/// Стена останавливает стрелу. Применяет <see cref="PierceEffect"/> по событию «снаряд выпущен».
/// </summary>
[GlobalClass]
public partial class PierceDef : AbilityDef
{
    /// <summary>Сколько врагов стрела пробивает после первого: 2 — всего до трёх целей.</summary>
    [Export] public int ExtraTargets { get; set; } = 2;

    /// <summary>Эффект на заход: подписка на «снаряд выпущен».</summary>
    public override AbilityEffect CreateEffect() => new PierceEffect(this);
}
