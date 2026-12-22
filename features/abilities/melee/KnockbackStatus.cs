using Game.Enemies;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Отброс врага способностью: узел без сцены, дочерний врагу, живёт <see cref="Duration"/> секунд. Каждый физический
/// кадр после кадра врага двигает его тело ещё раз — Velocity отброса и MoveAndSlide, затем прежняя Velocity врага
/// возвращается. Скорость линейно спадает до нуля. Автомат врага при этом работает как обычно (гонится, бьёт),
/// просто тело сносит назад; стена останавливает отброс, как любое движение врага (MoveAndSlide).
/// Код врагов не меняется — как <see cref="SlowStatus"/>. Отброс прекращается, если враг умер или начал рывок.
/// </summary>
public partial class KnockbackStatus : Node
{
    private Enemy? _enemy;
    private Vector3 _velocity;
    private float _duration;
    private float _elapsed;

    /// <summary>Начальная скорость отброса, м/с (по горизонтали).</summary>
    public Vector3 StartVelocity => _velocity;

    /// <summary>Длительность отброса, с.</summary>
    public float Duration => _duration;

    /// <summary>Сколько секунд отброса осталось.</summary>
    public float TimeLeft => Mathf.Max(_duration - _elapsed, 0f);

    /// <summary>
    /// Отбросить врага: скорость <paramref name="velocity"/> (берётся горизонтальная часть) спадает до нуля за
    /// <paramref name="duration"/> с. Отброс уже идёт — начинается заново с новыми числами (второй не добавляется).
    /// Враг мёртв, вне дерева, скорость нулевая или длительность не положительная — ничего, null.
    /// </summary>
    public static KnockbackStatus? Apply(Enemy enemy, Vector3 velocity, float duration)
    {
        velocity.Y = 0f;
        if (!IsInstanceValid(enemy) || !enemy.IsInsideTree() || enemy.IsDead || duration <= 0f || velocity.IsZeroApprox())
            return null;

        foreach (Node child in enemy.GetChildren())
        {
            if (child is KnockbackStatus running && !running.IsQueuedForDeletion())
            {
                running.Restart(velocity, duration);
                return running;
            }
        }

        var status = new KnockbackStatus { Name = nameof(KnockbackStatus) };
        status._enemy = enemy;
        status.Restart(velocity, duration);
        // Узел врага: уходит вместе с ним, снимать нечего.
        enemy.AddChild(status);
        return status;
    }

    private void Restart(Vector3 velocity, float duration)
    {
        _velocity = velocity;
        _duration = duration;
        _elapsed = 0f;
    }

    // Дочерний узел обрабатывается после родителя: кадр врага (его состояние и MoveAndSlide) уже прошёл.
    public override void _PhysicsProcess(double delta)
    {
        if (_enemy == null || !IsInstanceValid(_enemy) || _enemy.IsDead || !KnockbackEffect.CanKnockBack(_enemy))
        {
            QueueFree();
            return;
        }

        float dt = (float)delta;
        float factor = _duration > 0f ? 1f - _elapsed / _duration : 0f;
        _elapsed += dt;
        if (factor <= 0f)
        {
            QueueFree();
            return;
        }

        // Своя скорость на один MoveAndSlide, потом прежняя: вертикаль и скорость, которую задал кадр врага, не теряются.
        Vector3 saved = _enemy.Velocity;
        _enemy.Velocity = _velocity * factor;
        _enemy.MoveAndSlide();
        _enemy.Velocity = saved;

        if (_elapsed >= _duration)
            QueueFree();
    }
}
