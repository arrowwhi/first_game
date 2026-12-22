using Godot;

namespace Game.Enemies;

/// <summary>
/// Держание дистанции стрелка: всё поведение общего <see cref="KeepDistanceState"/> (стоять между MinRange
/// и PreferredRange, отходить от подошедшей цели, стрелять вблизи, если зажат) плюс выход на линию огня.
/// Если стена или колонна закрывает цель дольше <see cref="_blockedTime"/>, стрелок уходит в
/// <see cref="_reposition"/> искать место, откуда цель видно, а не стоит, глядя в стену.
/// </summary>
/// <remarks>
/// Ставится в сцене стрелка вместо скрипта базового узла KeepDistance: наследуемая сцена может заменить скрипт
/// узла наследником, и поля базового класса, заданные в enemy.tscn (_chase, _hysteresis…), продолжают работать.
/// Общий KeepDistanceState не меняется, его переходы (погоня, выстрел) решает база.
/// </remarks>
// Наследник обычного (не абстрактного) состояния: как public-наследник класса в C++ с переопределёнными
// виртуальными функциями, база вызывается явно через base.
[GlobalClass]
public partial class ArcherKeepDistanceState : KeepDistanceState
{
    private const float TimeEpsilon = 1e-4f;

    /// <summary>Куда, если цель закрыта стеной. Обычно Reposition.</summary>
    [Export] private EnemyState _reposition = null!;

    /// <summary>Выстрел стрелка: по нему проверяется линия огня.</summary>
    [Export] private RangedAttackState _shot = null!;

    /// <summary>
    /// Сколько секунд подряд цель должна быть закрыта, чтобы стрелок пошёл искать линию огня. Защита от
    /// дёрганья, когда цель на миг заходит за край колонны.
    /// </summary>
    [Export] private float _blockedTime = 0.3f;

    private float _blockedFor;

    protected override void Enter()
    {
        base.Enter();
        _blockedFor = 0f;
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        // Сначала общие переходы: цель ушла далеко — погоня, выстрел возможен — выстрел.
        EnemyState? next = base.PhysicsUpdate(delta);
        if (next != null)
            return next;

        _blockedFor = _shot.HasLineOfFire() ? 0f : _blockedFor + (float)delta;
        return _blockedFor + TimeEpsilon >= _blockedTime ? _reposition : null;
    }
}
