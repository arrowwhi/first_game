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
- `Validate()` — список ошибок карты: пустая строка, пустой Id врага, строка без таблицы, **повтор Id врага**, нет таблицы по умолчанию. Пусто — карта верна. `TableFor` на неверной карте бросает `InvalidOperationException`; [[LootController]] проверяет карту в `Setup` и выключает добычу с ошибкой в журнале.

## Экземпляр

`data/loot/loot_map.tres`, строки — подресурсы:

| Враг (`EnemyId`) | Таблица |
|---|---|
| `skeleton_minion` | `common_enemy` |
| `skeleton_warrior` | `common_enemy` |
| `elite_warrior` | `elite_enemy` |
| по умолчанию | `common_enemy` |

Таблица `boss` пока ни к кому не привязана: босса ещё нет (шаг 7). Проверка карты — шаг «Карта добычи, подбор и усиления» в [[ItemDataCheck]].

## Связи

- Строки: [[LootTableEntryDef]]. Таблицы: [[LootTableDef]] → [[LootTableSpec]].
- Читает: [[LootController]]. Механизм: [[Добыча с монстров]].
