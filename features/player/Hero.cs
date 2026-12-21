using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>Герой: бег на WASD, поворот к курсору, смешивание анимаций по скорости.</summary>
public partial class Hero : CharacterBody3D
{
    [Export] private float _moveSpeed = 6f;

    /// <summary>Если курсор ближе к герою, чем это расстояние (м), направление взгляда не меняется.</summary>
    [Export] private float _aimDeadZone = 0.3f;

    /// <summary>Скорость сглаживания параметра смешивания анимаций, 1/с. Больше — резче.</summary>
    [Export] private float _blendSmoothing = 10f;

    [Export] private AnimationTree _animationTree = null!;

    private static readonly StringName BlendPositionParam = "parameters/blend_position";

    private Vector2 _blendPosition;

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        Move(dt);
        AimAtScreenPoint(GetViewport().GetMousePosition());
        UpdateAnimation(dt);
    }

    /// <summary>Поворачивает героя к точке на уровне его ног, которая видна под экранной точкой.</summary>
    public void AimAtScreenPoint(Vector2 screenPoint)
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera == null)
            return;

        var plane = new Plane(Vector3.Up, GlobalPosition.Y);
        Vector3? hit = plane.IntersectsRay(camera.ProjectRayOrigin(screenPoint), camera.ProjectRayNormal(screenPoint));
        if (hit is not Vector3 point)
            return;

        Vector3 toPoint = point - GlobalPosition;
        toPoint.Y = 0f;
        if (toPoint.Length() < _aimDeadZone)
            return;

        // Перед героя — локальная −Z (соглашение Godot). Поворот на угол a вокруг Y
        // переводит −Z в (−sin a, 0, −cos a), отсюда a = atan2(−x, −z).
        Rotation = new Vector3(0f, Mathf.Atan2(-toPoint.X, -toPoint.Z), 0f);
    }

    private void Move(float dt)
    {
        // GetVector нормирует длину до 1, поэтому по диагонали герой не быстрее.
        // Камера не вращается: «вверх по экрану» — это всегда мировая −Z.
        Vector2 input = Input.GetVector(InputActions.MoveLeft, InputActions.MoveRight, InputActions.MoveUp, InputActions.MoveDown);

        Vector3 velocity = Velocity;
        velocity.X = input.X * _moveSpeed;
        velocity.Z = input.Y * _moveSpeed;
        if (IsOnFloor())
            velocity.Y = 0f;
        else
            velocity += GetGravity() * dt;

        Velocity = velocity;
        MoveAndSlide();
    }

    private void UpdateAnimation(float dt)
    {
        // Скорость в осях героя: X — вправо, Y — вперёд (локальная −Z).
        Vector3 local = GlobalBasis.Inverse() * Velocity;
        // При нулевой скорости бега делить нельзя: 0/0 даёт NaN, а Lerp от NaN уже не восстановится.
        Vector2 target = _moveSpeed > 0f ? new Vector2(local.X, -local.Z) / _moveSpeed : Vector2.Zero;

        // Экспоненциальное сглаживание: доля пути за кадр не зависит от частоты кадров.
        _blendPosition = _blendPosition.Lerp(target, 1f - Mathf.Exp(-_blendSmoothing * dt));
        _animationTree.Set(BlendPositionParam, _blendPosition);
    }
}
