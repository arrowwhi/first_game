using Godot;

namespace Game.Abilities;

/// <summary>
/// Линия цепной молнии между двумя точками: тонкий светящийся цилиндр, который тает за <see cref="_lifetime"/>
/// и удаляется. Только картинка, урона не наносит. Кладёт её <see cref="ChainLightningEffect"/> в узел снарядов.
/// </summary>
public partial class ChainLightningBolt : Node3D
{
    /// <summary>Сетка линии: цилиндр высотой 1 м вдоль локальной Y.</summary>
    [Export] private GeometryInstance3D _mesh = null!;

    /// <summary>Сколько видна линия, с.</summary>
    [Export] private float _lifetime = 0.3f;

    private float _elapsed;

    /// <summary>Длина линии, м. Для проверок.</summary>
    public float Length { get; private set; }

    /// <summary>Растянуть линию от точки до точки (в мире). Звать после добавления в дерево.</summary>
    public void Setup(Vector3 from, Vector3 to)
    {
        Vector3 along = to - from;
        Length = along.Length();
        GlobalPosition = (from + to) * 0.5f;
        if (Length < 1e-3f)
        {
            Visible = false;
            return;
        }

        // Базис из трёх осей-столбцов: Y — вдоль отрезка длиной Length (цилиндр растягивается), X и Z — поперёк.
        Vector3 y = along / Length;
        Vector3 x = y.Cross(Vector3.Up);
        x = x.LengthSquared() < 1e-6f ? Vector3.Right : x.Normalized();
        Vector3 z = x.Cross(y).Normalized();
        GlobalBasis = new Basis(x, y * Length, z);
    }

    public override void _PhysicsProcess(double delta)
    {
        _elapsed += (float)delta;
        // Transparency узла — своя у каждого экземпляра, общий материал не меняется.
        _mesh.Transparency = _lifetime > 0f ? Mathf.Clamp(_elapsed / _lifetime, 0f, 1f) : 1f;
        if (_elapsed >= _lifetime)
            QueueFree();
    }
}
