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

    /// <summary>Поднять щит, пока зажато (ПКМ). Работает только с оружием ближнего боя.</summary>
    public static readonly StringName Block = "block";

    /// <summary>Взять в руки оружие другого слота (X).</summary>
    public static readonly StringName SwapWeapon = "swap_weapon";

    /// <summary>Применяемая способность в слоте Q (клавиша Q).</summary>
    public static readonly StringName Ability1 = "ability_1";

    /// <summary>Применяемая способность в слоте E (клавиша E).</summary>
    public static readonly StringName Ability2 = "ability_2";

    /// <summary>Открыть или закрыть меню паузы в заходе (Esc). Игрок может переназначить.</summary>
    public static readonly StringName Pause = "pause";

    /// <summary>Показать или скрыть отладочную панель (F3).</summary>
    public static readonly StringName ToggleDebugPanel = "toggle_debug_panel";

    // Встроенные действия интерфейса Godot: их нет в разделе [input] project.godot, движок задаёт их сам
    // (клавиши видны в InputMap). Игра их не переназначает.

    /// <summary>Встроенное действие Godot: нажать кнопку в фокусе (Enter, пробел, Enter цифрового блока).</summary>
    public static readonly StringName UiAccept = "ui_accept";

    /// <summary>Встроенное действие Godot: отмена, закрыть окно (Esc).</summary>
    public static readonly StringName UiCancel = "ui_cancel";

    /// <summary>Встроенное действие Godot: фокус на следующий элемент интерфейса (Tab).</summary>
    public static readonly StringName UiFocusNext = "ui_focus_next";

    /// <summary>Встроенное действие Godot: фокус на предыдущий элемент интерфейса (Shift+Tab).</summary>
    public static readonly StringName UiFocusPrev = "ui_focus_prev";
}
