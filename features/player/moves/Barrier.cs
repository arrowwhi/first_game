using System;
using Game.Core.Combat;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>
/// Барьер героя — приём мага на ПКМ (DESIGN.md, 6.6). Держит состояние Core (<see cref="BarrierState"/>) и перехватывает
/// удары по зоне получения урона героя (<see cref="IHitGuard"/>): поднятый барьер принимает удар с любой стороны,
/// включая неблокируемые удары по площади (<see cref="CatchesUnblockable"/>), до предела — характеристики
/// BarrierCapacity героя в момент поднятия. Урон сверх остатка проходит в здоровье, барьер гаснет.
/// Поднятие стоит маны (<see cref="BarrierMoveDef.ManaCost"/>): не хватает маны или идёт перезарядка — ничего не
/// происходит, мана не тратится. Атаковать под барьером можно (черновик).
/// Есть ли барьер, задаёт <see cref="BarrierMoveDef"/> (<see cref="SetDef"/>). Узел стоит дочерним у героя в его начале
/// координат; сфера (<see cref="_sphere"/>) видна, пока барьер поднят. Таймеры идут в _PhysicsProcess: на паузе стоят.
/// </summary>
public partial class Barrier : Node3D, IHitGuard
{
    /// <summary>Барьер поднят: предел поглощения.</summary>
    [Signal] public delegate void RaisedEventHandler(float capacity);

    /// <summary>Барьер принял удар: сколько поглощено (больше 0), сколько предела осталось и откуда удар.</summary>
    [Signal] public delegate void AbsorbedEventHandler(float absorbed, float left, Vector3 sourcePosition);

    /// <summary>Барьер погас: true — разбит (предел исчерпан), false — кончилось время или его сняли.</summary>
    [Signal] public delegate void EndedEventHandler(bool broken);

    /// <summary>Барьер появился (задан BarrierMoveDef) или пропал.</summary>
    [Signal] public delegate void AvailableChangedEventHandler(bool available);

    /// <summary>Числа барьера. Пусто — барьера нет. Обычно задаёт герой через <see cref="SetDef"/>.</summary>
    [Export] private BarrierMoveDef? _def;

    /// <summary>Сфера вокруг героя: видна, пока барьер поднят, прозрачнее с убылью предела. Можно не задавать.</summary>
    [Export] private GeometryInstance3D? _sphere;

    /// <summary>Прозрачность сферы при пустом пределе (при полном — прозрачность материала, 0).</summary>
    [Export] private float _emptyTransparency = 0.6f;

    private BarrierState? _state;
    private StatsComponent? _stats;
    private ManaComponent? _mana;

    /// <summary>Есть ли барьер: задан <see cref="BarrierMoveDef"/> с верными числами.</summary>
    public bool Available => _state != null;

    public BarrierMoveDef? Def => _state != null ? _def : null;

    public bool IsActive => _state?.IsActive ?? false;

    /// <summary>Предел последнего поднятия; 0 — ещё не поднимали.</summary>
    public float Capacity => _state?.Capacity ?? 0f;

    /// <summary>Сколько урона барьер ещё поглотит; 0, если не поднят.</summary>
    public float Left => _state?.Left ?? 0f;

    /// <summary>Сколько секунд барьеру осталось; 0, если не поднят.</summary>
    public float TimeLeft => _state?.TimeLeft ?? 0f;

    /// <summary>Сколько секунд до следующего поднятия; 0 — можно.</summary>
    public float CooldownLeft => _state?.CooldownLeft ?? 0f;

    /// <summary>Полная перезарядка, с. Без барьера — 0.</summary>
    public float Cooldown => _state?.Rules.Cooldown ?? 0f;

    /// <summary>Цена поднятия в мане. Без барьера — 0.</summary>
    public float ManaCost => _state?.Rules.ManaCost ?? 0f;

    /// <summary>Предел, который дал бы барьер, поднятый сейчас: характеристика BarrierCapacity, не меньше 0.</summary>
    public float CurrentCapacity
    {
        get
        {
            float value = _stats?.Block.Get(StatId.BarrierCapacity) ?? 0f;
            return float.IsFinite(value) ? Mathf.Max(value, 0f) : 0f;
        }
    }

    /// <summary>Барьер — сфера вокруг героя: принимает и неблокируемые удары по площади.</summary>
    public bool CatchesUnblockable => true;

    public override void _Ready()
    {
        if (_def != null && _state == null)
            CreateState(_def);
        SetPhysicsProcess(_state != null);
        UpdateSphere();
    }

    /// <summary>
    /// Подключает характеристики (предел), ману (цена) и здоровье героя (неуязвимость: см. <see cref="FilterHit"/>).
    /// Звать из _Ready героя после их Setup.
    /// </summary>
    public void Setup(StatsComponent stats, ManaComponent mana, HealthComponent health)
    {
        _stats = stats;
        _mana = mana;
        _health = health;
    }

    private HealthComponent? _health;

    /// <summary>Включает барьер с этими числами или убирает его (null). Тот же ресурс — ничего. Поднятый гаснет.</summary>
    public void SetDef(BarrierMoveDef? def)
    {
        if (def == _def && (def == null) == (_state == null))
            return;

        bool was = Available;
        DropState();
        _def = def;
        if (def != null)
            CreateState(def);
        if (IsNodeReady())
            SetPhysicsProcess(_state != null);
        UpdateSphere();
        if (Available != was)
            EmitSignalAvailableChanged(Available);
    }

    /// <summary>
    /// Поднимает барьер. Отказ (false) без траты маны: барьера нет, не подключён, уже поднят, идёт перезарядка,
    /// предел (BarrierCapacity) не положительный или маны меньше цены.
    /// </summary>
    public bool TryRaise()
    {
        if (_state == null || _stats == null || _mana == null || !_state.CanRaise)
            return false;
        float capacity = CurrentCapacity;
        if (capacity <= 0f || !_mana.CanSpend(_state.Rules.ManaCost))
            return false;
        if (!_mana.TrySpend(_state.Rules.ManaCost))
            return false;
        return _state.Raise(capacity);
    }

    /// <summary>Снимает поднятый барьер (смерть героя). Перезарядка идёт дальше.</summary>
    public void Cancel()
    {
        _state?.Cancel();
    }

    /// <summary>Перехват удара: поднятый барьер поглощает до остатка предела с любой стороны.</summary>
    public float Filter(float damage, Vector3 sourcePosition) => FilterHit(damage, new HitSource(sourcePosition));

    /// <summary>То же, что <see cref="Filter"/>, с полным источником удара: сигнал <see cref="Absorbed"/> знает точку.</summary>
    /// <remarks>
    /// Пока герой неуязвим (воскрешение, защитная вспышка), барьер удар не принимает: предел не тратится, событий
    /// барьера нет, удар идёт дальше и гасится неуязвимостью здоровья. Щит воина так не делает (поведение шага 6
    /// не менялось).
    /// </remarks>
    public float FilterHit(float damage, in HitSource source)
    {
        if (_state == null || !_state.IsActive || (_health != null && _health.IsInvulnerable))
            return damage;
        _lastSource = source.Position;
        return _state.Absorb(damage);
    }

    public override void _PhysicsProcess(double delta)
    {
        _state?.Tick((float)delta);
    }

    // Точка удара, который сейчас принимает состояние: событие Core её не знает.
    private Vector3 _lastSource;

    private void CreateState(BarrierMoveDef def)
    {
        try
        {
            _state = new BarrierState(def.ToSpec());
        }
        catch (ArgumentOutOfRangeException e)
        {
            GD.PushError($"{Name}: неверные числа в {def.Id}: {e.Message}. Барьера нет.");
            _state = null;
            return;
        }
        _state.Raised += OnStateRaised;
        _state.Absorbed += OnStateAbsorbed;
        _state.Ended += OnStateEnded;
    }

    private void DropState()
    {
        if (_state == null)
            return;
        _state.Cancel();
        _state.Raised -= OnStateRaised;
        _state.Absorbed -= OnStateAbsorbed;
        _state.Ended -= OnStateEnded;
        _state = null;
    }

    private void OnStateRaised(float capacity)
    {
        UpdateSphere();
        EmitSignalRaised(capacity);
    }

    private void OnStateAbsorbed(float absorbed, float left)
    {
        UpdateSphere();
        EmitSignalAbsorbed(absorbed, left, _lastSource);
    }

    private void OnStateEnded(bool broken)
    {
        UpdateSphere();
        EmitSignalEnded(broken);
    }

    private void UpdateSphere()
    {
        if (_sphere == null)
            return;
        _sphere.Visible = IsActive;
        if (IsActive && Capacity > 0f)
            _sphere.Transparency = _emptyTransparency * (1f - Left / Capacity);
    }
}
