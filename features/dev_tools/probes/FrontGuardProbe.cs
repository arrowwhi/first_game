using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Перехватчик для сценария checks/enemies/warrior_and_elite.gd (рывок элиты в щит): поглощает удары спереди мишени
/// в секторе 120°, как щит героя. Ставится на зону получения урона мишени через <see cref="InstallOn"/>.
/// Ни в одной сцене не стоит, сценарий создаёт его сам.
/// </summary>
public partial class FrontGuardProbe : Node, IHitGuard
{
    private Node3D? _wearer;

    /// <summary>Ставит себя перехватчиком зоны получения урона; «перед» — локальная −Z носителя.</summary>
    public void InstallOn(HurtboxComponent hurtbox, Node3D wearer)
    {
        _wearer = wearer;
        hurtbox.Guard = this;
    }

    public float Filter(float damage, Vector3 sourcePosition)
    {
        if (_wearer == null || !IsInstanceValid(_wearer))
            return damage;

        Vector3 toSource = sourcePosition - _wearer.GlobalPosition;
        toSource.Y = 0f;
        if (toSource.LengthSquared() < 1e-4f)
            return 0f;

        Vector3 forward = -_wearer.GlobalBasis.Z;
        forward.Y = 0f;
        bool inFront = forward.Normalized().Dot(toSource.Normalized()) >= Mathf.Cos(Mathf.DegToRad(60f));
        return inFront ? 0f : damage;
    }
}
