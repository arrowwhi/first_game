namespace Game.Core.Combat;

/// <summary>Общие мелочи таймеров приёмов (барьер, перекат): допуск на сумму шагов и проверки чисел.</summary>
// internal — видно только внутри сборки Core, как функция в безымянном namespace .cpp-файла.
internal static class TimerMath
{
    /// <summary>
    /// Допуск на сумму float-шагов кадра: 0,3 с при 60 кадрах — ровно 18 шагов, хотя сумма 18 × (1/60) в float
    /// чуть отличается от 0,3 (CLAUDE.md, «Проверено на шаге 5»).
    /// </summary>
    public const float Epsilon = 1e-4f;

    public static void ThrowIfNotFinite(float value, string name)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(name, value, "Число должно быть конечным.");
    }

    public static void ThrowIfBadStep(float dt)
    {
        ThrowIfNotFinite(dt, nameof(dt));
        ArgumentOutOfRangeException.ThrowIfNegative(dt, nameof(dt));
    }

    /// <summary>Таймер минус шаг; остаток меньше допуска — ноль.</summary>
    public static float CountDown(float left, float dt)
    {
        left -= dt;
        return left <= Epsilon ? 0f : left;
    }
}
