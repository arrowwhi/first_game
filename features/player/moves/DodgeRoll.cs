using System;
using Game.Core.Combat;
using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>
/// Перекат героя — приём лучника на ПКМ (DESIGN.md, 6.6). Держит таймеры Core (<see cref="DodgeRollState"/>) и на время
/// рывка делает героя неуязвимым (<see cref="HealthComponent.InvulnerableFor"/>), а тело героя — проходящим сквозь
/// врагов (из маски тела убирается слой enemy, после рывка маска прежняя). Сквозь стены рывок не идёт: тело двигает
/// обычный MoveAndSlide героя со скоростью <see cref="Velocity"/>.
/// Есть ли перекат, задаёт <see cref="DodgeRollMoveDef"/> (<see cref="SetDef"/>): без него переката нет.
/// Когда начинать и куда, решает герой; перекат только отказывает, если начать нельзя (идёт рывок или перезарядка).
/// Таймеры идут в _PhysicsProcess: на паузе дерева стоят.
/// </summary>
public partial class DodgeRoll : Node
{
    /// <summary>Рывок начался: направление по горизонтали, длина 1.</summary>
    [Signal] public delegate void StartedEventHandler(Vector3 direction);

    /// <summary>Рывок кончился (по времени или отменой): маска тела уже прежняя.</summary>
    [Signal] public delegate void EndedEventHandler();

    /// <summary>Перекат появился (задан DodgeRollMoveDef) или пропал.</summary>
    [Signal] public delegate void AvailableChangedEventHandler(bool available);

    /// <summary>Числа переката. Пусто — переката нет. Обычно задаёт герой через <see cref="SetDef"/>.</summary>
    [Export] private DodgeRollMoveDef? _def;

    private DodgeRollState? _state;
    private CharacterBody3D? _body;
    private HealthComponent? _health;
    private Vector3 _direction;

    // Маска тела до рывка: после рывка возвращается именно она, а не «маска плюс слой enemy».
    private uint _savedMask;
    private bool _maskChanged;

    /// <summary>Есть ли перекат: задан <see cref="DodgeRollMoveDef"/> с верными числами.</summary>
    public bool Available => _state != null;

    public DodgeRollMoveDef? Def => _state != null ? _def : null;

    public bool IsRolling => _state?.IsRolling ?? false;

    /// <summary>Сколько секунд рывку осталось; 0 — рывка нет.</summary>
    public float TimeLeft => _state?.TimeLeft ?? 0f;

    /// <summary>Сколько секунд до следующего рывка; 0 — можно.</summary>
    public float CooldownLeft => _state?.CooldownLeft ?? 0f;

    /// <summary>Полная перезарядка, с. Без переката — 0.</summary>
    public float Cooldown => _state?.Rules.Cooldown ?? 0f;

    /// <summary>Направление текущего (или последнего) рывка, длина 1.</summary>
    public Vector3 Direction => _direction;

    /// <summary>Скорость тела во время рывка по горизонтали, м/с; без рывка — нулевой вектор.</summary>
    public Vector3 Velocity => IsRolling ? _direction * _state!.Rules.Speed : Vector3.Zero;

    public override void _Ready()
    {
        // _def из сцены: состояние создаётся сразу, иначе — в SetDef.
        if (_def != null && _state == null)
            CreateState(_def);
        SetPhysicsProcess(_state != null);
    }

    public override void _ExitTree()
    {
        // Маска принадлежит телу героя: уходя из дерева посреди рывка, возвращаем её.
        RestoreMask();
    }

    /// <summary>
    /// Подключает тело героя (его маску рывок меняет) и здоровье (неуязвимость). Звать из _Ready героя.
    /// </summary>
    public void Setup(CharacterBody3D body, HealthComponent health)
    {
        _body = body;
        _health = health;
    }

    /// <summary>
    /// Включает перекат с этими числами или убирает его (null). Тот же ресурс — ничего. Идущий рывок обрывается,
    /// перезарядка начинается заново с нуля.
    /// </summary>
    public void SetDef(DodgeRollMoveDef? def)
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
        if (Available != was)
            EmitSignalAvailableChanged(Available);
    }

    /// <summary>
    /// Начинает рывок в направлении <paramref name="direction"/> (берётся горизонталь). Отказ (false): переката нет,
    /// не подключено тело, направление нулевое, идёт рывок или перезарядка.
    /// </summary>
    public bool TryStart(Vector3 direction)
    {
        if (_state == null || _body == null || _health == null)
            return false;
        direction.Y = 0f;
        if (direction.LengthSquared() < 1e-8f || !_state.Start())
            return false;

        _direction = direction.Normalized();
        _health.InvulnerableFor(_state.Rules.Duration);
        if (_def!.PassThroughEnemies && !_maskChanged)
        {
            _savedMask = _body.CollisionMask;
            _body.CollisionMask &= ~Layers.Enemy;
            _maskChanged = true;
        }
        EmitSignalStarted(_direction);
        return true;
    }

    /// <summary>Обрывает рывок (смерть героя): маска тела прежняя, перезарядка идёт дальше.</summary>
    public void Cancel()
    {
        _state?.Cancel();
    }

    public override void _PhysicsProcess(double delta)
    {
        // Узел — ребёнок героя: его кадр идёт после кадра героя (CLAUDE.md, «Проверено на шаге 11»), поэтому в кадре начала
        // герой уже сдвинулся на первый шаг рывка, и за 0,3 с при 60 кадрах шагов ровно 18.
        _state?.Tick((float)delta);
    }

    private void CreateState(DodgeRollMoveDef def)
    {
        try
        {
            _state = new DodgeRollState(def.ToSpec());
        }
        catch (ArgumentOutOfRangeException e)
        {
            GD.PushError($"{Name}: неверные числа в {def.Id}: {e.Message}. Переката нет.");
            _state = null;
            return;
        }
        _state.Ended += OnStateEnded;
    }

    private void DropState()
    {
        if (_state == null)
            return;
        _state.Cancel();
        _state.Ended -= OnStateEnded;
        _state = null;
    }

    private void OnStateEnded()
    {
        RestoreMask();
        EmitSignalEnded();
    }

    private void RestoreMask()
    {
        if (!_maskChanged)
            return;
        _maskChanged = false;
        if (_body != null && IsInstanceValid(_body))
            _body.CollisionMask = _savedMask;
    }
}
