namespace Game.Core.Combat;

/// <summary>
/// Изменяемое состояние щита (DESIGN.md, 5): прочность, поднят ли щит, пробит ли он и сколько ещё ждать.
/// Время идёт только через <see cref="Tick"/>; сектор блока проверяет вызывающий (<see cref="ShieldRules.CanBlockFrom"/>).
/// <para>
/// Восстановление прочности начинается, когда щит опущен <see cref="ShieldRules.RegenDelay"/> секунд подряд:
/// отсчёт сбрасывают поднятие, опускание и каждый заблокированный удар, пока щит поднят, восстановления нет.
/// ЧЕРНОВИК: «2 с без блока» понимается как «2 с с опущенным щитом».
/// </para>
/// <para>
/// Пробитие: прочность дошла до нуля — щит опускается и <see cref="ShieldRules.BreakDuration"/> секунд не поднимается.
/// ЧЕРНОВИК: по окончании пробития прочность сразу полная.
/// </para>
/// </summary>
public sealed class ShieldState
{
    private readonly ShieldRules _rules;

    // Сколько секунд щит опущен без перерыва. Восстановление идёт, когда отсчёт дошёл до RegenDelay.
    private float _loweredTime;

    /// <param name="rules">Числа щита.</param>
    /// <param name="maxDurability">Максимальная прочность; щит создаётся полным. Не меньше 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Максимум отрицательный или не конечный.</exception>
    public ShieldState(ShieldRules rules, float maxDurability)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ThrowIfBadMax(maxDurability);

        _rules = rules;
        MaxDurability = maxDurability;
        Durability = maxDurability;
        // Новый щит считается давно опущенным: восстановление (после смены максимума) не ждёт задержки.
        _loweredTime = rules.RegenDelay;
    }

    // event Action<...> — список подписчиков, как std::vector<std::function<...>> в C++; += добавляет, -= убирает.

    /// <summary>Изменилась прочность или максимум: текущая и максимальная.</summary>
    public event Action<float, float>? DurabilityChanged;

    /// <summary>Щит поднят (true) или опущен (false).</summary>
    public event Action<bool>? RaisedChanged;

    /// <summary>Прочность дошла до нуля: щит пробит и опущен.</summary>
    public event Action? Broken;

    /// <summary>Пробитие кончилось (по времени или <see cref="Reset"/>): щит снова можно поднять.</summary>
    public event Action? Recovered;

    public ShieldRules Rules => _rules;

    public float MaxDurability { get; private set; }

    public float Durability { get; private set; }

    public bool IsRaised { get; private set; }

    public bool IsBroken { get; private set; }

    /// <summary>Сколько секунд ещё длится пробитие; 0, если щит не пробит.</summary>
    public float BrokenTimeLeft { get; private set; }

    /// <summary>
    /// Меняет максимальную прочность. Текущая обрезается до нового максимума, но сама не растёт:
    /// её дотянет обычное восстановление. Тот же максимум — ничего не делает.
    /// Максимум 0 при поднятом щите опускает его (как <see cref="Lower"/>): держать щит без прочности нельзя.
    /// Это не пробитие: таймера нет, Broken не приходит.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Максимум отрицательный или не конечный.</exception>
    public void SetMaxDurability(float max)
    {
        ThrowIfBadMax(max);
        if (max == MaxDurability)
            return;

        MaxDurability = max;
        Durability = MathF.Min(Durability, max);
        DurabilityChanged?.Invoke(Durability, MaxDurability);

        // Raise() без прочности отказывает, значит и поднятым такой щит оставаться не должен.
        if (max <= 0f)
            Lower();
    }

    /// <summary>
    /// Поднимает щит. Отказ, если щит пробит или прочности нет совсем (максимум 0).
    /// Уже поднятый щит остаётся поднятым, это не отказ.
    /// </summary>
    /// <returns><c>true</c> — щит поднят.</returns>
    public bool Raise()
    {
        if (IsRaised)
            return true;
        if (IsBroken || Durability <= 0f)
            return false;

        IsRaised = true;
        _loweredTime = 0f;
        RaisedChanged?.Invoke(true);
        return true;
    }

    /// <summary>Опускает щит; с этого момента идёт отсчёт до восстановления. Опущенный — ничего не делает.</summary>
    public void Lower()
    {
        if (!IsRaised)
            return;

        IsRaised = false;
        _loweredTime = 0f;
        RaisedChanged?.Invoke(false);
    }

    /// <summary>
    /// Принимает удар на поднятый щит: прочность падает на поглощённое, не ниже нуля.
    /// На нуле щит пробит: он опускается и <see cref="ShieldRules.BreakDuration"/> секунд не поднимается.
    /// ЧЕРНОВИК: урон сверх остатка прочности проходит дальше (пробивающий удар не бесплатный).
    /// Опущенный или пробитый щит ничего не поглощает.
    /// </summary>
    /// <param name="damage">Урон удара. Не положительный ничего не меняет.</param>
    /// <returns>Сколько урона прошло мимо щита: от 0 до <paramref name="damage"/>.</returns>
    public float Absorb(float damage)
    {
        if (damage <= 0f)
            return 0f;
        if (!IsRaised || IsBroken)
            return damage;

        float absorbed = MathF.Min(damage, Durability);
        Durability -= absorbed;
        _loweredTime = 0f;
        DurabilityChanged?.Invoke(Durability, MaxDurability);

        if (Durability <= 0f)
            Break();

        return damage - absorbed;
    }

    /// <summary>
    /// Возвращает прочность сразу, без ожидания (талант «Кровавый щит»): не выше максимума, на поднятом щите тоже.
    /// Пробитый щит не чинит: пробитие кончается только по времени. Отсчёт до обычного восстановления не трогает.
    /// </summary>
    /// <returns>Сколько прочности вернулось на деле.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Число отрицательное или не конечное.</exception>
    public float Restore(float amount)
    {
        if (!float.IsFinite(amount) || amount < 0f)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Прочность должна быть конечной и не меньше нуля.");
        if (IsBroken)
            return 0f;

        float restored = MathF.Min(amount, MaxDurability - Durability);
        if (restored <= 0f)
            return 0f;
        Durability += restored;
        DurabilityChanged?.Invoke(Durability, MaxDurability);
        return restored;
    }

    /// <summary>
    /// Продвигает время: отсчёт пробития и восстановление прочности.
    /// Восстановление считает точно и внутри одного шага: задержка кончилась на середине шага — растёт только остаток.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Шаг отрицательный или не конечный.</exception>
    public void Tick(float dt)
    {
        if (!float.IsFinite(dt))
            throw new ArgumentOutOfRangeException(nameof(dt), dt, "Шаг должен быть конечным.");
        ArgumentOutOfRangeException.ThrowIfNegative(dt);
        if (dt == 0f)
            return;

        if (IsBroken)
        {
            BrokenTimeLeft -= dt;
            if (BrokenTimeLeft <= 0f)
                RecoverFromBreak();
            return;
        }

        if (IsRaised)
            return;

        float before = _loweredTime;
        _loweredTime += dt;
        if (Durability >= MaxDurability || _loweredTime <= _rules.RegenDelay)
            return;

        // Часть шага до конца задержки не считается: before < RegenDelay — растёт только время после неё.
        float regenTime = _loweredTime - MathF.Max(before, _rules.RegenDelay);
        float restored = MathF.Min(Durability + _rules.RegenPerSecond * regenTime, MaxDurability);
        if (restored == Durability)
            return;

        Durability = restored;
        DurabilityChanged?.Invoke(Durability, MaxDurability);
    }

    /// <summary>Полная прочность, не пробит, опущен: перезапуск и оживление владельца.</summary>
    public void Reset()
    {
        Lower();
        _loweredTime = _rules.RegenDelay;

        bool wasBroken = IsBroken;
        IsBroken = false;
        BrokenTimeLeft = 0f;

        if (Durability != MaxDurability)
        {
            Durability = MaxDurability;
            DurabilityChanged?.Invoke(Durability, MaxDurability);
        }

        if (wasBroken)
            Recovered?.Invoke();
    }

    private void Break()
    {
        Durability = 0f;
        IsBroken = true;
        BrokenTimeLeft = _rules.BreakDuration;
        Lower();
        Broken?.Invoke();

        // Пробитие нулевой длины кончается сразу: щит не должен ждать следующего Tick.
        if (BrokenTimeLeft <= 0f)
            RecoverFromBreak();
    }

    private void RecoverFromBreak()
    {
        IsBroken = false;
        BrokenTimeLeft = 0f;
        _loweredTime = _rules.RegenDelay;
        Durability = MaxDurability;
        DurabilityChanged?.Invoke(Durability, MaxDurability);
        Recovered?.Invoke();
    }

    private static void ThrowIfBadMax(float max)
    {
        if (!float.IsFinite(max))
            throw new ArgumentOutOfRangeException(nameof(max), max, "Прочность должна быть конечной.");
        ArgumentOutOfRangeException.ThrowIfNegative(max);
    }
}
