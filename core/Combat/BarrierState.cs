namespace Game.Core.Combat;

/// <summary>
/// Изменяемое состояние барьера мага (DESIGN.md, 6.6): поднят ли он, сколько урона ещё поглотит, сколько ему осталось
/// и сколько ждать до следующего поднятия. Время идёт только через <see cref="Tick"/>. Ману проверяет и тратит
/// вызывающий: здесь только правило «можно ли поднять» (<see cref="CanRaise"/>).
/// <para>
/// Барьер поглощает удар с любой стороны, пока не кончится предел (<see cref="Left"/>): урон сверх остатка проходит
/// дальше, а барьер гаснет (<see cref="Ended"/> с true). Держится <see cref="BarrierRules.Duration"/> секунд, потом гаснет
/// сам (<see cref="Ended"/> с false). Перезарядка <see cref="BarrierRules.Cooldown"/> отсчитывается с поднятия
/// (черновик) и идёт, даже пока барьер поднят.
/// </para>
/// </summary>
public sealed class BarrierState
{
    private readonly BarrierRules _rules;

    /// <exception cref="ArgumentNullException">Правил нет.</exception>
    public BarrierState(BarrierRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = rules;
    }

    /// <summary>Барьер поднят: аргумент — предел поглощения.</summary>
    public event Action<float>? Raised;

    /// <summary>Барьер принял удар: сколько поглощено (больше 0) и сколько предела осталось.</summary>
    public event Action<float, float>? Absorbed;

    /// <summary>
    /// Барьер погас: true — предел исчерпан ударом (разбит), false — кончилось время или его сняли
    /// (<see cref="Cancel"/>). Приходит один раз на поднятие.
    /// </summary>
    public event Action<bool>? Ended;

    public BarrierRules Rules => _rules;

    public bool IsActive { get; private set; }

    /// <summary>Предел поглощения последнего поднятия; 0 — ещё не поднимали.</summary>
    public float Capacity { get; private set; }

    /// <summary>Сколько урона барьер ещё поглотит; 0, если он не поднят.</summary>
    public float Left { get; private set; }

    /// <summary>Сколько секунд барьеру осталось; 0, если он не поднят.</summary>
    public float TimeLeft { get; private set; }

    /// <summary>Сколько секунд до следующего поднятия; 0 — можно поднимать.</summary>
    public float CooldownLeft { get; private set; }

    /// <summary>Можно ли поднять барьер сейчас (без учёта маны): он не поднят и перезарядка кончилась.</summary>
    public bool CanRaise => !IsActive && CooldownLeft <= 0f;

    /// <summary>
    /// Поднимает барьер с этим пределом и запускает перезарядку. Отказ (false), если <see cref="CanRaise"/> ложно
    /// или предел не положительный (Интеллект с модификаторами дал ноль): поднимать пустой барьер незачем.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Предел не конечный.</exception>
    public bool Raise(float capacity)
    {
        TimerMath.ThrowIfNotFinite(capacity, nameof(capacity));
        if (!CanRaise || capacity <= 0f)
            return false;

        IsActive = true;
        Capacity = capacity;
        Left = capacity;
        TimeLeft = _rules.Duration;
        CooldownLeft = _rules.Cooldown;
        Raised?.Invoke(capacity);
        return true;
    }

    /// <summary>
    /// Принимает удар на поднятый барьер. Поглощает не больше остатка; остаток дошёл до нуля — барьер разбит
    /// (сначала <see cref="Absorbed"/>, затем <see cref="Ended"/> с true). Не поднятый барьер ничего не поглощает.
    /// </summary>
    /// <param name="damage">Урон удара. Не положительный ничего не меняет.</param>
    /// <returns>Сколько урона прошло мимо барьера: от 0 до <paramref name="damage"/>.</returns>
    public float Absorb(float damage)
    {
        if (damage <= 0f)
            return 0f;
        if (!IsActive)
            return damage;

        float absorbed = MathF.Min(damage, Left);
        Left -= absorbed;
        bool broken = Left <= 0f;
        if (broken)
            Left = 0f;
        Absorbed?.Invoke(absorbed, Left);
        if (broken)
            End(true);
        return damage - absorbed;
    }

    /// <summary>Продвигает время: перезарядку и срок барьера. Срок кончился — барьер гаснет (<see cref="Ended"/> с false).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Шаг отрицательный или не конечный.</exception>
    public void Tick(float dt)
    {
        TimerMath.ThrowIfBadStep(dt);
        if (dt == 0f)
            return;

        CooldownLeft = TimerMath.CountDown(CooldownLeft, dt);
        if (!IsActive)
            return;
        TimeLeft = TimerMath.CountDown(TimeLeft, dt);
        if (TimeLeft <= 0f)
            End(false);
    }

    /// <summary>Снимает поднятый барьер (смерть владельца). Перезарядка не сбрасывается. Не поднятый — ничего.</summary>
    public void Cancel()
    {
        if (IsActive)
            End(false);
    }

    private void End(bool broken)
    {
        IsActive = false;
        Left = 0f;
        TimeLeft = 0f;
        Ended?.Invoke(broken);
    }
}
