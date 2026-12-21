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

    /// <summary>Текущее здоровье. Задаётся в _Ready, до него равно 0.</summary>
    public float Current { get; private set; }

    // Свойство только с геттером, записанное через =>: вычисляется при каждом чтении, как inline-метод в C++.
    public bool IsDead => Current <= 0f;

    public override void _Ready()
    {
        Current = MaxHealth;
    }

    /// <summary>Снимает здоровье не ниже нуля. На нуле один раз шлёт Died. Мёртвого и неположительный урон игнорирует.</summary>
    public void TakeDamage(float amount)
    {
        if (amount <= 0f || IsDead)
            return;

        Current = Mathf.Max(Current - amount, 0f);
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

        Current = healed;
        EmitSignalHealthChanged(Current, MaxHealth);
    }

    /// <summary>Полное здоровье и снова жив: воскрешение и перезапуск.</summary>
    public void Restore()
    {
        Current = MaxHealth;
        EmitSignalHealthChanged(Current, MaxHealth);
    }
}
