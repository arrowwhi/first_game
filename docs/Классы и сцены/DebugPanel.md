---
tags: [класс, сцена, интерфейс, отладка]
---

# DebugPanel

Отладочная панель характеристик: базы основных с кнопками «−»/«+», итоги всех характеристик, урон последнего удара и выбор оружия в слотах героя; с профилем — второе окно «Предметы профиля» с командами предметов. Класс `Game.DevTools.DebugPanel` наследует `CanvasLayer`, файлы `features/dev_tools/DebugPanel.cs` и `features/dev_tools/debug_panel.tscn`. Пространство имён `Game.DevTools`, класса `DevTools` нет (иначе ошибка CS0118).

По MVP скрипт — презентер, узлы `Control` — вид, модели — [[StatsComponent]], сигналы `DamageDealt` и `WeaponsChanged` героя ([[Hero]]). Характеристики — компонент из `shared/`, поэтому их можно подключить к любому существу, у которого есть `StatsComponent`; источник ударов — только герой (`dev_tools` стоит правее `player` в порядке фич, ссылка разрешена). Игра о панели не знает. Как всё работает: [[Отладочная панель]].

## Дерево узлов

```
DebugPanel (CanvasLayer, layer = 10, process_mode = Always)
└─ %Panel (PanelContainer)        правый верхний угол, отступ 20 px, ширина 320 px, скрыта; mouse_filter = Stop
   └─ Content (VBoxContainer)
      ├─ Title (Label)            «Характеристики (F3 или `)»
      ├─ PrimaryHeader (Label)    «Основные»
      ├─ %PrimaryRows (VBoxContainer)   строки основных, создаются кодом
      ├─ DerivedHeader (Label)    «Производные»
      ├─ %DerivedRows (VBoxContainer)   строки производных, создаются кодом
      ├─ %LastHitSeparator (HSeparator)   скрыт без источника ударов
      ├─ %LastHitLabel (Label)    «Последний удар: —», скрыта без источника ударов
      ├─ WeaponsSeparator (HSeparator)    скрыт без героя
      ├─ WeaponsHeader (Label)    «Оружие (X — сменить)», скрыт без героя
      └─ %WeaponRows (VBoxContainer)    строки слотов, создаются кодом, скрыты без героя
└─ %ItemsPanel (PanelContainer)   слева от %Panel (offset_left −700, right −350, top 20), скрыта; видна вместе с панелью только при профиле
   └─ Content (VBoxContainer)
      ├─ Title (Label)            «Предметы профиля»
      └─ %ItemRows (VBoxContainer)      строки команд, создаются кодом
```

Слой 10 — выше HUD ([[HudRoot]] на слое 1 по умолчанию). Слева сверху стоит полоска HP, поэтому панель справа. Шрифт 15 задан темой у `%Panel`, строки из кода берут его сами.

Строки создаются в `_Ready` по всем значениям [[StatId]] (`Enum.GetValues<StatId>()`): основные — в `%PrimaryRows`, остальные — в `%DerivedRows`. Узлы строки названы для проверок из GDScript:

| Узел | Что |
|---|---|
| `<имя StatId>` (`HBoxContainer`) | строка, например `Strength`, `MeleePower` |
| `Name` (`Label`) | подпись по-русски из словаря в скрипте; нет подписи — имя перечисления |
| `Value` (`Label`) | итог производной |
| `Base` (`Label`) | только у основных: база без модификаторов |
| `Total` (`Label`) | только у основных: «итог 16», видна, если итог отличается от базы |
| `Minus`, `Plus` (`Button`) | только у основных; `focus_mode = None` |

Строки слотов (`Slot1`, `Slot2`, по `Hero.SlotCount`) тоже создаются в `_Ready`:

| Узел | Что |
|---|---|
| `Slot<N>` (`HBoxContainer`) | строка слота |
| `Name` (`Label`) | «Слот N» |
| `Choice` (`OptionButton`) | пункт 0 — «пусто», дальше `_weaponChoices` по порядку (`DisplayName`, без него `Id`); `focus_mode = None` |
| `Active` (`Label`) | «в руках», видна у слота `Hero.ActiveSlot` |

Строки `%ItemRows` (создаются в `_Ready`):

| Строка | Что |
|---|---|
| `CreateRow` | `Base` (база из [[ItemDatabaseDef]], по `DisplayName`), `Rarity` (редкость), подпись «ур.» и `Level` (`SpinBox`, 1…`_maxItemLevel`) |
| `TargetRow` | `Target` («надеть: оружие 1», «надеть: оружие 2», «в рюкзак»; место не оружия берётся по типу базы) и кнопка `Create` «Создать» |
| `SlotRow` | `Slot` (место экипировки) и кнопки `Unequip` «Снять», `EquipFirst` «Надеть из рюкзака» |
| `Status` (`Label`) | итог последней команды |

Формат: доли (`CritChance`, `MeleePower`, `RangedPower`, `MagicPower`) — проценты («20%»), остальное — число не больше чем с двумя знаками после запятой («1,01», «0,4»). Запятая десятичная независимо от языка системы.

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_stats` | пусто | [[StatsComponent]], чьи характеристики показывать. Можно не задавать и вызвать `Setup` |
| `_hero` | пусто | [[Hero]], чьи удары показывать в строке «Последний удар» (сигнал `DamageDealt`: меч, снаряды, любое его оружие). Можно не задавать: тогда строки нет |
| `_primaryStep` | 1 | на сколько «−»/«+» меняют базу основной |
| `_weaponChoices` | `sword.tres`, `bow.tres`, `staff.tres`, `meteor_staff.tres` | оружие для выбора в слотах ([[WeaponDef]]); явный список, а не сканирование папки |
| `_itemSeed` | 0 | зерно генератора предметов для команды «Создать»; 0 — случайное |
| `_maxItemLevel` | 50 | верхняя граница уровня в `Level` |

## Открытые члены

| Член | Что делает |
|---|---|
| `void Setup(StatsComponent stats, Hero? hero)` | Подключает модели из кода. Можно до добавления в дерево (тогда привяжет `_Ready`) и после; повторный вызов отписывает от прежних моделей; строку удара сбрасывает в «—» только при смене героя. |
| `void SetupProfile(HeroProfile profile, ItemDatabaseDef database)` | Подключает профиль ([[HeroProfile]]) и базу предметов для окна «Предметы профиля». Без вызова окна нет. Зовёт [[Main]]. |
| `string CreateItemCommand(int baseIndex, int rarity, int level, int target)` | Создать предмет генератором Core ([[ItemGenerator]], бонусы из `AffixesFor` базы) и надеть (`target` 0 или 1 — место оружия, для не оружия место по типу базы; прежний предмет места — в рюкзак) или положить в рюкзак (`target` 2). Возвращает строку итога: «надет: …», «в рюкзаке: …» или причину отказа (рюкзак полон, не подходит к месту). |
| `string UnequipCommand(int slot)` | Снять предмет из места [[EquipSlot]] в рюкзак ([[ItemTransfer]]). |
| `string EquipFirstCommand(int slot)` | Надеть из рюкзака первый предмет, подходящий к месту; прежний — в рюкзак. |
| `bool IsOpen` | Открыта ли панель. Для проверок. |

## Подписки

| Источник | Сигнал | Что делает панель |
|---|---|---|
| [[StatsComponent]] | `StatsChanged(int statId)` | перечитывает одну строку |
| [[Hero]] | `DamageDealt(target, damage, isCritical)` | пишет «Последний удар: 23,24» или «… (крит)» |
| [[Hero]] | `WeaponsChanged()` | выбирает в `Choice` оружие слотов (по `Def`; нет в списке — без выбора) и ставит метку «в руках» |
| `Choice` | `ItemSelected(index)` | `Hero.SetWeaponInSlot(слот, оружие или null)`. Меняет только героя, а не профиль: это отладка оружия ([[Герой на профиле]]) |
| кнопки окна предметов | `Pressed` | `CreateItemCommand`, `UnequipCommand`, `EquipFirstCommand`; итог в `Status`. Панель меняет только модель Core (профиль), героя пересчитывает [[HeroProfileBinder]] |
| ввод | `toggle_debug_panel` (F3 или `` ` ``; на Mac F3 перехватывает система, если не включены стандартные F-клавиши) в `_Input` | открывает или закрывает; при открытии перечитывает все строки. Если фокус на поле ввода текста (`LineEdit`, `TextEdit`), событие не трогает и не помечает обработанным: `` ` `` — та же клавиша, что «ё» |

Отписка в `_ExitTree` (с проверкой `IsInstanceValid`), повторная привязка в `_EnterTree` при возвращении в дерево — тот же приём, что у [[HudRoot]]. Панель может жить меньше героя (её можно убрать из дерева), поэтому от `DamageDealt` она отписывается в `_ExitTree`, как требует правило 7 «Имён» в `CLAUDE.md`. Строка «Последний удар» при возврате с тем же героем сохраняется. Смена оружия героя строку удара не касается: `DamageDealt` пересылает удары и нового, и прежнего оружия. От `WeaponsChanged` панель отписывается там же, где от `DamageDealt` (`UnbindHero`).

## Связи

- Модели: [[StatsComponent]], [[Hero]] (`DamageDealt`).
- Действие ввода: [[InputActions]] (`ToggleDebugPanel`), [[Ввод]].
- Тестовые сцены: [[DebugPanelTest]], [[RangedWeaponTest]] (панель у героя с луком).
- Стоит в главной сцене [[Main]]: `Setup(hero.Stats, hero)`, со строкой удара (см. [[Отладочная панель]]), и `SetupProfile(profile, database)` — окно предметов профиля.
