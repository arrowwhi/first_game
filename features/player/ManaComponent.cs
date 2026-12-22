using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>
/// Мана героя: текущий запас, максимум и восстановление. Максимум — характеристика MaxMana, восстановление в секунду —
/// ManaRegen (обе из StatsComponent, растут от Интеллекта). Тратят ману только применяемые способности (DESIGN.md, 6.5).
/// Узел-компонент рядом со StatsComponent в hero.tscn. Владелец зовёт Setup после Setup характеристик.
/// </summary>
/// <remarks>
/// Запас стартует полным. Рост максимума добавляет к текущему запасу ту же разницу: бонус, повешенный после Setup
/// (профиль, экипировка), не оставляет заход с неполной маной. Падение максимума только срезает лишнее (зажим в
/// [0, максимум]). Мёртвый владелец (HealthComponent.IsDead) ману не восстанавливает.
/// </remarks>
public partial class ManaComponent : Node
{
    /// <summary>Изменился текущий запас или максимум. На Setup приходит один раз с полным запасом.</summary>
    [Signal] public delegate void ManaChangedEventHandler(float current, float max);

    private StatsComponent? _stats;
    private HealthComponent? _health;
    private float _current;
    private float _max;

    /// <summary>Текущий запас маны.</summary>
    public float Current => _current;

    /// <summary>Максимум маны: характеристика MaxMana, не меньше 0.</summary>
    public float Max => _max;

    /// <summary>Восстановление в секунду: характеристика ManaRegen. Отрицательное считается нулём.</summary>
    public float Regen => _stats == null ? 0f : Mathf.Max(_stats.Block.Get(StatId.ManaRegen), 0f);

    public override void _Ready()
    {
        // До Setup считать нечего: характеристик ещё нет.
        SetPhysicsProcess(false);
    }

    /// <summary>
    /// Подключает характеристики владельца и, если задано, его здоровье (мёртвый не восстанавливает ману).
    /// Ставит полный запас. Звать после StatsComponent.Setup: до него блок характеристик пустой.
    /// </summary>
    public void Setup(StatsComponent stats, HealthComponent? health)
    {
        if (_stats != null)
        {
            GD.PushError($"{Name}: Setup уже вызван, повторный вызов пропущен.");
            return;
        }

        _stats = stats;
        _health = health;
        // Блок характеристик живёт в компоненте-соседе столько же, сколько герой: отписка не нужна.
        _stats.Block.Changed += OnStatChanged;

        _max = Mathf.Max(_stats.Block.Get(StatId.MaxMana), 0f);
        _current = _max;
        SetPhysicsProcess(true);
        EmitSignalManaChanged(_current, _max);
    }

    /// <summary>Хватает ли маны на трату amount.</summary>
    public bool CanSpend(float amount) => amount <= _current;

    /// <summary>
    /// Тратит amount маны. Не хватает — возвращает false и ничего не тратит. Отрицательная трата — ошибка, false.
    /// </summary>
    public bool TrySpend(float amount)
    {
        if (amount < 0f)
        {
            GD.PushError($"{Name}: отрицательная трата маны {amount}.");
            return false;
        }
        if (!CanSpend(amount))
            return false;

        if (amount > 0f)
        {
            _current -= amount;
            EmitSignalManaChanged(_current, _max);
        }
        return true;
    }

    /// <summary>
    /// Вернуть долю максимума маны (зелье маны: fraction 0,3 — +30% максимума), не выше максимума.
    /// Отрицательная доля — ошибка, ничего не меняется. Мёртвому владельцу тоже добавляет: решает вызывающий.
    /// </summary>
    public void RestoreFraction(float fraction)
    {
        if (fraction < 0f)
        {
            GD.PushError($"{Name}: отрицательная доля маны {fraction}.");
            return;
        }

        float restored = Mathf.Min(_current + fraction * _max, _max);
        if (restored == _current)
            return;
        _current = restored;
        EmitSignalManaChanged(_current, _max);
    }

    /// <summary>Полный запас маны.</summary>
    public void Refill()
    {
        if (_current == _max)
            return;
        _current = _max;
        EmitSignalManaChanged(_current, _max);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_current >= _max || (_health != null && _health.IsDead))
            return;

        float regen = Regen;
        if (regen <= 0f)
            return;

        _current = Mathf.Min(_current + regen * (float)delta, _max);
        EmitSignalManaChanged(_current, _max);
    }

    private void OnStatChanged(StatId id)
    {
        if (id != StatId.MaxMana || _stats == null)
            return;

        float oldMax = _max;
        _max = Mathf.Max(_stats.Block.Get(StatId.MaxMana), 0f);
        // Рост максимума: текущий запас растёт на ту же разницу. Падение: только зажим.
        if (_max > oldMax)
            _current += _max - oldMax;
        _current = Mathf.Clamp(_current, 0f, _max);
        EmitSignalManaChanged(_current, _max);
    }
}
