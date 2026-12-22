using System;
using Game.Core.Combat;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>
/// Щит героя: держит состояние Core (<see cref="ShieldState"/>), гонит его время и перехватывает удары по зоне
/// получения урона героя (<see cref="IHitGuard"/>). Удар идёт в щит, если щит поднят, не пробит, доступен
/// и источник в секторе перед героем. Максимальная прочность — характеристика ShieldDurability владельца.
/// Узел стоит дочерним у героя в его начале координат: «вперёд» щита — локальная −Z, как у героя.
/// Когда поднимать и опускать, решает герой; щит только отказывает, если поднять нельзя.
/// </summary>
// Класс наследует узел и реализует интерфейс: как в C++ наследование от базового класса
// плюс от абстрактного класса с чисто виртуальными методами.
public partial class Shield : Node3D, IHitGuard
{
    /// <summary>Изменилась прочность или её максимум.</summary>
    [Signal] public delegate void DurabilityChangedEventHandler(float current, float max);

    /// <summary>Щит пробит (true) или пробитие кончилось (false).</summary>
    [Signal] public delegate void BrokenChangedEventHandler(bool broken);

    /// <summary>Щит поднят (true) или опущен (false).</summary>
    [Signal] public delegate void RaisedChangedEventHandler(bool raised);

    /// <summary>Щит стал доступен (оружие ближнего боя в руках) или недоступен.</summary>
    [Signal] public delegate void AvailableChangedEventHandler(bool available);

    /// <summary>Числа щита. Без них щит не работает и не перехватывает удары.</summary>
    [Export] private ShieldDef? _def;

    /// <summary>Модель щита в руке героя. Видна, пока щит доступен. Можно не задавать.</summary>
    [Export] private Node3D? _model;

    private ShieldState? _state;
    private StatsComponent? _stats;
    private bool _available = true;

    /// <summary>Текущая прочность. До Setup — 0.</summary>
    public float Durability => _state?.Durability ?? 0f;

    /// <summary>Максимальная прочность: характеристика ShieldDurability владельца. До Setup — 0.</summary>
    public float MaxDurability => _state?.MaxDurability ?? 0f;

    public bool IsRaised => _state?.IsRaised ?? false;

    public bool IsBroken => _state?.IsBroken ?? false;

    /// <summary>Сколько секунд ещё длится пробитие; 0, если щит не пробит.</summary>
    public float BrokenTimeLeft => _state?.BrokenTimeLeft ?? 0f;

    /// <summary>Во сколько раз меняется скорость бега владельца с поднятым щитом. Без ShieldDef — 1.</summary>
    public float MoveSpeedFactor => _def?.MoveSpeedFactor ?? 1f;

    /// <summary>
    /// Доступен ли щит: у героя — только с оружием ближнего боя в руках. Недоступный щит опускается,
    /// не поднимается, ударов не перехватывает и не виден в руке. Прочность и пробитие при этом идут как обычно.
    /// </summary>
    public bool Available
    {
        get => _available;
        set
        {
            if (value == _available)
                return;

            _available = value;
            if (!value)
                Lower();
            UpdateModel();
            EmitSignalAvailableChanged(value);
        }
    }

    public override void _Ready()
    {
        UpdateModel();
        // Время щита идёт только после Setup.
        SetPhysicsProcess(_state != null);
    }

    /// <summary>
    /// Подключает характеристики владельца и создаёт полный щит с максимумом ShieldDurability.
    /// Звать после StatsComponent.Setup: до него блок характеристик нейтральный. Повторный вызов — ошибка в журнале.
    /// </summary>
    public void Setup(StatsComponent stats)
    {
        if (_state != null)
        {
            GD.PushError($"{Name}: Setup уже вызван, повторный вызов пропущен.");
            return;
        }
        if (_def == null)
        {
            GD.PushError($"{Name}: не задан ShieldDef (_def). Щит не работает.");
            return;
        }

        ShieldRules rules;
        try
        {
            rules = _def.ToSpec();
        }
        // catch по типу исключения — как catch (const std::out_of_range&) в C++.
        catch (ArgumentOutOfRangeException e)
        {
            GD.PushError($"{Name}: неверные числа в {_def.Id}: {e.Message}. Щит не работает.");
            return;
        }

        _stats = stats;
        _state = new ShieldState(rules, ReadMaxDurability());

        // Состояние принадлежит щиту, блок характеристик — компоненту-соседу; все трое живут столько же, сколько герой.
        // Отписка не нужна. Лямбда () => ... — как [this]{ ... } в C++.
        _state.DurabilityChanged += (current, max) => EmitSignalDurabilityChanged(current, max);
        _state.RaisedChanged += raised => EmitSignalRaisedChanged(raised);
        _state.Broken += () => EmitSignalBrokenChanged(true);
        _state.Recovered += () => EmitSignalBrokenChanged(false);
        stats.Block.Changed += OnStatChanged;

        if (IsNodeReady())
            SetPhysicsProcess(true);
        EmitSignalDurabilityChanged(Durability, MaxDurability);
    }

    /// <summary>
    /// Поднимает щит. Отказ (false), если щит недоступен, пробит, не настроен или без прочности.
    /// Уже поднятый остаётся поднятым, это не отказ.
    /// </summary>
    public bool Raise()
    {
        if (_state == null || !_available)
            return false;
        return _state.Raise();
    }

    /// <summary>Опускает щит. Опущенный — ничего не делает.</summary>
    public void Lower()
    {
        _state?.Lower();
    }

    /// <summary>Полная прочность, не пробит, опущен: оживление и перезапуск владельца.</summary>
    public void Reset()
    {
        _state?.Reset();
    }

    /// <summary>
    /// Перехват удара для HurtboxComponent: поднятый, не пробитый, доступный щит принимает удар из сектора спереди.
    /// Урон сверх остатка прочности проходит в здоровье (черновик, см. ShieldState.Absorb).
    /// </summary>
    public float Filter(float damage, Vector3 sourcePosition)
    {
        if (_state == null || !_available || !_state.IsRaised || _state.IsBroken)
            return damage;

        Vector3 facing = -GlobalBasis.Z;
        Vector3 toSource = sourcePosition - GlobalPosition;
        if (!_state.Rules.CanBlockFrom(facing.X, facing.Z, toSource.X, toSource.Z))
            return damage;

        return _state.Absorb(damage);
    }

    public override void _PhysicsProcess(double delta)
    {
        _state?.Tick((float)delta);
    }

    private void OnStatChanged(StatId id)
    {
        if (id == StatId.ShieldDurability)
            _state?.SetMaxDurability(ReadMaxDurability());
    }

    // Отрицательная характеристика (модификатор −100%) даёт щит без прочности, а не ошибку.
    private float ReadMaxDurability()
    {
        float value = _stats?.Block.Get(StatId.ShieldDurability) ?? 0f;
        return float.IsFinite(value) ? Mathf.Max(value, 0f) : 0f;
    }

    private void UpdateModel()
    {
        if (_model != null)
            _model.Visible = _available;
    }
}
