using Godot;

namespace Game.App;

/// <summary>Корень главной сцены. Пока только сообщает, что сцена запустилась.</summary>
public partial class Main : Node3D
{
    public override void _Ready()
    {
        GD.Print("Main: сцена запущена, C# работает.");
    }
}
