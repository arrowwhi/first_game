---
tags: [класс, сцена, интерфейс]
---

# PrimaryStatRow

Строка основной характеристики на экране [[StatsScreen]]: «Сила — 14,8 → 16,8» и кнопки «−» и «+». Класс `Game.Camp.PrimaryStatRow` наследует `HBoxContainer`, файлы `features/camp/stats/PrimaryStatRow.cs` и `features/camp/stats/primary_stat_row.tscn`. Внутри — общий виджет [[StatRow]] и две кнопки темы.

Лежит в фиче лагеря, а не в `shared/ui/`: кнопки раскладки очков нужны только этому экрану.

| Член | Смысл |
|---|---|
| `Stat` (`int`) | число [[StatId]] строки; строка его не толкует, только возвращает в сигналах |
| `SetState(caption, value, Color? valueColor, canPlus, canMinus)` | тексты, цвет значения (`null` — из темы) и доступность кнопок |
| сигнал `PlusClicked(int stat)` | нажат «+» |
| сигнал `MinusClicked(int stat)` | нажат «−» |
| `PlusButton`, `MinusButton`, `ValueText` | для проверок скриптом |

Это вид: очки не считает, модель не трогает. Что показать и какие кнопки включить, решает экран. Кнопки без фокуса (`focus_mode = None`): после щелчка мышью не остаётся рамки фокуса.

Связи: [[StatsScreen]], [[Общие виджеты интерфейса]].
