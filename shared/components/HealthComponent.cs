using System;
using Godot;

namespace Game.Shared;

/// <summary>
/// Запас здоровья владельца. Получает урон и лечение, сообщает об изменении и о смерти сигналами.
/// Сам владельца не удаляет и анимаций не запускает: это решает тот, кто слушает Died.
/// Шаг 8: неуязвимость на время (<see cref="InvulnerableFor"/>) и перехват смертельного урона (<see cref="DeathGuard"/>)
/// для дополнительной жизни героя.
/// </summary>
[GlobalClass] // узел появляется в диалоге «Добавить узел» редактора как отдельный тип
public partial class HealthComponent : Node
{
    // [Signal] на делегате: генератор кода Godot создаёт по нему событие HealthChanged и метод
    // EmitSignalHealthChanged. Делегат здесь — только описание сигнатуры, как typedef указателя на функцию в C++.
    [Signal] public delegate void HealthChangedEventHandler(float current, float max);
    [Signal] public delegate void DiedEventHandler();

    /// <summary>
    /// Шаг 12: лечение (<see cref="Heal"/>) подняло здоровье на amount. Приходит после HealthChanged. Restore,
    /// SetMaxHealth и перехват смерти его не шлют: по нему отклик показывает зелёные цифры только настоящего лечения.
    /// </summary>
    [Signal] public delegate void HealedEventHandler(float amount);

    /// <summary>
    /// Лечение (<see cref="Heal"/>) не поместилось в запас: amount — сколько вышло сверх полного здоровья, уже с
    /// множителем <see cref="HealingFactor"/>. Приходит и при полном здоровье, после Healed, если он был.
    /// </summary>
    [Signal] public delegate void HealOverflowedEventHandler(float amount);

    // Свойство с { get; set; } — пара геттер/сеттер, которую компилятор пишет сам (в C++ — поле плюс два метода).
    [Export] public float MaxHealth { get; set; } = 100f;

    /// <summary>
    /// Во сколько раз больше лечит любое лечение (<see cref="Heal"/>): 1,3 — на 30 % больше. Restore и рост максимума
    /// не лечение. Ставит талант «Густая кровь».
    /// </summary>
    public float HealingFactor { get; set; } = 1f;

    // float? — float, который может быть «пустым», как std::optional<float> в C++.
    // Пусто до первого изменения: тогда здоровье считается полным, даже если _Ready ещё не вызван.
    private float? _current;

    /// <summary>Текущее здоровье. До _Ready и первого урона равно MaxHealth.</summary>
    // Свойство только с геттером, записанное через =>: вычисляется при каждом чтении, как inline-метод в C++.
    // ?? берёт правую часть, если левая пуста: как optional::value_or.
    public float Current => _current ?? MaxHealth;

    public bool IsDead => Current <= 0f;

    public override void _Ready()
    {
        _current = MaxHealth;
        // Кадры физики нужны только для отсчёта неуязвимости: включает их InvulnerableFor (в том числе до _Ready).
        SetPhysicsProcess(IsInvulnerable);
    }

    /// <summary>Снимает здоровье не ниже нуля. На нуле один раз шлёт Died. Мёртвого и неположительный урон игнорирует.</summary>
    public void TakeDamage(float amount)
    {
        if (amount <= 0f || IsDead)
            return;
        // Шаг 8: во время неуязвимости урон не проходит, сигналов нет.
        if (IsInvulnerable)
            return;
        // Шаг 8: смертельный удар сперва идёт перехватчику. Перехватил (сам вернул здоровье) — удар не применяется,
        // ни HealthChanged с нулём, ни Died подписчики не видят.
        if (Current - amount <= 0f && DeathGuard != null && DeathGuard())
            return;

        _current = Mathf.Max(Current - amount, 0f);
        EmitSignalHealthChanged(Current, MaxHealth);

        // Сюда попадаем только живым, поэтому переход в ноль случается один раз.
        if (IsDead)
            EmitSignalDied();
    }

    /// <summary>Лечит не выше MaxHealth. Мёртвого не лечит: для этого есть Restore.</summary>
    public void Heal(float amount)
    {
        amount *= HealingFactor;
        if (amount <= 0f || IsDead)
            return;

        float healed = Mathf.Min(Current + amount, MaxHealth);
        float amountHealed = healed - Current;
        // Считаем до сигналов: их обработчик может снова изменить здоровье.
        float overflow = amount - Mathf.Max(amountHealed, 0f);
        if (amountHealed != 0f)
        {
            _current = healed;
            EmitSignalHealthChanged(Current, MaxHealth);
            EmitSignalHealed(amountHealed);
        }
        if (healed >= MaxHealth && overflow > 0f)
            EmitSignalHealOverflowed(overflow);
    }

    /// <summary>
    /// Меняет максимум во время игры и шлёт HealthChanged. Текущее здоровье живого: максимум вырос — растёт на ту же
    /// прибавку, упал — обрезается; в обоих случаях не выше нового максимума. Мёртвого не оживляет.
    /// Если новый максимум не положительный, текущее не трогается: смерти от смены максимума не бывает.
    /// Если не положительным был старый максимум, прибавки нет, текущее только обрезается новым максимумом.
    /// Тот же максимум — ничего не делает.
    /// </summary>
    public void SetMaxHealth(float max)
    {
        float oldMax = MaxHealth;
        if (max == oldMax)
            return;

        MaxHealth = max;

        // До _Ready _current пуст, и Current сам следует за MaxHealth. Мёртвый остаётся на нуле.
        // Новый максимум ≤ 0: живой не должен умереть, поэтому текущее остаётся как было (единственный случай,
        // когда текущее больше максимума). Со старым максимумом ≤ 0 прибавку не считаем: иначе 70/0 → 170/100.
        if (_current is float current && current > 0f && max > 0f)
        {
            float raised = max > oldMax && oldMax > 0f ? current + (max - oldMax) : current;
            _current = Mathf.Min(raised, max);
        }

        EmitSignalHealthChanged(Current, MaxHealth);
    }

    /// <summary>Полное здоровье и снова жив: воскрешение и перезапуск.</summary>
    public void Restore()
    {
        _current = MaxHealth;
        EmitSignalHealthChanged(Current, MaxHealth);
    }

    // ---------- Неуязвимость и перехват смерти (шаг 8) ----------

    // Сколько секунд неуязвимости осталось. Отсчёт — по кадрам физики, как задержки оружия.
    private float _invulnerableLeft;

    /// <summary>
    /// Перехватчик смертельного урона: зовётся в TakeDamage, когда удар довёл бы здоровье до нуля, до изменения
    /// здоровья и до Died. Вернул true — удар перехвачен: здоровье он восстанавливает сам (обычно <see cref="Restore"/>
    /// и <see cref="InvulnerableFor"/>), а сам удар не применяется. false — смерть как обычно. null — перехвата нет.
    /// Задаёт владелец из кода (дополнительная жизнь героя).
    /// </summary>
    // Func<bool> — ссылка на функцию без аргументов, возвращающую bool, как std::function<bool()>. Не сигнал:
    // сигналу нечего вернуть, а здесь нужен ответ «перехватил или нет» (так же устроен HurtboxComponent.Guard).
    public Func<bool>? DeathGuard { get; set; }

    /// <summary>Неуязвим: урон (<see cref="TakeDamage"/>) не проходит.</summary>
    public bool IsInvulnerable => _invulnerableLeft > 0f;

    /// <summary>Сколько секунд неуязвимости осталось; 0 — уязвим.</summary>
    public float InvulnerableTimeLeft => _invulnerableLeft;

    /// <summary>
    /// Неуязвимость на <paramref name="seconds"/> секунд от текущего момента. Уже идущую не укорачивает.
    /// Не положительное время ничего не делает. Лечение и Restore во время неуязвимости работают.
    /// </summary>
    public void InvulnerableFor(float seconds)
    {
        if (seconds <= 0f)
            return;
        _invulnerableLeft = Mathf.Max(_invulnerableLeft, seconds);
        SetPhysicsProcess(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        _invulnerableLeft -= (float)delta;
        // Допуск на сумму float-шагов delta, как у перезарядок: 2,5 с при 60 кадрах — ровно 150 кадров.
        if (_invulnerableLeft <= 1e-4f)
        {
            _invulnerableLeft = 0f;
            SetPhysicsProcess(false);
        }
    }
}
