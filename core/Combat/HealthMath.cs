namespace Game.Core.Combat;

/// <summary>Условия «от доли здоровья» для талантов: ниже порога и сколько полных шагов недостаёт.</summary>
public static class HealthMath
{
    // Допуск на деление float: 70 из 100 — это ровно три шага по 0,1, а не 2,9999998.
    private const float Epsilon = 1e-4f;

    // Порог 0,3 от 100 в float — чуть больше 30: без допуска ровно 30 здоровья считались бы ниже порога.
    private const float ThresholdEpsilon = 1e-6f;

    /// <summary>Живой и строго ниже доли <paramref name="fraction"/> запаса. Ровно на пороге — ещё нет.</summary>
    public static bool IsBelow(float current, float max, float fraction) =>
        current > 0f && max > 0f && current / max < fraction - ThresholdEpsilon;

    /// <summary>Сколько полных шагов по <paramref name="step"/> запаса недостаёт: при 35 % недостачи и шаге 0,1 — 3.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Шаг не положительный.</exception>
    public static int MissingSteps(float current, float max, float step)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);
        if (max <= 0f)
            return 0;
        float missing = Math.Clamp(1f - current / max, 0f, 1f);
        return (int)MathF.Floor(missing / step + Epsilon);
    }
}
