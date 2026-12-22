namespace Game.Core.Combat;

/// <summary>
/// Числа щита (DESIGN.md, 5): сектор блока, задержка и скорость восстановления прочности, длительность пробития.
/// Максимальной прочности здесь нет: она приходит из характеристики ShieldDurability владельца и меняется во время игры.
/// Логика принимает правила как данные; изменяемое состояние щита — <see cref="ShieldState"/>.
/// </summary>
// sealed record — неизменяемый класс со сравнением по значению (в C++ — класс с const-полями и operator==).
public sealed record ShieldRules
{
    /// <param name="blockAngleDegrees">Полный угол сектора блока перед владельцем, градусы. Больше 0, не больше 360.</param>
    /// <param name="regenDelay">Через сколько секунд без блока начинается восстановление прочности. Не меньше 0.</param>
    /// <param name="regenPerSecond">Сколько прочности восстанавливается за секунду. Не меньше 0.</param>
    /// <param name="breakDuration">Сколько секунд пробитый щит недоступен. Не меньше 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или не конечное.</exception>
    public ShieldRules(float blockAngleDegrees, float regenDelay, float regenPerSecond, float breakDuration)
    {
        ThrowIfNotFinite(blockAngleDegrees, nameof(blockAngleDegrees));
        ThrowIfNotFinite(regenDelay, nameof(regenDelay));
        ThrowIfNotFinite(regenPerSecond, nameof(regenPerSecond));
        ThrowIfNotFinite(breakDuration, nameof(breakDuration));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockAngleDegrees);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(blockAngleDegrees, 360f);
        ArgumentOutOfRangeException.ThrowIfNegative(regenDelay);
        ArgumentOutOfRangeException.ThrowIfNegative(regenPerSecond);
        ArgumentOutOfRangeException.ThrowIfNegative(breakDuration);

        BlockAngleDegrees = blockAngleDegrees;
        RegenDelay = regenDelay;
        RegenPerSecond = regenPerSecond;
        BreakDuration = breakDuration;
    }

    // Только get, без init: выражение `with { ... }` не сможет обойти проверки конструктора.
    public float BlockAngleDegrees { get; }

    public float RegenDelay { get; }

    public float RegenPerSecond { get; }

    public float BreakDuration { get; }

    /// <summary>
    /// Лежит ли источник удара в секторе блока: угол между взглядом владельца и направлением на источник
    /// на плоскости XZ не больше половины <see cref="BlockAngleDegrees"/>. Граница сектора считается внутри.
    /// ЧЕРНОВИК: нулевое направление на источник (источник в самом владельце) и нулевой взгляд считаются «спереди».
    /// </summary>
    /// <param name="facingX">Взгляд владельца, X. Длина любая.</param>
    /// <param name="facingZ">Взгляд владельца, Z.</param>
    /// <param name="toSourceX">Направление от владельца к источнику, X. Длина любая.</param>
    /// <param name="toSourceZ">Направление от владельца к источнику, Z.</param>
    public bool IsInFront(float facingX, float facingZ, float toSourceX, float toSourceZ)
    {
        float facingLength = MathF.Sqrt(facingX * facingX + facingZ * facingZ);
        float sourceLength = MathF.Sqrt(toSourceX * toSourceX + toSourceZ * toSourceZ);
        if (facingLength < 1e-6f || sourceLength < 1e-6f)
            return true;

        float cos = (facingX * toSourceX + facingZ * toSourceZ) / (facingLength * sourceLength);
        // Погрешность float может дать косинус чуть больше 1: Acos от него — NaN.
        float angle = MathF.Acos(Math.Clamp(cos, -1f, 1f)) * (180f / MathF.PI);
        return angle <= BlockAngleDegrees * 0.5f;
    }

    private static void ThrowIfNotFinite(float value, string name)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(name, value, "Число должно быть конечным.");
    }
}
