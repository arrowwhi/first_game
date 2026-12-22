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
| `ToggleDebugPanel` | `toggle_debug_panel` (F3 или `` ` ``; на Mac F3 перехватывает система, если не включены стандартные F-клавиши) |

## Почему `static readonly`, а не `const`

Поля имеют тип `StringName` — это интернированная строка движка: сравнение идёт по указателю, а не по символам. В C# `const` бывает только у встроенных типов, поэтому здесь `static readonly`. Ближайший аналог в C++ — `static const` объект класса, а не `constexpr`.

Готовый экземпляр не создаётся заново при каждом вызове `Input.*`.

## Связи

- Сами действия и клавиши описаны в заметке [[Ввод]].
- Используют [[Hero]], [[DebugPanel]] и [[RunAbilitiesController]] (Q/E).

## Что добавится

Действие `pause` появится вместе с механикой, которой оно нужно.
