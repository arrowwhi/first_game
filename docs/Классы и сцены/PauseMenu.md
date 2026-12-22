---
tags: [класс, сцена, интерфейс]
---

# PauseMenu

Меню паузы захода и его презентер. Класс `Game.Menu.PauseMenu : CanvasLayer`, файлы `features/menu/pause/PauseMenu.cs` и `pause_menu.tscn`. Экземпляр — последний дочерний узел [[Main]] в `app/main.tscn`. Как работает пауза целиком: [[Пауза]].

## Дерево узлов

```
PauseMenu (CanvasLayer, слой 5, process_mode = Always)
├─ Root (Control, тема ui_theme.tres, скрыт, пока паузы нет)
│  ├─ Dim (ColorRect)                 затемнение на весь экран, ловит щелчки
│  ├─ Center → Panel (TitledPanel «Пауза») → Buttons
│  │  ├─ Resume «Продолжить»
│  │  ├─ Settings «Настройки»
│  │  ├─ Controls «Управление»
│  │  ├─ Camp «В лагерь»              видна, только если заход начат из лагеря
│  │  └─ MainMenu «В главное меню»
│  └─ Confirm (CenterContainer, скрыт) → Panel «В главное меню»: Question, «Да, выйти», «Отмена»
├─ SettingsScreen                     [[SettingsScreen]], скрыт
└─ ControlsHint                       [[ControlsHint]], скрыт
```

Тексты вопроса — `[Export]`-поля `_confirmFromCampText` (добыча и опыт не сохранятся, выберите «В лагерь») и `_confirmDirectText` (заход будет прерван).

## Члены

| Член | Смысл |
|---|---|
| `Setup(Func<bool> canOpen, bool campAvailable)` | зовёт [[Main]]: можно ли открыть сейчас (зовётся при каждом нажатии) и показывать ли «В лагерь». `Func<bool>` — как `std::function<bool()>`; такой метод Godot для GDScript не регистрирует |
| `Open()` | запомнить фокус, `GetTree().Paused = true`, показать меню, фокус на «Продолжить». `false` — уже открыто, уходим или `canOpen` отказал |
| `Close()` | закрыть подэкраны (настройки запишутся, если менялись), скрыть меню, снять паузу, вернуть прежний фокус, если его узел жив и виден |
| `CampRequested`, `MainMenuRequested` | сигналы ухода; слушает [[Main]] |
| `GameplaySettingsChanged` | проброс одноимённого сигнала [[SettingsScreen]]: в настройках из паузы переключили галочку отклика на попадание; [[Main]] применяет значения к HUD и камере |
| `IsOpen`, `IsCampAvailable`, `IsConfirmVisible` | для проверок |

## Ввод

`_UnhandledInput`: меню закрыто — действие `pause` открывает его (если `canOpen`); открыто — `pause` или `ui_cancel` закрывают вопрос о выходе, а без вопроса — меню. Подэкраны стоят в дереве после меню и получают Esc раньше (`_UnhandledInput` идёт с конца дерева): Esc сначала закрывает настройки или подсказку, а меню остаётся. Ожидание клавиши в настройках забирает Esc ещё раньше, в `_Input`.

После «В лагерь» или «Да, выйти» меню больше ничего не делает (`_leaving`), пауза остаётся до ухода со сцены. В `_ExitTree` меню снимает паузу, если ставило её.

## Связи

- [[Main]], [[Пауза]], [[SceneRouter]].
- [[SettingsScreen]], [[ControlsHint]], [[TitledPanel]].
