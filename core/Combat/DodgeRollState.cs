namespace Game.Core.Combat;

/// <summary>
/// Изменяемое состояние переката (DESIGN.md, 6.6): идёт ли рывок, сколько ему осталось и сколько ждать до следующего.
/// Время идёт только через <see cref="Tick"/>. Куда и как двигать тело, решает вызывающий: здесь только таймеры.
/// Перезарядка <see cref="DodgeRollRules.Cooldown"/> отсчитывается с начала рывка (черновик).
/// </summary>
public sealed class DodgeRollState
{
    private readonly DodgeRollRules _rules;

    /// <exception cref="ArgumentNullException">Правил нет.</exception>
    public DodgeRollState(DodgeRollRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = rules;
    }

    /// <summary>Рывок кончился: по времени или отменой (<see cref="Cancel"/>). Один раз на рывок.</summary>
    public event Action? Ended;

    public DodgeRollRules Rules => _rules;

    public bool IsRolling { get; private set; }

    /// <summary>Сколько секунд рывку осталось; 0 — рывка нет.</summary>
    public float TimeLeft { get; private set; }

    /// <summary>Сколько секунд до следующего рывка; 0 — можно.</summary>
    public float CooldownLeft { get; private set; }

    /// <summary>Можно ли начать рывок: он не идёт и перезарядка кончилась.</summary>
    public bool CanStart => !IsRolling && CooldownLeft <= 0f;

    /// <summary>Начинает рывок и перезарядку. Отказ (false), если <see cref="CanStart"/> ложно.</summary>
    public bool Start()
    {
        if (!CanStart)
            return false;
        IsRolling = true;
        TimeLeft = _rules.Duration;
        CooldownLeft = _rules.Cooldown;
        return true;
    }

    /// <summary>Продвигает время. Срок рывка кончился — рывок кончается (<see cref="Ended"/>).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Шаг отрицательный или не конечный.</exception>
    public void Tick(float dt)
    {
        TimerMath.ThrowIfBadStep(dt);
        if (dt == 0f)
            return;

        CooldownLeft = TimerMath.CountDown(CooldownLeft, dt);
        if (!IsRolling)
            return;
        TimeLeft = TimerMath.CountDown(TimeLeft, dt);
        if (TimeLeft <= 0f)
            End();
    }

    /// <summary>Обрывает рывок (смерть владельца). Перезарядка не сбрасывается. Рывка нет — ничего.</summary>
    public void Cancel()
    {
        if (IsRolling)
            End();
    }

    private void End()
    {
        IsRolling = false;
        TimeLeft = 0f;
        Ended?.Invoke();
    }
}
