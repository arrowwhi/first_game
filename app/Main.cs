using Game.Core;
using Godot;

namespace Game.App;

/// <summary>Корень главной сцены. Пока только проверяет, что C# и сборка Core подключены.</summary>
public partial class Main : Node3D
{
    public override void _Ready()
    {
        GD.Print($"Main: сцена запущена, C# работает. {BuildInfo.Describe()}");
    }
}
