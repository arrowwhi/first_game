using Godot;

namespace Game.Abilities;

/// <summary>
/// Ледяная волна — применяемая способность: удар по кругу перед героем в сторону прицела (центр на
/// <see cref="Distance"/> м впереди), небольшой урон (тип Magic, растёт от Интеллекта) и замедление задетых врагов
/// на <see cref="SlowDuration"/> секунд (<see cref="SlowStatus"/>). Общая. Числа — здесь, как применять —
/// <see cref="IceWaveEffect"/>.
/// </summary>
[GlobalClass]
public partial class IceWaveDef : AbilityDef
{
    /// <summary>Цена в мане.</summary>
    [Export] public float ManaCost { get; set; } = 25f;

    /// <summary>Перезарядка после применения, с.</summary>
    [Export] public float Cooldown { get; set; } = 6f;

    /// <summary>Урон до усиления характеристикой (MagicPower), крита и брони.</summary>
    [Export] public float Damage { get; set; } = 12f;

    /// <summary>Радиус круга, м.</summary>
    [Export] public float Radius { get; set; } = 3.5f;

    /// <summary>На сколько метров перед героем (в сторону прицела) стоит центр круга.</summary>
    [Export] public float Distance { get; set; } = 3f;

    /// <summary>На какую долю падает скорость бега задетых врагов: 0,5 — вдвое.</summary>
    [Export] public float SlowPercent { get; set; } = 0.5f;

    /// <summary>Сколько длится замедление, с.</summary>
    [Export] public float SlowDuration { get; set; } = 3f;

    /// <summary>Сцена удара, корень — AreaStrike (удар по площади, запускается без задержки).</summary>
    [Export] public PackedScene? StrikeScene { get; set; }

    /// <summary>Эффект на заход: применяемая для слота Q/E.</summary>
    public override AbilityEffect CreateEffect() => new IceWaveEffect(this);
}
