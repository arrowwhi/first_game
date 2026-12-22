using Godot;

namespace Game.Enemies;

/// <summary>
/// Держание дистанции для стрелка и мага: между EnemyDef.MinRange и EnemyDef.PreferredRange враг стоит лицом к цели
/// и атакует, когда может; ближе MinRange — отходит от цели по сетке и не атакует; дальше PreferredRange (с запасом
/// <see cref="_hysteresis"/>) — возвращается в погоню. Мелкий скелет это состояние не использует.
/// </summary>
[GlobalClass]
public partial class KeepDistanceState : EnemyState
{
    /// <summary>Куда, если цель ушла дальше PreferredRange. Обычно Chase.</summary>
    [Export] private EnemyState _chase = null!;

    /// <summary>Атака с места. Пусто — враг только держит дистанцию.</summary>
    [Export] private EnemyAttackState? _attack;

    /// <summary>
    /// Запас сверх PreferredRange, после которого враг возвращается в погоню, м. Без него на границе
    /// враг переключался бы между погоней и стойкой каждый кадр.
    /// </summary>
    [Export] private float _hysteresis = 0.5f;

    private bool _retreating;

    protected override void Enter()
    {
        _retreating = false;
        Enemy.PlayAnimation(Enemy.IdleAnimation);
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        EnemyDef def = Enemy.Def!;
        float distance = Enemy.HorizontalDistanceToTarget();

        if (distance > def.PreferredRange + _hysteresis)
            return _chase;

        // Слишком близко — сперва отойти, атаковать только с дистанции.
        bool retreat = def.MinRange > 0f && distance < def.MinRange;
        if (!retreat && _attack != null && _attack.CanStart(distance))
            return _attack;

        Vector3 targetPosition = Enemy.Target!.GlobalPosition;
        if (retreat)
        {
            // Точка на линии «цель → враг» на расстоянии PreferredRange от цели. Вне сетки агент ведёт
            // к ближайшей точке сетки, поэтому у стены враг просто останавливается.
            Vector3 away = Enemy.GlobalPosition - targetPosition;
            away.Y = 0f;
            Vector3 direction = away.LengthSquared() > 1e-4f ? away.Normalized() : Enemy.GlobalBasis.Z;
            Enemy.NavigateTo(targetPosition + direction * def.PreferredRange);
        }
        else
        {
            Enemy.FaceTarget((float)delta);
        }

        if (retreat != _retreating)
        {
            _retreating = retreat;
            Enemy.PlayAnimation(retreat ? Enemy.MoveAnimation : Enemy.IdleAnimation);
        }

        return null;
    }
}
