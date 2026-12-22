using System.Collections.Generic;
using Godot;

namespace Game.Shared;

/// <summary>
/// Подписи клавиш для игрока: «действие → текст клавиши или кнопки мыши» по текущим привязкам <see cref="InputMap"/>.
/// Общие правила для всех, кто показывает клавиши: экрана настроек и подсказки управления в меню (фича menu),
/// подсказки в бою (фича hud). Лежит в shared/, потому что соседние фичи друг друга не видят.
/// <para>
/// Клавиша по физическому положению называется по латинской раскладке (W, A, S, D), как на большинстве клавиатур;
/// <see cref="OS.GetKeycodeString"/> даёт имя движка: «Escape», «Space», «Shift». Кнопки мыши — «ЛКМ», «ПКМ».
/// Тексты здесь, а не в сцене: их читают несколько экранов, как названия характеристик в <see cref="ItemTextFormat"/>.
/// </para>
/// </summary>
// static class — набор функций без состояния, как функции в namespace C++. Привязки читаются каждый раз заново:
// после переназначения в настройках подпись сразу новая.
public static class InputHints
{
    /// <summary>Действию ничего не назначено.</summary>
    public const string Unbound = "—";

    public const string MouseLeft = "ЛКМ";
    public const string MouseRight = "ПКМ";
    public const string MouseMiddle = "Колёсико";

    /// <summary>Другая кнопка мыши: {0} — номер.</summary>
    public const string MouseOtherFormat = "Кнопка мыши {0}";

    /// <summary>Разделитель клавиш движения, если хоть одна из них длиннее буквы («Up/Left/Down/Right»).</summary>
    public const string MoveSeparator = "/";

    /// <summary>Первая привязка действия; <c>null</c> — действия нет или оно без клавиши.</summary>
    public static InputEvent? BindingOf(StringName action)
    {
        if (!InputMap.HasAction(action))
            return null;
        var events = InputMap.ActionGetEvents(action);
        return events.Count > 0 ? events[0] : null;
    }

    /// <summary>Название клавиши или кнопки мыши для игрока; <c>null</c> — <see cref="Unbound"/>.</summary>
    public static string Describe(InputEvent? binding)
    {
        switch (binding)
        {
            case InputEventKey key:
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                return OS.GetKeycodeString(code);
            case InputEventMouseButton mouse:
                return mouse.ButtonIndex switch
                {
                    MouseButton.Left => MouseLeft,
                    MouseButton.Right => MouseRight,
                    MouseButton.Middle => MouseMiddle,
                    _ => string.Format(MouseOtherFormat, (int)mouse.ButtonIndex),
                };
            default:
                return Unbound;
        }
    }

    /// <summary>Подпись первой клавиши действия.</summary>
    public static string KeyOf(StringName action) => Describe(BindingOf(action));

    /// <summary>
    /// Клавиши движения одной подписью в порядке вверх, влево, вниз, вправо: «WASD», если все четыре — буквы,
    /// иначе через <see cref="MoveSeparator"/> («Up/Left/Down/Right»).
    /// </summary>
    public static string MoveKeys()
    {
        var keys = new List<string>
        {
            KeyOf(InputActions.MoveUp),
            KeyOf(InputActions.MoveLeft),
            KeyOf(InputActions.MoveDown),
            KeyOf(InputActions.MoveRight),
        };
        bool letters = keys.TrueForAll(k => k.Length == 1);
        return string.Join(letters ? "" : MoveSeparator, keys);
    }
}
