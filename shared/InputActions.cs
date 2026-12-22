using Godot;

namespace Game.Shared;

/// <summary>Имена действий ввода из настроек проекта (раздел [input] в project.godot).</summary>
public static class InputActions
{
    // StringName — интернированная строка движка; const у неё быть не может, поэтому static readonly.
    // Готовый экземпляр не создаётся заново при каждом вызове Input.*.
    public static readonly StringName MoveLeft = "move_left";
    public static readonly StringName MoveRight = "move_right";
    public static readonly StringName MoveUp = "move_up";
    public static readonly StringName MoveDown = "move_down";
    public static readonly StringName Attack = "attack";

    /// <summary>Показать или скрыть отладочную панель (F3).</summary>
    public static readonly StringName ToggleDebugPanel = "toggle_debug_panel";
}
