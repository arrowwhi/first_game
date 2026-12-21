using Godot;

namespace Game.Shared;

/// <summary>
/// Запас здоровья владельца. Получает урон и лечение, сообщает об изменении и о смерти сигналами.
/// Сам владельца не удаляет и анимаций не запускает: это решает тот, кто слушает Died.
/// </summary>
[GlobalClass] // узел появляется в диалоге «Добавить узел» редактора как отдельный тип
public partial class HealthComponent : Node
{
    // [Signal] на делегате: генератор кода Godot создаёт по нему событие HealthChanged и метод
    // EmitSignalHealthChanged. Делегат здесь — только описание сигнатуры, как typedef указателя на функцию в C++.
    [Signal] public delegate void HealthChangedEventHandler(float current, float max);
    [Signal] public delegate void DiedEventHandler();

    // Свойство с { get; set; } — пара геттер/сеттер, которую компилятор пишет сам (в C++ — поле плюс два метода).
    [Export] public float MaxHealth { get; set; } = 100f;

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
    }

    /// <summary>Снимает здоровье не ниже нуля. На нуле один раз шлёт Died. Мёртвого и неположительный урон игнорирует.</summary>
    public void TakeDamage(float amount)
    {
        if (amount <= 0f || IsDead)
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
        if (amount <= 0f || IsDead)
            return;

        float healed = Mathf.Min(Current + amount, MaxHealth);
        if (healed == Current)
            return;

        _current = healed;
        EmitSignalHealthChanged(Current, MaxHealth);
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
}
