---
tags: [класс, сцена, интерфейс]
---

# CampScreen

Лагерь между заходами: вкладки «Снаряжение», «Характеристики», «Магазин», смена класса героя (шаг 13), выбор ступени сложности, переходы в заход и в главное меню, строка состояния сохранения. Класс `Game.Camp.CampScreen : Control`, файлы `features/camp/CampScreen.cs` и `features/camp/camp_screen.tscn`. Замысел — `DESIGN.md`, разделы 9–10; место в цикле игры — [[Цикл игры]].

Корневой скрипт экрана и его презентер (MVP, `CLAUDE.md`, «Интерфейс»). Модель — профиль героя ([[HeroProfile]]) из автозагрузки [[Session]]. Экраны вкладок получают его через `Setup` и сообщают об изменениях сигналами, а лагерь по каждому такому сигналу сохраняет игру. Сами экраны вкладок `Session` не читают (правило 6 зависимостей).

## Дерево узлов

```
CampScreen (Control, тема ui_theme.tres)
├─ Background (ColorRect)
└─ Layout (VBoxContainer)
   ├─ TopBar (MarginContainer) → Row (HBoxContainer)
   │  ├─ Title (Label)              «Лагерь»
   │  ├─ ClassLabel (Label)         «Класс:» (шаг 13)
   │  ├─ ClassSelect (OptionButton) классы из данных: «Воин», «Лучник», «Маг»
   │  ├─ TierLabel (Label)          «Сложность:»
   │  ├─ TierSelect (OptionButton)  «Ступень 2: враги ×1,4 здоровья, ×1,5 урона, опыт ×1,5, золото ×1,4»…
   │  ├─ Run (Button)               «В заход»
   │  └─ Menu (Button)              «В меню»
   ├─ Tabs (TabContainer)
   │  ├─ InventoryScreen            вкладка «Снаряжение», features/camp/inventory/inventory_screen.tscn
   │  ├─ StatsScreen                вкладка «Характеристики», features/camp/stats/stats_screen.tscn
   │  └─ ShopScreen                 вкладка «Магазин», features/camp/shop/shop_screen.tscn
   └─ StatusBar (MarginContainer) → Status (Label)   ошибка сохранения или отказ смены класса, скрыта, если сообщать нечего
ClassConfirm (Control)             вопрос перед сменой класса, скрыт (шаг 13)
├─ Dim (ColorRect)                 затемнение, ловит щелчки
└─ Center → Panel (TitledPanel «Смена класса»)
   └─ Box: Question (Label), Buttons: Confirm «Сменить», Cancel «Отмена»
```

`ClassConfirm` — второй ребёнок корня `CampScreen`, рядом с `Layout`.

Названия вкладок заданы метаданными детей `TabContainer` (`metadata/_tab_name` в `camp_screen.tscn`), имена узлов остаются в PascalCase.

## Настройки (`[Export]`)

| Поле | В `camp_screen.tscn` | Смысл |
|---|---|---|
| `_level` | `data/levels/level_01/level_01.tres` | уровень захода; уровень пока один ([[LevelDef]]) |
| `_itemDatabase` | `data/items/item_database.tres` | названия баз и бонусов для подсказки предметов (`ItemDatabaseTexts`, [[IItemTextSource]]) |
| узлы | `Layout/…` | `_tabs`, `_inventory`, `_stats`, `_shop`, `_tierSelect`, `_runButton`, `_menuButton`, `_status` |
| `_tierFormat` | «Ступень {0}: враги ×{1} здоровья, ×{2} урона, опыт ×{3}, золото ×{4}» | пункт списка ступеней: номер и множители из правил ступеней ([[TierSpec]]; золото — шаг 11, [[Ступень в добыче]]), числа до двух знаков после запятой без лишних нулей (`Multiplier`: 1,4; 1,25; 2). `ItemTextFormat.Number` не подходит: он округляет до одного знака |
| `_saveFailedFormat` | «Игра не сохранена. {0}» | строка состояния, `{0}` — `Session.LastSaveError` |
| узлы смены класса | `Layout/TopBar/Row/ClassSelect`, `ClassConfirm/…` | `_classSelect`, `_classConfirmPanel`, `_classConfirmQuestion`, `_classConfirmButton`, `_classCancelButton` |
| `_classConfirmFormat` | «Сменить класс на «{0}»? Оружие и щит уйдут в рюкзак, очки характеристик вернутся.» | вопрос перед сменой, `{0}` — название класса ([[HeroClassDef]]) |
| `_classSameText`, `_classUnknownFormat` | «Класс не сменён: герой уже этого класса.», «Класс не сменён: класса «{0}» нет в данных игры.» | прочие отказы смены ([[ClassChangeResult]]); из интерфейса не достижимы, тексты на случай ошибки данных |
| `_classBackpackFullFormat` | «Класс не сменён: нет места в рюкзаке. Нужно свободных ячеек: {0}.» | строка состояния при отказе `BackpackFull`, `{0}` — `HeroProfile.ClassChangeSpaceNeeded` |

## Что делает

В `_Ready`:

1. Берёт автозагрузки [[Session]] и [[SceneRouter]] по абсолютным путям (`Session.AutoloadPath`, `SceneRouter.AutoloadPath`).
2. Обновляет ассортимент магазина, если пора (см. «Ассортимент магазина» ниже).
3. Отдаёт профиль экранам: `InventoryScreen.Setup(profile, texts)`, `StatsScreen.Setup(profile)` и `ShopScreen.Setup(profile, texts)`, где `texts = new ItemDatabaseTexts(_itemDatabase, Session.Classes)` (имена классов для подсказки, [[IItemTextSource]]).
4. Заполняет список классов по `Session.Classes` (id пункта — число [[HeroClass]]) и выбирает текущий класс профиля.
5. Подписывается на сигналы экранов и кнопок. Все они — дети лагеря, отписка не нужна.
6. Заполняет список ступеней: от 1 до `profile.Tiers.HighestUnlocked(_level.Id)`; подпись пункта — номер и множители ступени из `profile.Tiers.Rules.Tier(t)` (шаг 11, [[Ступени в заходе]]). Выбранной становится прежний выбор `Session`, если он был на этом уровне и ступень открыта, иначе высшая открытая. Выбор передаётся в `Session.TrySelectRun(_level.Id, tier)`.
7. Включает трек меню у автозагрузки [[Sound]] (`PlayMusic(MusicMenu)`; из меню он уже играет и не перезапускается) и подписывается на звуки экранов (см. «Звук» ниже).
8. Сохраняет игру: `Session.Save()`. Вход в лагерь — в том числе возврат из захода, поэтому прогресс захода и новый ассортимент магазина попадают на диск здесь (`DESIGN.md`, раздел 10).

| Событие | Что делает лагерь |
|---|---|
| `InventoryScreen.EquipmentChanged`, `BackpackChanged` | сохранение в конце кадра |
| `StatsScreen.AllocationApplied(points)` | сохранение в конце кадра |
| `ShopScreen.ItemBought(price)`, `ItemSold(price)` | сохранение в конце кадра. Отказ покупки сигнала не даёт и не сохраняет |
| выбор в `TierSelect` | `Session.TrySelectRun(level, tier)` |
| выбор другого класса в `ClassSelect` | показывает `ClassConfirm` с вопросом `_classConfirmFormat` |
| «Сменить» | `StatsScreen.DiscardDraft()`, `profile.TryChangeClass(класс)` ([[ClassChangeResult]]). `Changed` — сразу `Session.Save()`; экраны вкладок перерисовываются сами по событию Core `HeroProfile.ClassChanged`. Удачная смена звучит `item_move` (оружие и щит переложены, а экран экипировки при смене класса сигналов не шлёт). `BackpackFull` — строка состояния `_classBackpackFullFormat`, `SameClass` — `_classSameText`, `UnknownClass` — `_classUnknownFormat`; отказ без звука, как отказ покупки. В любом случае вопрос закрывается, а список показывает класс профиля |
| «Отмена» | закрывает вопрос, список возвращается к классу профиля |
| смена вкладки | ушли с «Характеристик» — `StatsScreen.DiscardDraft()` |
| «В заход» | `StatsScreen.DiscardDraft()`, `SceneRouter.GoToRun()` |
| «В меню» | `StatsScreen.DiscardDraft()`, `SceneRouter.GoToMainMenu()` |

Сохранение по сигналам откладывается до конца кадра (`CallDeferred`) и выполняется один раз: надеть предмет из рюкзака — это два сигнала (`EquipmentChanged` и `BackpackChanged`), а файл пишется один раз. Отложенный вызов стоит в очереди раньше смены сцены, которую попросят позже в том же кадре, поэтому уход из лагеря его не теряет.

Если `Save()` вернул `false` (ошибка записи или запрет записи из-за файла новой версии), строка состояния показывает `_saveFailedFormat` с текстом ошибки из `Session.LastSaveError`. Игра продолжается. Удачное сохранение строку прячет.

## Звук (шаг 12)

Лагерь — корень экрана, поэтому читает автозагрузку [[Sound]] сам (`GetNodeOrNull`, без неё звука нет). Экраны вкладок о звуке не знают: лагерь слушает их сигналы.

| Сигнал | Звук |
|---|---|
| `ShopScreen.ItemBought`, `ItemSold` | `shop_buy`, `shop_sell` |
| `InventoryScreen.EquipmentChanged`, `BackpackChanged` | `item_move`, не больше одного за кадр: надеть предмет — два сигнала, а звук один |

Щелчки и наведение кнопок лагеря озвучивает сама автозагрузка ([[Звук]]).

## Для проверок скриптом

`StatusText` (текст строки состояния, пусто — всё сохранено), `TierCount` (сколько ступеней в списке), `ClassSelect`, `IsClassConfirmVisible`, `ClassConfirmText`, `ClassConfirmButton`, `ClassCancelButton` (смена класса, сценарий `checks/camp/hero_classes.gd`). `OptionButton.Select` сигнала `item_selected` не шлёт: проверка шлёт его сама, как это сделал бы щелчок игрока. Экран магазина — узел `Layout/Tabs/ShopScreen` со своими членами для проверок ([[ShopScreen]]).

## Ассортимент магазина

Вкладка «Магазин» — экран [[ShopScreen]]. Покупка и продажа меняют золото и рюкзак общего профиля; вкладка «Снаряжение» перерисовывает рюкзак сама, по событию Core `Backpack.Changed`, на которое подписан [[InventoryScreen]].

Ассортимент ([[Shop]] в профиле, поле сохранения `shopStock`) лагерь обновляет при входе, до сохранения при входе:

- **после захода** — если стоит флаг `Session.ShopRestockDue`. Его ставит корень захода [[Main]] в `_ExitTree`, когда сцену захода убирают (возврат в лагерь, перезапуск, выход). Лагерь флаг снимает при каждом входе;
- **если ассортимент пуст** — новая игра или файл, записанный до появления магазина.

Обновление: `profile.RestockShop(new ShopStockSource(_itemDatabase.BaseSpecs(), _itemDatabase.AffixesFor), Session.ShopRandom)`. Профиль сам передаёт магазину класс героя и шанс «чаще своё» ([[Классы героя]]): ассортимент собирается под класс на момент обновления, смена класса в лагере его не пересобирает.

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
- Звук: [[Sound]], [[Звук]].
