---
tags: [класс, сцена]
---

# AbilityChoiceScreen

Экран выбора способности в перерыве захода и его презентер. Класс `Game.Hud.AbilityChoiceScreen` наследует `Control`, файл `features/hud/AbilityChoiceScreen.cs`, сцена `features/hud/ability_choice_screen.tscn`. В `hud_root.tscn` — узел `%AbilityChoiceScreen` поверх всего, кроме панели исхода.

## Как работает

Модель — [[RunController]] (`CLAUDE.md`, «Интерфейс»: модель → сигнал → презентер → виджеты):

1. `AbilityChoiceRequested(kind)` — экран показывает заголовок («Выберите способность (Q/E)» для применяемой, «Выберите способность» для обычного выбора) и до трёх карточек [[AbilityCard]] из `CurrentChoiceList`. Счётчик «взято N из M» берёт из `RunController.Abilities.TimesTaken`, у усиления — ещё название его применяемой (`Abilities.GetDef(def.Upgrades).DisplayName`) для строки «Усиление: …». Лишние карточки скрыты.
2. Фокус на первой карточке (через `CallDeferred`, если она ещё не в дереве или не видна). Стрелки и Tab двигают фокус (соседей движок ищет сам), `ui_accept` нажимает карточку в фокусе, мышь — щелчок.
3. `Clicked(id)` карточки → `RunController.ChooseAbility(id)`. Что дальше, экран не решает: следующий выбор придёт новым `AbilityChoiceRequested`, конец очереди — `AbilityChoicesFinished`.
4. `AbilityChoicesFinished`, `RunWon`, `RunLost` — экран прячется.

Затемнение (`Dim`, `ColorRect`, `mouse_filter = Stop`) ловит щелчки мимо карточек, поэтому в игру (`_UnhandledInput` героя) они не проходят. Игра на время выбора не на паузе: выбор идёт в перерыве, врагов нет.

`Setup(RunController run)` — подключить; если выбор уже идёт, экран сразу показывает его. Подписки снимаются в `_ExitTree`. Для проверок: `GetCard(i)`, `VisibleCardCount`, `Title`.

## Сцена

```
AbilityChoiceScreen  Control на весь экран, mouse_filter Ignore
├─ Dim               ColorRect, чёрный 55%
└─ Center            CenterContainer
   └─ Content        VBoxContainer
      ├─ TitleLabel
      ├─ Cards       HBoxContainer: Card1, Card2, Card3 (ability_card.tscn)
      └─ HintLabel   «Стрелки или Tab — выбрать карточку, Enter — взять, или щелчок мышью»
```

## Связи

- Подключает: [[HudRoot]] в `BindRun`, вместе с заходом.
- Как устроен выбор: [[Выбор способности]], поток перерыва: [[Ход захода]], [[Интерфейс захода]].
