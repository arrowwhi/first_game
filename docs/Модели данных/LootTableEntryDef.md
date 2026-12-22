---
tags: [модель, ресурс]
---

# LootTableEntryDef

Одна строка карты [[LootTableMapDef]]: Id врага и его таблица добычи. Класс ресурса `Game.Items.LootTableEntryDef : Resource`, файл `features/items/LootTableEntryDef.cs`, помечен `[GlobalClass]`. Шаг 9.

Живёт подресурсом внутри `data/loot/loot_map.tres`: своего файла и своего `Id` у строки нет.

| Поле | Смысл |
|---|---|
| `EnemyId` | `Id` из [[EnemyDef]] врага, то есть имя его файла в `data/enemies/` без расширения. Не пустой, в карте не повторяется |
| `Table` | [[LootTableDef]] этого врага |

Если врага переименовать (сменить `Id`), строку нужно поправить вручную: иначе враг получит таблицу по умолчанию.

## Связи

- Входит в [[LootTableMapDef]]. Механизм: [[Добыча с монстров]].
