---
tags: [класс, сцена, интерфейс, виджет]
---

# BindingRow

Строка «действие — клавиша». Виджет: класс `Game.Menu.BindingRow : HBoxContainer`, файлы `features/menu/settings/BindingRow.cs` и `binding_row.tscn`. В [[SettingsScreen]] клавиша — кнопка, щелчок по ней шлёт сигнал `ChangeClicked(action)`; в [[ControlsHint]] (`Editable = false`) — надпись.

| Свойство | Смысл |
|---|---|
| `Action` | действие из [[InputActions]] |
| `Title` | название для игрока, задаётся у экземпляра в сцене экрана («Движение вверх», «Способность 1») |
| `Editable` | кнопка или надпись |

Привязку строке передаёт экран: `ShowBinding(InputEvent?)`; сама строка `InputMap` не читает и не меняет. `ShowWaiting()` — надпись «Нажмите…» (`[Export]`-поле `_waitingText`, значение в `binding_row.tscn`). Имя клавиши строка берёт у общего помощника [[InputHints]] (`InputHints.Describe`): «W», «Escape», «ЛКМ», «ПКМ», «—» — по тем же правилам, что у подсказки управления в бою [[ControlsTip]].

Для проверок: `KeyText`, `KeyButton`.

## Связи

- [[SettingsScreen]], [[ControlsHint]], [[GameSettings]], [[InputHints]].
