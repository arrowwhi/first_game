using Godot;

namespace Game.Abilities;

/// <summary>
/// Вспышка лечения: светящийся столб вокруг героя, тает за <see cref="_time"/> секунд и удаляет себя.
/// Только оформление, урона и логики нет. Кладётся дочерним узлом героя (идёт вместе с ним).
/// </summary>
public partial class HealFlash : Node3D
{
    /// <summary>Что тает: меш вспышки.</summary>
    [Export] private GeometryInstance3D _mesh = null!;

    /// <summary>Сколько видна вспышка, с.</summary>
    [Export] private float _time = 0.6f;

    private float _elapsed;

    public override void _PhysicsProcess(double delta)
    {
        // Отсчёт по кадрам физики, как у удара по площади. Transparency — своя у узла, общий материал не меняется.
        _elapsed += (float)delta;
        _mesh.Transparency = _time > 0f ? Mathf.Clamp(_elapsed / _time, 0f, 1f) : 1f;
        if (_elapsed >= _time)
        {
            SetPhysicsProcess(false);
            QueueFree();
        }
    }
}
