using Godot;

namespace Game.Enemies;

/// <summary>
/// Держание дистанции для стрелка и мага: между EnemyDef.MinRange и EnemyDef.PreferredRange враг стоит лицом к цели
/// и атакует, когда может; ближе MinRange — отходит от цели по сетке и не атакует; дальше PreferredRange (с запасом
/// <see cref="_hysteresis"/>) — возвращается в погоню. Если отход не помогает (враг упёрся в стену или цель его
/// догоняет), через <see cref="_stuckTime"/> он атакует и вблизи. Мелкий скелет это состояние не использует.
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

    /// <summary>
    /// Сколько секунд отход может не давать прироста дистанции, прежде чем враг атакует вблизи. Без этого
    /// стрелок, зажатый в угол или догоняемый героем, никогда не стрелял бы.
    /// </summary>
    [Export] private float _stuckTime = 1f;

    /// <summary>Прирост дистанции за отход, м, который считается успехом и снова запускает отсчёт _stuckTime.</summary>
    [Export] private float _stuckProgress = 0.25f;

    private bool _retreating;
    private float _retreatBestDistance;
    private float _retreatStuckFor;

    protected override void Enter()
    {
        _retreating = false;
        _retreatStuckFor = 0f;
        Enemy.PlayAnimation(Enemy.IdleAnimation);
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        EnemyDef def = Enemy.Def!;
        float distance = Enemy.HorizontalDistanceToTarget();

        if (distance > def.PreferredRange + _hysteresis)
            return _chase;

        // Слишком близко — сперва отойти, атаковать только с дистанции. Если отход застрял — атаковать вблизи.
        bool retreat = def.MinRange > 0f && distance < def.MinRange;
        bool cornered = retreat && UpdateRetreatProgress(distance, (float)delta);
        if ((!retreat || cornered) && _attack != null && _attack.CanStart(distance))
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

    // Считает, сколько отход идёт без прироста дистанции на _stuckProgress. true — враг застрял.
    private bool UpdateRetreatProgress(float distance, float delta)
    {
        if (!_retreating || distance >= _retreatBestDistance + _stuckProgress)
        {
            // Начало отхода или заметный прирост дистанции: отсчёт заново от текущей дистанции.
            _retreatBestDistance = distance;
            _retreatStuckFor = 0f;
            return false;
        }

        _retreatStuckFor += delta;
        return _retreatStuckFor >= _stuckTime;
    }
}
