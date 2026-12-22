---
tags: [класс]
---

# InputActions

Имена действий ввода в одном месте. Статический класс `Game.Shared.InputActions`, файл `shared/InputActions.cs`.

## Что в нём

| Константа | Действие |
|---|---|
| `MoveLeft` | `move_left` |
| `MoveRight` | `move_right` |
| `MoveUp` | `move_up` |
| `MoveDown` | `move_down` |
| `Attack` | `attack` |
| `Block` | `block` |
| `SwapWeapon` | `swap_weapon` (X) |
| `Ability1` | `ability_1` (Q) |
| `Ability2` | `ability_2` (E) |
| `Pause` | `pause` (Esc), меню паузы ([[Пауза]]) |
| `ToggleDebugPanel` | `toggle_debug_panel` (F3 или `` ` ``; на Mac F3 перехватывает система, если не включены стандартные F-клавиши) |
| `UiAccept`, `UiCancel`, `UiFocusNext`, `UiFocusPrev` | встроенные действия интерфейса Godot `ui_accept`, `ui_cancel`, `ui_focus_next`, `ui_focus_prev`: их нет в `[input]` `project.godot`, клавиши задаёт движок. `UiCancel` закрывает меню паузы и его подэкраны, остальные — клавиши, которые нельзя назначить игровым действиям ([[GameSettings]]) |

## Почему `static readonly`, а не `const`

Поля имеют тип `StringName` — это интернированная строка движка: сравнение идёт по указателю, а не по символам. В C# `const` бывает только у встроенных типов, поэтому здесь `static readonly`. Ближайший аналог в C++ — `static const` объект класса, а не `constexpr`.

Готовый экземпляр не создаётся заново при каждом вызове `Input.*`.

## Связи

- Сами действия и клавиши описаны в заметке [[Ввод]].
- Используют [[Hero]], [[DebugPanel]], [[RunAbilitiesController]] (Q/E), [[PauseMenu]], [[SettingsScreen]] и [[ControlsHint]] (`Pause`).

Какие из действий игрок может переназначить, задаёт `GameSettings.RebindableActions` ([[GameSettings]]).
