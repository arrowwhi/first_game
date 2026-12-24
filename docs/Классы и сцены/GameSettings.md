---
tags: [класс]
---

# GameSettings

Настройки игры: громкость шин, режим и размер окна, VSync, клавиши действий, галочки раздела «Игра» (отклик на попадание, подсказки управления). Статический класс `Game.Menu.GameSettings`, файл `features/menu/settings/GameSettings.cs`. Хранит значения, применяет их к серверам движка и читает и пишет `user://settings.cfg`. Почему статический класс и где лежит, формат файла, повреждённый файл: [[Настройки и файл settings.cfg]].

`static class` в C# — как класс только со `static`-членами в C++: экземпляров нет, состояние одно на программу. Объектов движка класс в статических полях не держит (кроме имён `StringName`): привязки клавиш живут в самом `InputMap`, а `ConfigFile` создаётся на время чтения или записи в блоке `using`.

## Члены

| Член | Смысл |
|---|---|
| `FilePath` | путь файла, по умолчанию `user://settings.cfg`; проверки подменяют его до первого чтения, как `Session.SavePath` |
| `EnsureLoaded()` | прочитать файл, если в этом запуске ещё не читали. Зовут [[MainMenu]], [[Main]] и [[CampScreen]] в `_Ready` |
| `Load()` | сбросить всё к умолчаниям (клавиши — к `project.godot`), прочитать файл, применить. Как при новом запуске |
| `Save()` | записать файл (временный рядом и замена). Ошибка — `false` и `LastSaveError` |
| `IsLoaded`, `LastLoadError` | читался ли файл; последнее замечание при чтении |
| `MasterVolume`, `MusicVolume`, `SfxVolume`, `GetVolume(bus)`, `SetVolume(bus, 0…1)` | громкость, линейная доля; ставится на шину сразу |
| `Fullscreen`, `SetFullscreen` | полный экран |
| `WindowSize`, `SetWindowSize`, `WindowSizes`, `DefaultWindowSize` | размер окна в оконном режиме из списка |
| `VSync`, `SetVSync` | вертикальная синхронизация |
| `DamageNumbers`, `HitEffects`, `CameraShake`, `SetDamageNumbers`, `SetHitEffects`, `SetCameraShake` | галочки отклика на попадание, по умолчанию `true`. Класс их только хранит: к HUD и камере их применяет [[Main]] ([[Отклик на попадание]]) |
| `EnemyHealthBars`, `SetEnemyHealthBars` | галочка «Полоски здоровья врагов», по умолчанию `true`, ключ `[game] enemy_health_bars`. Класс её только хранит: к HUD ([[EnemyHealthBars]]) её применяет [[Main]], как галочки отклика |
| `ControlHints`, `SetControlHints` | галочка «Подсказки управления», по умолчанию `true`. Класс её только хранит: подсказку в бою ([[ControlsTip]]) включает [[Main]], подсказки вкладок — сам [[CampScreen]] ([[Подсказки новичку]]) |
| `MasterBus`, `MusicBus`, `SfxBus` | имена шин из `res://default_bus_layout.tres` |
| `RebindableActions` | действия, которые можно переназначить, в порядке показа |
| `GetBinding(action)` | первая привязка действия в `InputMap` (то же, что `InputHints.BindingOf`, [[InputHints]]) |
| `CreateBinding(event)` | нажатие игрока → привязка (клавиша по физическому коду, кнопка мыши по номеру, `device = -1`); колесо, отпускание, повтор — `null` |
| `FindConflict(action, binding)` | другое действие с такой же клавишей, среди переназначаемых, `toggle_debug_panel` (только в отладочной сборке: в собранном приложении панели нет, [[Сборка приложения]]) и встроенных `ui_accept`, `ui_focus_next`, `ui_focus_prev` (их клавиши берутся из `InputMap`) |
| `SetBinding(action, binding)` | заменить клавиши действия одной |
| `ResetBindings()` | клавиши переназначаемых действий из `project.godot` |
| `SameInput(a, b)` | одна и та же клавиша или кнопка мыши (модификаторы и устройство не учитываются) |

Без окна (`DisplayServer.GetName() == "headless"`) режим и размер окна не применяются, значения только запоминаются.

## Связи

- Экраны: [[SettingsScreen]] (меняет), [[ControlsHint]] и [[ControlsTip]] (показывают клавиши).
- Читают при запуске: [[MainMenu]], [[Main]], [[CampScreen]].
- [[Ввод]], [[InputActions]].
