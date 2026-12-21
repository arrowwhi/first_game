using Godot;

namespace Game.Player;

/// <summary>Камера под фиксированным углом, плавно едет за целью и не вращается.</summary>
public partial class FollowCamera : Camera3D
{
    [Export] private Node3D _target = null!;

    /// <summary>Наклон вниз от горизонта, градусы.</summary>
    [Export] private float _pitchDegrees = 55f;

    /// <summary>Расстояние от камеры до цели вдоль луча взгляда, м.</summary>
    [Export] private float _distance = 14f;

    /// <summary>Скорость догоняния цели, 1/с. Больше — жёстче.</summary>
    [Export] private float _followSmoothing = 8f;

    public override void _Ready()
    {
        RotationDegrees = new Vector3(-_pitchDegrees, 0f, 0f);
        GlobalPosition = DesiredPosition();
    }

    // Двигаем в физическом кадре, как и героя: иначе при частоте экрана выше 60 Гц герой дрожит относительно камеры.
    // Камера стоит в дереве после героя и обрабатывается после него.
    public override void _PhysicsProcess(double delta)
    {
        float weight = 1f - Mathf.Exp(-_followSmoothing * (float)delta);
        GlobalPosition = GlobalPosition.Lerp(DesiredPosition(), weight);
    }

    private Vector3 DesiredPosition()
    {
        // Камера смотрит вдоль своей −Z; отходим от цели назад (+Z) и вверх.
        float pitch = Mathf.DegToRad(_pitchDegrees);
        var offset = new Vector3(0f, Mathf.Sin(pitch), Mathf.Cos(pitch)) * _distance;
        return _target.GlobalPosition + offset;
    }
}
