---
tags: [класс, сцена, интерфейс]
---

# BarrierBar

Полоска барьера в HUD. Класс `Game.Hud.BarrierBar` наследует `ProgressBar`, файлы `features/hud/BarrierBar.cs` и `features/hud/barrier_bar.tscn`. Экземпляр стоит в `hud_root.tscn` под уникальным именем `%BarrierBar` на месте [[ShieldBar]] (20, 58, 300 × 22 px).

По правилу интерфейса 6 из `CLAUDE.md` отдельного презентера нет: скрипт слушает сигналы [[Barrier]] (`Raised`, `Absorbed`, `Ended`, `AvailableChanged`) и, пока идёт отсчёт, читает время в `_Process`. Барьер только читает.

| Состояние | Заливка | Подпись |
|---|---|---|
| поднят | голубая (`_fillActive`), доля остатка `Left / Capacity` | «Барьер 42 / 50: 1,3 с» (шаблон `Барьер {0} / {1}: {2:0.0} с` — текст метки в `.tscn`) |
| перезарядка | фиолетовая (`_fillCooldown`), `1 − осталось / перезарядка` | «Барьер: 4,2 с» (`_cooldownFormat`) |
| готов | полная фиолетовая | «Барьер готов (15 маны)» (`_readyFormat`) |

Видна, только пока барьер — приём героя. Подключение: `[Export] _barrier` или `Setup(Barrier)`; `HudRoot.SetupBarrier` передаёт барьер сюда. Отписка в `_ExitTree`, повторная подписка в `_EnterTree`. `ValueText` — подпись, для проверок. Механизм: [[Барьер]].
