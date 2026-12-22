---
tags: [класс, сцена, интерфейс]
---

# StatsScreenTest

Тестовая сцена экрана характеристик [[StatsScreen]]. Класс `Game.DevTools.StatsScreenTest` наследует `Control`, файлы `features/dev_tools/StatsScreenTest.cs` и `features/dev_tools/stats_screen_test.tscn`. В игру не входит.

```bash
godot-mono --path . res://features/dev_tools/stats_screen_test.tscn
```

## Что делает

1. Собирает свой [[HeroProfile]] из настоящих правил `data/progression/profile_rules.tres` ([[ProfileRulesDef]]).
2. Начисляет `_startExperience` (250) опыта: по `level_rules.tres` это уровень 3 и 6 свободных очков. Одно очко (`_startEndurance`) сразу применяет в Выносливость, чтобы было видно, что применённые очки экран не снимает.
3. Надевает предметы из `data/items/item_database.tres` ([[ItemDatabaseDef]]): по одному на каждую базу из `_equippedBases` (меч, деревянный щит, железный шлем), редкость `_equippedRarity` (редкий), уровень `_equippedLevel` (2), [[ItemGenerator]] на зерне `_seed` (2026). Меч в руках, поэтому щит активен. Бонусы предметов попадают и в итоги, и в предпросмотр.
4. Вызывает `StatsScreen.Setup(profile)` и подписывается на `AllocationApplied`: вместо сохранения пишет строку состояния.

Внизу строка с кнопками «Дать опыт +150» (`_experienceStep`) и «Дать уровень» (ровно столько опыта, сколько не хватает до следующего уровня) и строкой состояния. Начисление идёт через `HeroLevel.AddExperience`, строка пишет, сколько уровней получено.

Автозагрузку [[Session]] сцена не читает и ничего не сохраняет: профиль живёт только в ней. Сама `Session` при запуске любой сцены всё равно стартует и читает `user://save.json`, если он есть; это её поведение.

## Для проверок скриптом

`Screen`, `Level`, `Experience`, `ExperienceToNext`, `UnspentPoints`, `AllocatedTo(int stat)`, `StatValue(int stat)`, `AppliedCount`, `LastAppliedPoints`, `GiveExperience()`, `GiveLevel()`. Свойство `Profile` (объект Core) из GDScript не видно, им пользуется временный узел проверки на C#.

Лежит в `dev_tools/`: ей нужны ресурсы предметов (`features/items/`) и экран лагеря (`features/camp/`). Так же [[ShieldTest]] из `dev_tools/` пользуется HUD.
