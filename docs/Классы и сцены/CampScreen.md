---
tags: [класс, сцена, интерфейс]
---

# CampScreen

Лагерь между заходами: вкладки «Снаряжение», «Характеристики», «Магазин», выбор ступени сложности, переходы в заход и в главное меню, строка состояния сохранения. Класс `Game.Camp.CampScreen : Control`, файлы `features/camp/CampScreen.cs` и `features/camp/camp_screen.tscn`. Замысел — `DESIGN.md`, разделы 9–10; место в цикле игры — [[Цикл игры]].

Корневой скрипт экрана и его презентер (MVP, `CLAUDE.md`, «Интерфейс»). Модель — профиль героя ([[HeroProfile]]) из автозагрузки [[Session]]. Экраны вкладок получают его через `Setup` и сообщают об изменениях сигналами, а лагерь по каждому такому сигналу сохраняет игру. Сами экраны вкладок `Session` не читают (правило 6 зависимостей).

## Дерево узлов

```
CampScreen (Control, тема ui_theme.tres)
├─ Background (ColorRect)
└─ Layout (VBoxContainer)
   ├─ TopBar (MarginContainer) → Row (HBoxContainer)
   │  ├─ Title (Label)              «Лагерь»
   │  ├─ TierLabel (Label)          «Сложность:»
   │  ├─ TierSelect (OptionButton)  «Ступень 2: враги ×1,4 здоровья, ×1,5 урона, опыт ×1,5»…
   │  ├─ Run (Button)               «В заход»
   │  └─ Menu (Button)              «В меню»
   ├─ Tabs (TabContainer)
   │  ├─ InventoryScreen            вкладка «Снаряжение», features/camp/inventory/inventory_screen.tscn
   │  ├─ StatsScreen                вкладка «Характеристики», features/camp/stats/stats_screen.tscn
   │  └─ ShopScreen                 вкладка «Магазин», features/camp/shop/shop_screen.tscn
   └─ StatusBar (MarginContainer) → Status (Label)   ошибка сохранения, скрыта, если всё сохранено
```

Названия вкладок заданы метаданными детей `TabContainer` (`metadata/_tab_name` в `camp_screen.tscn`), имена узлов остаются в PascalCase.

## Настройки (`[Export]`)

| Поле | В `camp_screen.tscn` | Смысл |
|---|---|---|
| `_level` | `data/levels/level_01/level_01.tres` | уровень захода; уровень пока один ([[LevelDef]]) |
| `_itemDatabase` | `data/items/item_database.tres` | названия баз и бонусов для подсказки предметов (`ItemDatabaseTexts`, [[IItemTextSource]]) |
| узлы | `Layout/…` | `_tabs`, `_inventory`, `_stats`, `_shop`, `_tierSelect`, `_runButton`, `_menuButton`, `_status` |
| `_tierFormat` | «Ступень {0}: враги ×{1} здоровья, ×{2} урона, опыт ×{3}» | пункт списка ступеней: номер и множители из правил ступеней ([[TierSpec]]), числа через `ItemTextFormat.Number` (запятая, один знак) |
| `_saveFailedFormat` | «Игра не сохранена. {0}» | строка состояния, `{0}` — `Session.LastSaveError` |

## Что делает

В `_Ready`:

1. Берёт автозагрузки [[Session]] и [[SceneRouter]] по абсолютным путям (`Session.AutoloadPath`, `SceneRouter.AutoloadPath`).
2. Обновляет ассортимент магазина, если пора (см. «Ассортимент магазина» ниже).
3. Отдаёт профиль экранам: `InventoryScreen.Setup(profile, texts)`, `StatsScreen.Setup(profile)` и `ShopScreen.Setup(profile, texts)`, где `texts = new ItemDatabaseTexts(_itemDatabase)`.
4. Подписывается на сигналы экранов и кнопок. Все они — дети лагеря, отписка не нужна.
5. Заполняет список ступеней: от 1 до `profile.Tiers.HighestUnlocked(_level.Id)`; подпись пункта — номер и множители ступени из `profile.Tiers.Rules.Tier(t)` (шаг 11, [[Ступени в заходе]]). Выбранной становится прежний выбор `Session`, если он был на этом уровне и ступень открыта, иначе высшая открытая. Выбор передаётся в `Session.TrySelectRun(_level.Id, tier)`.
6. Сохраняет игру: `Session.Save()`. Вход в лагерь — в том числе возврат из захода, поэтому прогресс захода и новый ассортимент магазина попадают на диск здесь (`DESIGN.md`, раздел 10).

| Событие | Что делает лагерь |
|---|---|
| `InventoryScreen.EquipmentChanged`, `BackpackChanged` | сохранение в конце кадра |
| `StatsScreen.AllocationApplied(points)` | сохранение в конце кадра |
| `ShopScreen.ItemBought(price)`, `ItemSold(price)` | сохранение в конце кадра. Отказ покупки сигнала не даёт и не сохраняет |
| выбор в `TierSelect` | `Session.TrySelectRun(level, tier)` |
| смена вкладки | ушли с «Характеристик» — `StatsScreen.DiscardDraft()` |
| «В заход» | `StatsScreen.DiscardDraft()`, `SceneRouter.GoToRun()` |
| «В меню» | `StatsScreen.DiscardDraft()`, `SceneRouter.GoToMainMenu()` |

Сохранение по сигналам откладывается до конца кадра (`CallDeferred`) и выполняется один раз: надеть предмет из рюкзака — это два сигнала (`EquipmentChanged` и `BackpackChanged`), а файл пишется один раз. Отложенный вызов стоит в очереди раньше смены сцены, которую попросят позже в том же кадре, поэтому уход из лагеря его не теряет.

Если `Save()` вернул `false` (ошибка записи или запрет записи из-за файла новой версии), строка состояния показывает `_saveFailedFormat` с текстом ошибки из `Session.LastSaveError`. Игра продолжается. Удачное сохранение строку прячет.

## Для проверок скриптом

`StatusText` (текст строки состояния, пусто — всё сохранено), `TierCount` (сколько ступеней в списке). Экран магазина — узел `Layout/Tabs/ShopScreen` со своими членами для проверок ([[ShopScreen]]).

## Ассортимент магазина

Вкладка «Магазин» — экран [[ShopScreen]]. Покупка и продажа меняют золото и рюкзак общего профиля; вкладка «Снаряжение» перерисовывает рюкзак сама, по событию Core `Backpack.Changed`, на которое подписан [[InventoryScreen]].

Ассортимент ([[Shop]] в профиле, поле сохранения `shopStock`) лагерь обновляет при входе, до сохранения при входе:

- **после захода** — если стоит флаг `Session.ShopRestockDue`. Его ставит корень захода [[Main]] в `_ExitTree`, когда сцену захода убирают (возврат в лагерь, перезапуск, выход). Лагерь флаг снимает при каждом входе;
- **если ассортимент пуст** — новая игра или файл, записанный до появления магазина.

Обновление: `profile.RestockShop(new ShopStockSource(_itemDatabase.BaseSpecs(), _itemDatabase.AffixesFor), Session.ShopRandom)`.

> [!warning] Черновик решения
> - Флаг «заход сыгран» живёт только в памяти [[Session]]: перезапуск игры без захода даёт тот же ассортимент из файла. Если игра закрылась между уходом из захода и входом в лагерь, обновление теряется; сейчас такого пути нет: из захода выходят только в лагерь, перезапуском или закрытием игры.
> - Генератор — `Session.ShopRandom` (`System.Random`, не `GD.Randf`). Он создаётся при первом обращении от зерна `Session.ShopSeed` — `System.Environment.TickCount` (миллисекунды с загрузки системы), взятого при запуске игры, — и живёт, пока работает игра. Ассортименты подряд в одной игре берут следующие числа того же генератора; после перезапуска игры зерно другое.
> - Профиль без магазина (`profile.Shop == null`, правила профиля без него): ассортимент не трогается, `ShopScreen.Setup` не вызывается (он бросил бы `ArgumentException`), вкладка «Магазин» скрыта (`TabContainer.SetTabHidden`), в журнал идёт предупреждение. Профиль из [[Session]] магазин имеет всегда: он есть в `profile_rules.tres`.
> - Правило «пуст — заполнить» не отличает новый профиль от магазина, выкупленного целиком: после перезапуска игры выкупленный магазин заполнится без захода ([[ShopScreen]], «Что делает сборщик лагеря»).

## Черновые решения

- Список ступеней показывает только открытые; по умолчанию выбрана прежняя ступень, а без прежнего выбора — высшая открытая.
- Ошибка сохранения видна только строкой состояния; отдельного окна нет.
- Черновик раскладки очков сбрасывается при уходе с вкладки «Характеристики» и при уходе из лагеря.
- «В меню» не сохраняет отдельно: всё, что игрок поменял в лагере, уже сохранено по сигналам экранов.

## Связи

- Модель: [[Session]], [[HeroProfile]], [[DifficultyTiers]].
- Экраны вкладок: [[InventoryScreen]], [[StatsScreen]], [[ShopScreen]].
- Магазин: [[Магазин и цены]], [[Shop]], [[ShopStockSource]].
- Переходы: [[SceneRouter]], [[MainMenu]], [[Main]].
- [[Цикл игры]], [[Общие виджеты интерфейса]].
