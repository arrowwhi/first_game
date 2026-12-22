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

Привязку строке передаёт экран: `ShowBinding(InputEvent?)`; сама строка `InputMap` не читает и не меняет. `ShowWaiting()` — надпись «Нажмите…». `Describe(event)` даёт имя клавиши: для клавиши — `OS.GetKeycodeString` по физическому коду (латинская раскладка: «W», «Escape»), для мыши — «ЛКМ», «ПКМ», «Колёсико», «Кнопка мыши N», без привязки — «—». Тексты — `[Export]`-поля группы «Тексты», значения в `binding_row.tscn`.

Для проверок: `KeyText`, `KeyButton`.

## Связи

- [[SettingsScreen]], [[ControlsHint]], [[GameSettings]].
