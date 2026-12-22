namespace Game.Core.Combat;

/// <summary>
/// Числа переката лучника (DESIGN.md, 6.6): дальность, длительность и перезарядка. Скорость рывка постоянная:
/// <see cref="Speed"/> = дальность / длительность. Изменяемое состояние — <see cref="DodgeRollState"/>.
/// </summary>
public sealed record DodgeRollRules
{
    /// <param name="distance">Дальность рывка, м. Больше 0.</param>
    /// <param name="duration">Длительность рывка, с. Больше 0.</param>
    /// <param name="cooldown">Перезарядка в секундах, отсчёт с начала рывка. Не меньше 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или не конечное.</exception>
    public DodgeRollRules(float distance, float duration, float cooldown)
    {
        TimerMath.ThrowIfNotFinite(distance, nameof(distance));
        TimerMath.ThrowIfNotFinite(duration, nameof(duration));
        TimerMath.ThrowIfNotFinite(cooldown, nameof(cooldown));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(distance);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(duration);
        ArgumentOutOfRangeException.ThrowIfNegative(cooldown);

        Distance = distance;
        Duration = duration;
        Cooldown = cooldown;
    }

    public float Distance { get; }

    public float Duration { get; }

    public float Cooldown { get; }

    /// <summary>Скорость рывка, м/с: за <see cref="Duration"/> проходится ровно <see cref="Distance"/>.</summary>
    public float Speed => Distance / Duration;
}
