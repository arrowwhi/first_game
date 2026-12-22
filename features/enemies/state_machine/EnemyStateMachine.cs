using Godot;

namespace Game.Enemies;

/// <summary>
/// Конечный автомат врага: дочерний узел корня Enemy, его дети — состояния (<see cref="EnemyState"/>).
/// Сам кадров не считает: каждый физический кадр его зовёт Enemy. Обычные переходы выбирают состояния
/// (возвращаемым значением), общие для всех — машина: попадание (оглушение), смерть, пропажа цели (покой).
/// </summary>
[GlobalClass]
public partial class EnemyStateMachine : Node
{
    /// <summary>С чего враг начинает. Обычно Idle.</summary>
    [Export] private EnemyState _initialState = null!;

    /// <summary>Куда уходит враг, когда цель умерла или удалена.</summary>
    [Export] private EnemyState _idleState = null!;

    /// <summary>Оглушение после попадания. Пусто — попадания врага не прерывают.</summary>
    [Export] private EnemyState? _hitStunState;

    /// <summary>Смерть. Из неё переходов нет.</summary>
    [Export] private EnemyState _deadState = null!;

    private Enemy? _enemy;
    private EnemyState? _current;

    /// <summary>Текущее состояние; null до Setup.</summary>
    public EnemyState? Current => _current;

    /// <summary>Враг мёртв: машина в состоянии смерти и больше не переходит.</summary>
    public bool IsDead => _current != null && _current == _deadState;

    /// <summary>
    /// Раздаёт ссылку на врага всем дочерним состояниям и входит в начальное. Зовёт Enemy в своём _Ready.
    /// Возвращает false и пишет ошибку, если в сцене не заданы обязательные состояния.
    /// </summary>
    public bool Setup(Enemy enemy)
    {
        if (_initialState == null || _idleState == null || _deadState == null)
        {
            GD.PushError($"{enemy.Name}: у {Name} не заданы _initialState, _idleState или _deadState.");
            return false;
        }

        _enemy = enemy;
        // Состояния — дети машины, вызов идёт вниз по дереву. Состояние, лежащее не под машиной, Setup не получит.
        foreach (Node child in GetChildren())
        {
            if (child is EnemyState state)
                state.Setup(enemy);
        }

        ChangeState(_initialState);
        return true;
    }

    /// <summary>Кадр физики живого врага: общий переход «цели нет → покой», потом кадр текущего состояния.</summary>
    public void PhysicsUpdate(double delta)
    {
        if (_current == null || _enemy == null || IsDead)
            return;

        if (_current.RequiresTarget && !_enemy.HasLiveTarget)
        {
            ChangeState(_idleState);
            return;
        }

        EnemyState updated = _current;
        EnemyState? next = updated.UpdateState(delta);
        // Внутри кадра состояния могло прийти общее событие (удар по площади убил цель → покой).
        // Тогда переход, который вернуло старое состояние, уже не нужен.
        if (next != null && _current == updated)
            ChangeState(next);
    }

    /// <summary>Попадание по живому врагу: оглушение, если оно есть и текущее состояние позволяет. Повторное попадание начинает оглушение заново.</summary>
    public void HandleHit()
    {
        if (_current == null || IsDead || _hitStunState == null || !_current.CanBeInterruptedByHit)
            return;

        ChangeState(_hitStunState);
    }

    /// <summary>Цель умерла или удалена: из состояний, которым нужна цель, — сразу в покой (замах обрывается).</summary>
    public void HandleTargetLost()
    {
        if (_current == null || IsDead || !_current.RequiresTarget)
            return;

        ChangeState(_idleState);
    }

    /// <summary>Смерть врага: выход из текущего состояния (его зоны выключаются) и вход в состояние смерти.</summary>
    public void HandleDeath()
    {
        if (IsDead)
            return;

        ChangeState(_deadState);
    }

    // Выход из старого всегда, даже если новое то же самое: так повторное попадание перезапускает оглушение.
    private void ChangeState(EnemyState next)
    {
        _current?.ExitState();
        _current = next;
        _current.EnterState();
    }
}
