---
tags: [класс, сцена, интерфейс]
---

# GoldCounter

Счётчик золота захода в HUD. Класс `Game.Hud.GoldCounter` наследует `PanelContainer`, файлы `features/hud/GoldCounter.cs` и `features/hud/gold_counter.tscn`. Экземпляр стоит в `hud_root.tscn` под уникальным именем `%GoldCounter`: правый верхний угол, 180 × 34 px. Шаг 9.

Виджет только показывает (`CLAUDE.md`, «Интерфейс», п. 3): `ShowGold(int total)` пишет число в подпись по шаблону `Золото: {0}` из `.tscn` и показывает панель. До первого числа скрыт. Вызывает его презентер [[HudRoot]] по сигналу `GoldChanged` [[LootController]]: это всё золото, подобранное за заход. `Text` — надпись сейчас, для проверок скриптом.

## Связи

- Стоит в [[HudRoot]]. Модель: [[LootController]]. Механизм: [[Добыча с монстров]].
