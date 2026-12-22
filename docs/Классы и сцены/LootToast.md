---
tags: [класс, сцена, интерфейс]
---

# LootToast

Короткое сообщение о добыче в HUD: «Подобран: название (редкость)», «Рюкзак полон» или «Новый уровень N: +K очков». Класс `Game.Hud.LootToast` наследует `PanelContainer`, файлы `features/hud/LootToast.cs` и `features/hud/loot_toast.tscn`. Экземпляр стоит в `hud_root.tscn` под уникальным именем `%LootToast`: вверху по центру, под счётчиком волны, 400 × 40 px. Шаг 9.

Виджет только показывает; что и когда — решает презентер [[HudRoot]] по сигналам [[LootController]]:

- `ShowItem(string name, int rarity, bool named = false)` — по `ItemPicked`: текст по шаблону `Подобран: {0} ({1})`, цвет по редкости. Названия редкостей — строки интерфейса: Обычный, Необычный, Редкий, Эпический (по числу [[Rarity]] − 1). У именного вместо редкости «Именной» (`_namedName`), цвет `_namedColor` (оранжевый, как `named` в теме): «Подобран: Посох пепла (Именной)» ([[Именные предметы]]). Третий параметр необязательный, поэтому подписка [[HudRoot]] `ItemPicked += _lootToast.ShowItem` не менялась.
- `ShowBackpackFull()` — по `BackpackFull`: «Рюкзак полон» оранжевым.
- `ShowLevelUp(int level, int points)` — по `HeroLevel.LeveledUp` профиля: текст по шаблону `Новый уровень {0}: +{1} очков`, цвет `_levelUpColor` (золотой). Шаг 9 ([[Герой на профиле]]).

Сообщение висит `_showTime` секунд (2,5), новое заменяет прежнее и заново заводит время. Пока сообщения нет, `_Process` выключен. `Message` и `IsShown` — для проверок скриптом.

## Настройки (`[Export]`)

`_label`, `_itemFormat`, `_backpackFullText`, `_levelUpFormat`, `_rarityNames`, `_rarityColors`, `_namedName`, `_namedColor`, `_warningColor`, `_levelUpColor`, `_showTime` — тексты и оформление, не игровые числа.

## Связи

- Стоит в [[HudRoot]]. Модели: [[LootController]], [[HeroLevel]]. Механизмы: [[Добыча с монстров]], [[Герой на профиле]].
