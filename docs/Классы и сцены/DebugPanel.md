---
tags: [класс, сцена, интерфейс, отладка]
---

# DebugPanel

Отладочная панель характеристик: итоги всех характеристик существа, кнопки «−»/«+» у основных и урон последнего удара. Класс `Game.DevTools.DebugPanel` наследует `CanvasLayer`, файлы `features/dev_tools/DebugPanel.cs` и `features/dev_tools/debug_panel.tscn`. Пространство имён `Game.DevTools`, класса `DevTools` нет (иначе ошибка CS0118).

По MVP скрипт — презентер, узлы `Control` — вид, модели — [[StatsComponent]] и [[HitboxComponent]]. Класса [[Hero]] панель не знает: ей нужны только компоненты из `shared/`, поэтому её можно подключить к любому существу, у которого есть `StatsComponent`. Игра о панели не знает. Как всё работает: [[Отладочная панель]].

## Дерево узлов

```
DebugPanel (CanvasLayer, layer = 10, process_mode = Always)
└─ %Panel (PanelContainer)        правый верхний угол, отступ 20 px, ширина 320 px, скрыта; mouse_filter = Stop
   └─ Content (VBoxContainer)
      ├─ Title (Label)            «Характеристики (F3)»
      ├─ PrimaryHeader (Label)    «Основные»
      ├─ %PrimaryRows (VBoxContainer)   строки основных, создаются кодом
      ├─ DerivedHeader (Label)    «Производные»
      ├─ %DerivedRows (VBoxContainer)   строки производных, создаются кодом
      ├─ Separator (HSeparator)
      └─ %LastHitLabel (Label)    «Последний удар: —»
```

Слой 10 — выше HUD ([[HudRoot]] на слое 1 по умолчанию). Слева сверху стоит полоска HP, поэтому панель справа. Шрифт 15 задан темой у `%Panel`, строки из кода берут его сами.

Строки создаются в `_Ready` по всем значениям [[StatId]] (`Enum.GetValues<StatId>()`): основные — в `%PrimaryRows`, остальные — в `%DerivedRows`. Узлы строки названы для проверок из GDScript:

| Узел | Что |
|---|---|
| `<имя StatId>` (`HBoxContainer`) | строка, например `Strength`, `MeleePower` |
| `Name` (`Label`) | подпись по-русски из словаря в скрипте; нет подписи — имя перечисления |
| `Value` (`Label`) | итог характеристики |
| `Minus`, `Plus` (`Button`) | только у основных; `focus_mode = None` |

Формат: доли (`CritChance`, `MeleePower`, `RangedPower`, `MagicPower`) — проценты («20%»), остальное — число не больше чем с двумя знаками после запятой («1,01», «0,4»). Запятая десятичная независимо от языка системы.

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_stats` | пусто | [[StatsComponent]], чьи характеристики показывать. Можно не задавать и вызвать `Setup` |
| `_hitbox` | пусто | [[HitboxComponent]], чей урон показывать в строке «Последний удар». Можно не задавать |
| `_primaryStep` | 1 | на сколько «−»/«+» меняют базу основной |

## Открытые члены

| Член | Что делает |
|---|---|
| `void Setup(StatsComponent stats, HitboxComponent? hitbox)` | Подключает модели из кода. Можно до добавления в дерево (тогда привяжет `_Ready`) и после; повторный вызов отписывает от прежних моделей и сбрасывает строку удара. |
| `bool IsOpen` | Открыта ли панель. Для проверок. |

## Подписки

| Источник | Сигнал | Что делает панель |
|---|---|---|
| [[StatsComponent]] | `StatsChanged(int statId)` | перечитывает одну строку |
| [[HitboxComponent]] | `HitLanded(target, damage, isCritical)` | пишет «Последний удар: 23,24» или «… (крит)» |
| ввод | `toggle_debug_panel` (F3) в `_Input` | открывает или закрывает; при открытии перечитывает все строки |

Отписка в `_ExitTree` (с проверкой `IsInstanceValid`), повторная привязка в `_EnterTree` при возвращении в дерево — тот же приём, что у [[HudRoot]].

## Связи

- Модели: [[StatsComponent]], [[HitboxComponent]].
- Действие ввода: [[InputActions]] (`ToggleDebugPanel`), [[Ввод]].
- Тестовая сцена: [[DebugPanelTest]].
- В главную сцену [[Main]] пока не подключена (план, см. [[Отладочная панель]]).
