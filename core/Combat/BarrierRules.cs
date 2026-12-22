namespace Game.Core.Combat;

/// <summary>
/// Числа барьера мага (DESIGN.md, 6.6): сколько он держится, сколько стоит маны и через сколько его можно поднять
/// снова. Предела поглощения здесь нет: его даёт характеристика BarrierCapacity владельца (от Интеллекта) в момент
/// поднятия. Изменяемое состояние — <see cref="BarrierState"/>.
/// </summary>
public sealed record BarrierRules
{
    /// <param name="duration">Сколько секунд держится поднятый барьер. Больше 0.</param>
    /// <param name="manaCost">Сколько маны стоит поднятие. Не меньше 0.</param>
    /// <param name="cooldown">Перезарядка в секундах, отсчёт с момента поднятия. Не меньше 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или не конечное.</exception>
    public BarrierRules(float duration, float manaCost, float cooldown)
    {
        TimerMath.ThrowIfNotFinite(duration, nameof(duration));
        TimerMath.ThrowIfNotFinite(manaCost, nameof(manaCost));
        TimerMath.ThrowIfNotFinite(cooldown, nameof(cooldown));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(duration);
        ArgumentOutOfRangeException.ThrowIfNegative(manaCost);
        ArgumentOutOfRangeException.ThrowIfNegative(cooldown);

        Duration = duration;
        ManaCost = manaCost;
        Cooldown = cooldown;
    }

    public float Duration { get; }

    public float ManaCost { get; }

    public float Cooldown { get; }
}
