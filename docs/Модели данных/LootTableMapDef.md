---
tags: [модель, ресурс]
---

# LootTableMapDef

Какая таблица добычи у какого врага. Класс ресурса `Game.Items.LootTableMapDef : Resource`, файл `features/items/LootTableMapDef.cs`, помечен `[GlobalClass]`. Экземпляр — `data/loot/loot_map.tres`. Шаг 9.

## Зачем отдельная карта

Поля с таблицей в [[EnemyDef]] нет: фича врагов не видит фичу предметов (`CLAUDE.md`, правило 3 зависимостей: `items` правее `enemies`). Поэтому связь лежит на стороне предметов и идёт по строке `EnemyDef.Id`: заход сообщает о смерти врага его Id (сигнал `EnemyDied` у [[RunController]]), а [[LootController]] ищет таблицу по карте. Это черновое решение.

## Поля

| Поле | Смысл |
|---|---|
| `Id` | имя файла без `.tres` |
| `Entries` | строки [[LootTableEntryDef]]: Id врага и его [[LootTableDef]] |
| `DefaultTable` | таблица для врага, которого нет в карте, и для пустого Id. Обязательна |

## Методы

- `TableFor(enemyId)` — запись [[LootTableSpec]] таблицы врага; нет в карте — таблица по умолчанию. Записи строятся при первом вызове и кешируются: один ресурс таблицы — одна запись.
- `TableDefFor(enemyId)` — сам ресурс [[LootTableDef]] врага (или таблица по умолчанию); для полей, которых нет в записи, например `Experience`. Неверная карта — `InvalidOperationException`, как у `TableFor`.
- `HasEntry(enemyId)` — есть ли у врага своя строка. Нет — `TableFor` всё равно вернёт таблицу по умолчанию, а [[LootController]] один раз на Id пишет предупреждение `GD.PushWarning`: новый враг (стрелок, босс) работает и до записи в карту.
- `Validate()` — список ошибок карты: пустая строка, пустой Id врага, строка без таблицы, **повтор Id врага**, нет таблицы по умолчанию. Пусто — карта верна. `TableFor` на неверной карте бросает `InvalidOperationException`; [[LootController]] проверяет карту в `Setup` и выключает добычу с ошибкой в журнале.

## Экземпляр

`data/loot/loot_map.tres`, строки — подресурсы:

| Враг (`EnemyId`) | Таблица |
|---|---|
| `skeleton_minion` | `common_enemy` |
| `skeleton_warrior` | `common_enemy` |
| `elite_warrior` | `elite_enemy` |
| `skeleton_mage` | `common_enemy` |
| `skeleton_archer` | `common_enemy` |
| `skeleton_boss` | `boss` |
| по умолчанию | `common_enemy` |

Таблица `boss` — у босса [[SkeletonBoss]]. Каждый враг из `data/enemies/` записан явно, даже если его таблица совпадает с таблицей по умолчанию. Это проверяет шаг «Карта добычи, подбор и усиления» в [[ItemDataCheck]]: враг, которого нет ни в карте, ни в списке «по умолчанию сознательно», даёт предупреждение в сводке (не провал): враги приходят из своих веток раньше, чем их запишут в карту. Запись о несуществующем враге (опечатка в Id) — провал.

## Связи

- Строки: [[LootTableEntryDef]]. Таблицы: [[LootTableDef]] → [[LootTableSpec]].
- Читает: [[LootController]]. Механизм: [[Добыча с монстров]].
