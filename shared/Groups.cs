using Godot;

namespace Game.Shared;

/// <summary>Имена групп узлов (Node.AddToGroup, Node.IsInGroup, SceneTree.GetNodesInGroup).</summary>
public static class Groups
{
    // Как в InputActions: StringName не бывает const, поэтому static readonly (в C++ — static const объект).
    public static readonly StringName Hero = "hero";
    public static readonly StringName Enemies = "enemies";
}
