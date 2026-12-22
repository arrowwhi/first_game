using Godot;

namespace Game.Enemies;

/// <summary>
/// Погоня с рывком: выбор «удар или рывок». Если рывок готов, цель в окне DashMinRange…DashMaxRange и между
/// ними нет стены — переход в рывок (<see cref="_dash"/>). Иначе — обычная погоня (<see cref="ChaseState"/>):
/// бег к цели и обычный удар в AttackRange. DashMinRange больше AttackRange, поэтому вплотную враг бьёт, а не рвётся.
/// </summary>
// Наследник общего ChaseState: его поля (_attack, _keepDistance) и логика остаются, а base.PhysicsUpdate —
// как вызов Base::PhysicsUpdate() из переопределения в C++.
[GlobalClass]
public partial class DashChaseState : ChaseState
{
    /// <summary>Рывок. Пусто — обычная погоня.</summary>
    [Export] private DashState? _dash;

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        if (_dash != null && _dash.CanStart(Enemy.HorizontalDistanceToTarget()))
            return _dash;

        return base.PhysicsUpdate(delta);
    }
}
