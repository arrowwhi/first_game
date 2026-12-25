namespace Game.Core.Combat;

/// <summary>
/// Срабатывание на падение здоровья ниже порога («Второе дыхание», DESIGN.md, 6.7): действует заданное время
/// и не чаще раза в период. Нужен именно переход через порог: кто остался ниже него до конца перезарядки, ждёт
/// следующего падения. Время идёт только через <see cref="Tick"/>.
/// </summary>
public sealed class LowHealthTrigger
{
    private bool _wasBelow;

    /// <summary>Сколько секунд ещё действует; 0 — не действует.</summary>
    public float ActiveLeft { get; private set; }

    /// <summary>Сколько секунд до готовности, считая от срабатывания; 0 — готово.</summary>
    public float CooldownLeft { get; private set; }

    public bool IsActive => ActiveLeft > 0f;

    /// <summary>Здоровье сейчас, без срабатывания: взятый ниже порога талант падением не считается.</summary>
    public void Reset(float current, float max, float threshold) => _wasBelow = IsBelow(current, max, threshold);

    /// <summary>Здоровье изменилось. <c>true</c> — упало ниже порога, и эффект начался.</summary>
    public bool HealthChanged(float current, float max, float threshold, float duration, float cooldown)
    {
        bool below = IsBelow(current, max, threshold);
        bool fell = below && !_wasBelow;
        _wasBelow = below;
        // Смертельный удар — тоже падение, но мёртвому ускоряться незачем: перезарядка не тратится.
        if (!fell || current <= 0f || CooldownLeft > 0f)
            return false;
        ActiveLeft = duration;
        CooldownLeft = cooldown;
        return true;
    }

    /// <summary>Продвигает время. <c>true</c> — действие кончилось на этом шаге.</summary>
    public bool Tick(float dt)
    {
        TimerMath.ThrowIfBadStep(dt);
        if (CooldownLeft > 0f)
            CooldownLeft = TimerMath.CountDown(CooldownLeft, dt);
        if (ActiveLeft <= 0f)
            return false;
        ActiveLeft = TimerMath.CountDown(ActiveLeft, dt);
        return ActiveLeft <= 0f;
    }

    private static bool IsBelow(float current, float max, float threshold) =>
        current <= 0f || HealthMath.IsBelow(current, max, threshold);
}
