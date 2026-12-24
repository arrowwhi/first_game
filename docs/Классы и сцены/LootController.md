---
tags: [класс, сцена]
---

# LootController

Оркестратор добычи захода (`DESIGN.md`, раздел 8): по смерти врага бросает его таблицу, раскладывает на арене монеты, зелья, усиление и предмет, применяет подобранное к герою и копит добычу захода до переноса в профиль. Класс `Game.Items.LootController` наследует `Node`, файлы `features/items/LootController.cs` и `features/items/loot_controller.tscn`. Шаг 9.

О заходе и интерфейсе не знает (`CLAUDE.md`, правила 3 и 4 зависимостей). Смерти врагов ему передаёт сборщик: [[Main]] подписывает `DropFor` на сигнал `EnemyDied` у [[RunController]]. Интерфейс слушает его сигналы ([[HudRoot]]). Героя знает только через компоненты [[HealthComponent]] и [[StatsComponent]] и цель типа `Node3D`.

## Порядок работы

1. `Setup(...)` в начале захода.
2. `DropFor(enemyId, position)` на каждую смерть врага.
3. `TakeRunLoot()` в конце захода — забрать накопленное (делает [[Main]]).

Повторный `Setup` начинает новый заход: убирает лежащее, снимает усиления, обнуляет добычу захода. Не забранное через `TakeRunLoot` при этом пропадает, поэтому забирать до него.

## Setup

Две перегрузки:

- `Setup(Node3D target, HealthComponent heroHealth, StatsComponent heroStats, Node3D pickupsRoot, ItemDatabaseDef database, LootTableMapDef lootMap, int tier, ulong seed, int freeBackpackSlots)` — без параметров ступени: пол редкости «только обычный», золото ×1, добыча как до шага 11. Так зовут тестовые сцены и скрипты GDScript.
- `Setup(..., int tier, TierSpec tierLoot, ulong seed, int freeBackpackSlots, HeroClass heroClass = None, float ownClassChance = 0)` (шаг 11, класс — шаг 13) — с параметрами той же ступени ([[TierSpec]]): пол редкости и множитель золота ([[Ступень в добыче]]); класс героя и шанс своего класса для выбора базы предмета ([[Классы героя]]). Так зовёт [[Main]]. Первая перегрузка класса не знает: `HeroClass = None`, шанс 0, выбор базы как до шага 13. Godot регистрирует для скриптов только методы с типами, которые умеет передавать, поэтому эта перегрузка видна только из C#, а скриптам остаётся первая.

| Параметр | Смысл |
|---|---|
| `target` | цель притяжения монет: герой как `Node3D` |
| `heroHealth` | лечение зельем; мёртвый герой ничего не подбирает; по `Died` снимаются усиления |
| `heroStats` | на `Block` вешаются модификаторы усилений |
| `pickupsRoot` | куда класть объекты на арене (в [[Main]] — узел `Pickups`) |
| `database` | базы и бонусы предметов ([[ItemDatabaseDef]]) |
| `lootMap` | какая таблица у какого врага ([[LootTableMapDef]]) |
| `tier` | ступень сложности: уровень выпадающих предметов, не меньше 1 (в [[Main]] — `RunController.Tier`, ступень захода из `Session.SelectedTier`) |
| `tierLoot` | параметры той же ступени: `LootRarityWeights` — пол редкости, `GoldMultiplier` — множитель золота (только во второй перегрузке) |
| `seed` | зерно генератора: одинаковое зерно и одинаковые смерти дают одинаковую добычу |
| `freeBackpackSlots` | сколько ячеек рюкзака профиля свободно: вместимость рюкзака захода ([[RunLoot]]) |

Один `System.Random` на заход; `ulong` превращается в зерно `int` смешиванием (XOR) двух половин. Если чего-то не хватает (правил, сцен, усилений обоих видов, неверная карта), добыча выключается (`IsSetUp == false`) с ошибкой в журнале, и `DropFor` ничего не делает.

## DropFor

1. Таблица по карте: `lootMap.TableFor(enemyId)`. Врага нет в карте — таблица по умолчанию и одно предупреждение `GD.PushWarning` на этот Id (без падения). Затем `LootRoller.Roll(spec, rng)` ([[LootRoller]]), а с параметрами ступени — `LootRoller.Roll(spec, tierLoot.LootRarityWeights, rng)` (редкость — лучшая из броска по таблице и броска по полу) и золото `tierLoot.ScaleGold(gold)` (половина вверх, выпавшее не меньше 1). Золото умножается до раскладки, поэтому монеты, `GoldChanged`, добыча захода и кошелёк профиля считают одно число. На ступени 1 (пол «только обычный», ×1) броски и расход генератора те же, что без ступени. Результат — в `LastDrop`.
2. Выпал предмет — `LootRoller.PickBase(database.BaseSpecs(), HeroClass, OwnClassChance, rng)` ([[LootRoller]]; с `None` — прежний равновероятный выбор) и `ItemGenerator.Generate(база, уровень = ступень, редкость, database.AffixesFor(база), rng)` ([[ItemGenerator]]).
3. Выпал именной (`drop.Named`, шаг 11) — после обычного: `LootRoller.PickNamed(database.NamedSpecs(), rng).Create(ступень)`. Он ложится отдельным объектом вида «предмет» с вариантом материала `_namedItemVariant` (4, оранжевый луч). Именных в базе нет — одно предупреждение в журнале, без падения. Генератор `_rng` один на заход, поэтому лишние броски после смерти босса (шанс именного и выбор именного) сдвигают всю следующую добычу захода. Как работает: [[Именные предметы]].
4. Раскладка **в конце кадра** (`Callable.From(...).CallDeferred()`): смерть обычно приходит из сигнала зоны, пока движок рассылает события физики, а добавлять в это время новые зоны в дерево нельзя. Бросок при этом делается сразу, поэтому порядок бросков — порядок смертей. `ClearArena` и новый `Setup` отменяют ещё не появившуюся добычу (номер захода `_generation`).
5. Объекты: монеты ([[CoinSplit]]: до `MaxCoinsPerDrop` монет, золото поровну), зелье здоровья, зелье маны, усиление, предмет, именной. Один объект ложится в точку смерти, несколько — по кругу радиуса `ScatterRadius` через равные углы. Разброс без случайности: порядок бросков не зависит от числа объектов.

## Подбор

Каждый [[Pickup]] шлёт `Touched(pickup)` при входе тела героя. Контроллер решает:

| Вид | Подбор | Отказ (объект лежит дальше) |
|---|---|---|
| монета | золото в добычу захода, `GoldChanged` | — |
| зелье здоровья | `Heal(HealthPotionFraction × MaxHealth)` | здоровье полное (черновик) |
| зелье маны | `ManaPotionPicked(ManaPotionFraction)` | — |
| усиление | [[Временные усиления]], `BuffStarted` | — |
| предмет | в рюкзак захода, `ItemPicked` | места нет: `BackpackFull` (черновик) |

Мёртвый герой ничего не подбирает: лежащее после поражения в профиль не попадает. После смерти героя монеты перестают лететь к нему. Если герой стоит на зелье, которое не подобралось при полном здоровье, и получил урон, зелье подбирается без нового входа (проверка по `HealthChanged`).

## Сигналы

| Сигнал | Когда |
|---|---|
| `GoldChanged(int total)` | изменилось золото захода; `total` — всё подобранное за заход, включая уже перенесённое в профиль (счётчик в HUD после победы не обнуляется). Приходит и в `Setup` (0) |
| `ItemPicked(string name, int rarity, bool named, Texture2D? icon)` | подобран предмет; `name` — название для интерфейса (`ItemBaseDef.DisplayName`, у именного `NamedItemDef.DisplayName`, без них — Id), `rarity` — число [[Rarity]], `named` — именной предмет, `icon` — значок (`ItemDatabaseDef.IconFor`, [[Иконки предметов]]), `null` — значка нет |
| `BackpackFull()` | герой коснулся предмета, а места нет |
| `BuffStarted(int kind, float duration)` | усиление началось или продлено; `duration` — сколько осталось теперь |
| `BuffEnded(int kind)` | усиление кончилось или снято |
| `HealthPotionPicked(float fraction)` | подобрано зелье здоровья (шаг 12), после лечения; `fraction` — доля максимума. Слушает [[RunSounds]] (звук `potion`) |
| `ManaPotionPicked(float fraction)` | подобрано зелье маны; [[Main]] подписывает на него `ManaComponent.RestoreFraction` героя ([[Мана]]) |

## Методы и свойства

- `ClearArena()` — убрать всё лежащее, в том числе отложенную раскладку.
- `ClearBuffs()` — снять все усиления (на каждое `BuffEnded`).
- `ExperienceFor(enemyId)` — опыт за убийство врага: поле `Experience` его таблицы ([[LootTableDef]], через `LootTableMapDef.TableDefFor`). До `Setup` — ошибка в журнале и 0. Начисляет опыт [[Main]] ([[Герой на профиле]]).
- `TakeRunLoot()` → `RunLootTaken` — забрать накопленное и обнулить ([[RunLoot]]). Повторный вызов без нового подбора пуст. Подбирать после этого можно дальше (после победы), но предметов не больше, чем осталось места в рюкзаке профиля.
- `IsSetUp`, `Seed`, `Tier`, `RunGold` (не забрано), `GoldCollected` (всё за заход), `RunItems`, `FreeItemSlots`, `BuffTimeLeft(kind)`.
- Шаг 13: `HeroClass` и `OwnClassChance` — класс и шанс из последнего `Setup` (для проверок).
- Шаг 11: `GoldMultiplier` (1 без параметров ступени), `HasRarityFloor` (Setup с параметрами ступени), `LastDrop` — [[LootDrop]] последнего `DropFor` с уже умноженным золотом и поднятой редкостью, `null` после `Setup` (для проверок из C#: по нему видно распределение без раскладки).
- Для проверок скриптом на GDScript: `GetPickups()` (массив Godot), `RunItemCount`, `GetRunItemIds()`, `GetRunItemNamedIds()` (Id именных в добыче захода).

Время усилений идёт в `_PhysicsProcess`: с `--fixed-fps` результат повторяется. Подписка на здоровье героя снимается в `_ExitTree` и при новом `Setup`, восстанавливается в `_EnterTree`.

## Сцена `loot_controller.tscn`

| Поле | Значение |
|---|---|
| `_rules` | `data/loot/pickup_rules.tres` ([[PickupRulesDef]]) |
| `_buffs` | `data/loot/buffs/double_damage.tres`, `speed.tres` ([[BuffDef]]) |
| `_coinScene`, `_healthPotionScene`, `_manaPotionScene`, `_buffScene`, `_itemScene` | сцены видов [[Pickup]] в `features/items/pickups/` |

## Связи

- Данные: [[LootTableMapDef]], [[LootTableDef]], [[PickupRulesDef]], [[BuffDef]], [[ItemDatabaseDef]].
- Core: [[LootRoller]], [[ItemGenerator]], [[CoinSplit]], [[RunLoot]], [[BuffTimers]], [[BuffSpec]], [[TierSpec]].
- Объекты: [[Pickup]]. Подключение: [[Main]], [[HudRoot]], [[PickupSandbox]].
- Механизмы: [[Добыча с монстров]], [[Временные усиления]], [[Герой на профиле]] (опыт), [[Ступень в добыче]].
