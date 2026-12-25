---
tags: [класс, интерфейс, отладка, данные]
---

# AdminData

Модель админки данных: копии файлов данных, списки вкладок, правка, отмена, запись, копия ресурса, пометки, пункты выбора по Id и данные для превью. Обычный класс C# `Game.DevTools.AdminData` (не узел), файл `features/dev_tools/admin/AdminData.cs`. Экран [[DataAdminScreen]] зовёт её методы и слушает событие `Changed(AdminEntry)`. Как всё работает — [[Админка данных]].

Строка списка — `AdminEntry` (`AdminEntry.cs`): вкладка `AdminTab`, ресурс-копия, путь (он же ключ), Id, название, номер вида для фильтра, `Dirty`, пометки.

| Член | Смысл |
|---|---|
| `Load()` | новая копия графа ([[AdminGraph]]): `item_database.tres`, `ability_pool.tres`, `loot_map.tres`, `profile_rules.tres`, все файлы `data/enemies/`; классы — `Classes` правил профиля; волны уровня — из кеша, только чтобы знать, какие враги в них стоят и из какой сцены брать модель |
| `CanWrite`, `WriteBlockedReason` | запись только при запуске из проекта |
| `SetValue(entry, field, value)` | правка копии через [[AdminFields]], `Dirty = true` |
| `Revert(entry)` | значения с диска (`CacheMode.Ignore`) переносятся в копию, связи копий не рвутся |
| `Save(entries)` | [[AdminValidator]] по всему графу → тексты всех файлов (`Prepare`: `ResourceSaver` → [[TresText]] → чтение с диска, файл сразу возвращается к прежнему тексту); не готов хоть один — не пишется ни один → запись готовых текстов → кеш врагов и способностей (`CacheMode.Replace`, `RefreshesCache`) → снимок [[BalanceSnapshot]]. Сорвалась запись на середине — ошибка перечисляет записанные и незаписанные файлы |
| `CopyBlocker`, `CopyProblem`, `CreateCopy(source, id)` | копия рядом с исходным, регистрация в списке, проверка, откат при ошибке. Пока есть несохранённые правки (`HasUnsaved`), копия не делается: `UnsavedCopyHint` |
| `FreshDatabase()`, `FreshPool()`, `FreshLootMap()` | `Duplicate(false)` списков: те же копии-элементы, пустые кеши записей Core — для проверок и превью |
| `ChoicesFor(resource, property)` | пункты выбора для поля с Id: класс базы, стартовые оружие и щит класса; `null` — обычное поле |
| `PreviewItem(entry, level)` | экземпляр предмета для [[AdminItemPreview]] |
| `TableOf(enemy)`, `HasLootRow`, `EnemyScene(entry)` | таблица добычи врага и сцена для модели |

Почему предметы и классы не обновляются в кеше игры до перезапуска: `RefreshesCache` и раздел «Как идёт запись» в [[Админка данных]].
