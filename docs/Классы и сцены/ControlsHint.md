---
tags: [класс, сцена, интерфейс]
---

# ControlsHint

Подсказка управления: действия и их текущие клавиши. Класс `Game.Menu.ControlsHint : Control`, файлы `features/menu/settings/ControlsHint.cs` и `controls_hint.tscn`. Стоит скрытой в [[MainMenu]] (кнопка «Управление») и в [[PauseMenu]] (кнопка «Управление»).

```
ControlsHint (Control, тема ui_theme.tres, скрыт)
├─ Dim (ColorRect)
└─ Center → Panel (TitledPanel «Управление») → Box
   ├─ Rows (10 × BindingRow, Editable = false): Движение вверх, влево, вниз, вправо, Атака, Приём класса,
   │                                            Сменить оружие, Способность 1 (Q), Способность 2 (E), Пауза
   ├─ Notes (Label): прицел — курсор мыши; приём класса на ПКМ (воин держит щит, только с мечом;
   │                 лучник — перекат; маг — барьер за ману); кнопки меню — мышью или Enter
   └─ Close «Закрыть»
```

`Open()` перечитывает клавиши из [[GameSettings]] (то есть из `InputMap`; подписи — по правилам [[InputHints]] через [[BindingRow]]), поэтому после переназначения в настройках подсказка показывает новые. Закрывается кнопкой, Esc или действием `pause` (`_UnhandledInput`) и шлёт `Closed`. Ничего не меняет.

Для проверок: `KeyTextOf(action)`.

## Связи

- [[BindingRow]], [[GameSettings]], [[SettingsScreen]], [[InputHints]].
- Короткая подсказка в самом бою — [[ControlsTip]].
- Где стоит: [[MainMenu]], [[PauseMenu]].
