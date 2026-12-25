---
tags: [класс, сцена, интерфейс]
---

# LootToast

Короткое сообщение о добыче в HUD: значок и «Подобран: название (редкость)», «Рюкзак полон» или «Новый уровень N: +K очков». Класс `Game.Hud.LootToast` наследует `PanelContainer`, файлы `features/hud/LootToast.cs` и `features/hud/loot_toast.tscn`. Экземпляр стоит в `hud_root.tscn` под уникальным именем `%LootToast`: вверху по центру, под счётчиком волны, 400 × 40 px. Шаг 9.

Виджет только показывает; что и когда — решает презентер [[HudRoot]] по сигналам [[LootController]]:

- `ShowItem(string name, int rarity, bool named = false, Texture2D? icon = null)` — по `ItemPicked`: значок предмета слева от текста ([[Иконки предметов]]), текст по шаблону `Подобран: {0} ({1})`, цвет по редкости. Значок подкрашен цветом надписи, высветленным к белому на `_iconWhiteness` (0,35, как у ячейки); без значка его места нет. Названия редкостей — строки интерфейса: Обычный, Необычный, Редкий, Эпический (по числу [[Rarity]] − 1). У именного вместо редкости «Именной» (`_namedName`), цвет `_namedColor` (оранжевый, как `named` в теме): «Подобран: Посох пепла (Именной)» ([[Именные предметы]]). Параметры совпадают с сигналом `ItemPicked`, поэтому подписка [[HudRoot]] `ItemPicked += _lootToast.ShowItem` не менялась ни на шаге 11 (`named`), ни со значком (`icon`).
- `ShowBackpackFull()` — по `BackpackFull`: «Рюкзак полон» оранжевым, без значка.
- `ShowLevelUp(int level, int points)` — по `HeroLevel.LeveledUp` профиля: текст по шаблону `Новый уровень {0}: +{1} очков`, цвет `_levelUpColor` (золотой). Шаг 9 ([[Герой на профиле]]).
- `ShowTalentPoints(int gained, int free)` — новое очко талантов захода: «Очки талантов: +1, свободно 1», цвет `_talentPointsColor` (зелёный). Зовёт [[RunTalentsScreen]] у своего экземпляра этой же сцены: справа под золотом, 4 с.

Сообщение висит `_showTime` секунд (2,5), новое заменяет прежнее и заново заводит время. Пока сообщения нет, `_Process` выключен. `Message`, `IsShown` и `ShownIcon` (видный значок или `null`) — для проверок скриптом.

Сцена: корень `PanelContainer`, внутри `Row` (`HBoxContainer` по центру) со значком `Icon` (`TextureRect` 28 × 28, фильтр Linear Mipmap) и надписью `Label`.

## Настройки (`[Export]`)

`_label`, `_icon`, `_iconWhiteness`, `_itemFormat`, `_backpackFullText`, `_levelUpFormat`, `_rarityNames`, `_rarityColors`, `_namedName`, `_namedColor`, `_warningColor`, `_levelUpColor`, `_talentPointsFormat`, `_talentPointsColor`, `_showTime` — тексты и оформление, не игровые числа.

## Связи

- Стоит в [[HudRoot]]. Модели: [[LootController]], [[HeroLevel]]. Механизмы: [[Добыча с монстров]], [[Герой на профиле]].
