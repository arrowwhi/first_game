---
tags: [класс, сцена, интерфейс]
---

# SettingsScreen

Экран настроек и его презентер (MVP, `CLAUDE.md`, «Интерфейс»). Класс `Game.Menu.SettingsScreen : Control`, файлы `features/menu/settings/SettingsScreen.cs` и `settings_screen.tscn`. Модель — [[GameSettings]], вид — ползунки, списки, флажок и строки клавиш [[BindingRow]]. Стоит скрытым в [[MainMenu]], в [[PauseMenu]] и в [[CampScreen]]; открывается методом `Open()`, о закрытии сообщает сигналом `Closed`. Как устроены сами настройки: [[Настройки и файл settings.cfg]].

## Дерево узлов

```
SettingsScreen (Control, тема ui_theme.tres, скрыт)
├─ Dim (ColorRect)                  затемнение, ловит щелчки
└─ Center → Panel (TitledPanel «Настройки», 920 px) → Box
   ├─ Columns
   │  ├─ Left: «Звук» — Sound (Grid: Общая, Музыка, Звуки — ползунок 0–100 и «N %»)
   │  │        «Экран» — Screen (Grid: Режим «В окне / Полный экран», Размер окна), VSync (CheckBox)
   │  │        «Игра» — DamageNumbers «Цифры урона», HitEffects «Вспышки попаданий»,
   │  │                 EnemyHealthBars «Полоски здоровья врагов», CameraShake «Тряска камеры»,
   │  │                 ControlHints «Подсказки управления» (CheckBox); промежуток строк левого столбца 5 px —
   │  │                 с пятой галочкой панель 636 px по высоте и помещается в холст 1152 × 648
   │  └─ Right: «Клавиши» — Rows (10 × BindingRow), ResetBindings «Клавиши по умолчанию»
   └─ Footer: Message (Label, сообщения), Back «Назад»
```

Тексты подписей — в `.tscn`; форматы сообщений — `[Export]`-поля группы «Тексты» (`_waitingFormat`, `_conflictFormat`, `_debugActionTitle`, `_uiAcceptTitle`, `_uiFocusTitle`, `_resetDoneText`, `_percentFormat`, `_sizeFormat`, `_saveFailedFormat`). Пункты размера окна строит код из `GameSettings.WindowSizes`.

## Как работает

- **Применение сразу.** Ползунок, режим окна, размер, VSync, новая клавиша сразу уходят в [[GameSettings]] и применяются; экран отмечает `IsDirty`. При открытии виджеты заполняются из модели без сигналов (`SetValueNoSignal`, `SetPressedNoSignal`), поэтому открытие изменением не считается.
- **Закрытие** — «Назад», Esc или действие `pause` (в `_UnhandledInput`, пока экран виден и не ждёт клавишу). Если было изменение, `GameSettings.Save()`; затем `Closed`. Экран, вынутый из дерева открытым (смена сцены, закрытие игры), тоже пишет изменения в `_ExitTree`.
- **Смена клавиши.** Щелчок по клавише строки (`BindingRow.ChangeClicked`) — экран ждёт и пишет в сообщении, для какого действия. Следующее нажатие клавиши или кнопки мыши он забирает в `_Input` раньше интерфейса (`SetInputAsHandled`): иначе Enter, пробел и стрелки нажали бы кнопку в фокусе, а щелчок — кнопку под курсором. Esc отменяет ожидание. Клавиша другого действия, отладочной панели или `ui_accept`/`ui_focus_*` (Enter, пробел, Tab) — сообщение «Клавиша S уже назначена: «Движение вниз»…», ожидание продолжается. Колесо мыши пропускается.
- **Галочки «Игра»** пишут значение в [[GameSettings]] и шлют сигнал `GameplaySettingsChanged`: применить их к HUD и камере может только корень захода ([[Main]], через [[PauseMenu]]), к подсказкам вкладок лагеря — [[CampScreen]]; в главном меню сигнал никто не слушает, значения только запишутся в файл. Тот же сигнал идёт после смены клавиши и «Клавиш по умолчанию»: подсказка управления в бою ([[ControlsTip]]) показывает клавиши и перечитывает их по нему.
- **Пример громкости звуков** (шаг 12). У ползунка «Звуки» (`SfxSlider`) в `.tscn` метаданные `sound_preview = true`: отпустил ползунок с изменённым значением — автозагрузка [[Sound]] играет один щелчок `ui_click` на шине `Sfx` уже с новой громкостью. Сам экран о звуке не знает. У «Общей» и «Музыки» примера нет: музыку слышно и так.
- **«Клавиши по умолчанию»** — `GameSettings.ResetBindings()`, сообщение о сбросе.
- **Подпись клавиши** в сообщении о занятой клавише — `InputHints.Describe` ([[InputHints]]), как в строках.

Экран работает и на паузе дерева: в [[PauseMenu]] он наследует `process_mode = Always`.

## Для проверок скриптом

`IsDirty`, `IsWaiting`, `MessageText`, `KeyTextOf(action)`, `GetRow(action)`.

## Связи

- [[GameSettings]], [[BindingRow]], [[ControlsHint]], [[InputHints]].
- Где стоит: [[MainMenu]], [[PauseMenu]], [[CampScreen]].
- [[Настройки и файл settings.cfg]], [[Ввод]], [[Звук]].
