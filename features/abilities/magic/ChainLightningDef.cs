using Godot;

namespace Game.Abilities;

/// <summary>
/// Цепная молния — способность магического оружия, меняет механику (одно взятие): после попадания обычной атакой
/// посоха молния перескакивает на ближайших врагов, <see cref="Jumps"/> раз в радиусе <see cref="Radius"/> от
/// предыдущей цели, каждый перескок — <see cref="DamageFactor"/> урона первого попадания. Удар по площади даёт одну
/// цепь (от первой задетой цели). Способности (огненный шар, ледяная волна) цепь не запускают. Применяет
/// <see cref="ChainLightningEffect"/>.
/// </summary>
[GlobalClass]
public partial class ChainLightningDef : AbilityDef
{
    /// <summary>Сколько перескоков у одной цепи.</summary>
    [Export] public int Jumps { get; set; } = 2;

    /// <summary>Как далеко молния ищет следующую цель от предыдущей, м.</summary>
    [Export] public float Radius { get; set; } = 5f;

    /// <summary>Урон перескока как доля урона первого попадания (после брони первой цели): 0,5 — половина.</summary>
    [Export] public float DamageFactor { get; set; } = 0.5f;

    /// <summary>Сцена линии молнии между двумя целями (<see cref="ChainLightningBolt"/>). Пусто — цепь без картинки.</summary>
    [Export] public PackedScene? BoltScene { get; set; }

    /// <summary>Эффект на заход: подписка на «снаряд выпущен» и «удар по площади поставлен».</summary>
    public override AbilityEffect CreateEffect() => new ChainLightningEffect(this);
}
