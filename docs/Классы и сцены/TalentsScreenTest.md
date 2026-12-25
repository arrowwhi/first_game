---
tags: [класс, сцена, интерфейс]
---

# TalentsScreenTest

Тестовая сцена вкладки «Таланты» [[TalentsScreen]]. Класс `Game.DevTools.TalentsScreenTest` наследует `Control`, файлы `features/dev_tools/TalentsScreenTest.cs` и `features/dev_tools/talents_screen_test.tscn`. В игру не входит.

```bash
godot-mono --path . res://features/dev_tools/talents_screen_test.tscn
```

Собирает свой [[HeroProfile]] из `data/progression/profile_rules.tres`, поднимает его до уровня `_startLevel` (6, пять очков) и отдаёт экрану. Кнопки внизу: «Дать уровень», «Следующий класс» (по кругу, через `TryChangeClass`), «Без дерева» — профиль без классов, экран показывает заглушку. На диск ничего не пишется.

Для проверок скриптом: `Screen`, `HeroClass`, `Loadout` (раскладка строкой), `ChangedCount` (сколько раз пришёл `LoadoutChanged`), `GiveLevel()`, `NextClass()`, `UseProfileWithoutTree()`. Сценарий — `checks/camp/talents_screen.gd`.
