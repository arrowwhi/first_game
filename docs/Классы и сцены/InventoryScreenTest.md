---
tags: [класс, сцена, интерфейс]
---

# InventoryScreenTest

Тестовая сцена экрана экипировки и рюкзака [[InventoryScreen]]. Класс `Game.DevTools.InventoryScreenTest` наследует `Control`, файлы `features/dev_tools/InventoryScreenTest.cs` и `features/dev_tools/inventory_screen_test.tscn`. В игру не входит.

```bash
godot-mono --path . res://features/dev_tools/inventory_screen_test.tscn
```

Делает то, что в игре будет делать лагерь: строит профиль героя, подключает экран через `Setup` и слушает его сигналы. Автозагрузка [[Session]] не используется, `user://save.json` не читается и не пишется.

## Модель

- [[HeroProfile]] по `data/progression/profile_rules.tres` (`ProfileRulesDef.ToSpec()`), в кошельке `_startGold` (1250).
- На зерне `_seed` (2026) [[ItemGenerator]] собирает `_startItems` (14) предметов по настоящим данным `item_database.tres`: база по кругу, редкость по кругу, уровень 1…`_maxLevel` (5). В рюкзаке все типы и все четыре редкости.
- Надеты: меч обычный ур. 1 (Оружие 1), деревянный щит необычный ур. 2, железный шлем редкий ур. 1, кольчуга эпическая ур. 3. Оружие 2, сапоги и амулет пусты — видны подписи пустых мест.

## Что на экране

Сам [[InventoryScreen]] и полоса внизу:

- **«Наполнить рюкзак доверху»** — случайные предметы, пока рюкзак не заполнится. Модель меняется не через экран: ячейки обновляются, сигналов наружу нет.
- **«Сбросить»** — новый профиль с тем же зерном (те же предметы) и повторный `Setup`: проверка переподключения экрана к другому профилю.
- Счётчики сигналов наружу «EquipmentChanged N, BackpackChanged M» (шаблон в тексте метки).
- Подсказка по управлению мышью.

## Для проверок скриптом

`Profile` (из C#), `Reset()`, `FillBackpack()`, `EquipmentSignals`, `BackpackSignals`, `BackpackCount`. Экран — узел `Layout/InventoryScreen`.

Лежит в `dev_tools/`: ей нужны и экран лагеря (`features/camp/`), и ресурсы предметов (`features/items/`).
