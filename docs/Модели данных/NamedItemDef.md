---
tags: [модель, ресурс]
---

# NamedItemDef

Именной предмет в данных. Класс ресурса `Game.Items.NamedItemDef : Resource`, файл `features/items/NamedItemDef.cs`, помечен `[GlobalClass]`. Экземпляры лежат в `data/items/named/`, список — поле `NamedItems` у [[ItemDatabaseDef]]. Шаг 11. В Core уходит записью [[NamedItemSpec]] через `ToSpec()`. Как работает: [[Именные предметы]].

## Поля

| Поле | Тип | Смысл |
|---|---|---|
| `Id` | `string` | имя файла без `.tres`; на него ссылается сохранение (`namedId`), не менять |
| `DisplayName` | `string` | название для интерфейса: подсказка, сообщение о подборе |
| `Icon` | `Texture2D?` | свой значок, отличный от значка базы ([[Иконки предметов]]). Необязателен: пустой — берётся `Icon` базы (`ItemDatabaseDef.IconFor`). В Core и в сохранение не попадает |
| `Base` | [[ItemBaseDef]] | база; должна стоять в `ItemDatabaseDef.Bases` |
| `Rarity` | [[Rarity]] | редкость, по умолчанию эпическая |
| `Affixes` | `Array<NamedAffixDef>` | бонусы с заданными значениями на уровне 1 |

## NamedAffixDef

Один бонус именного предмета. Класс ресурса `Game.Items.NamedAffixDef : Resource`, файл `features/items/NamedAffixDef.cs`, в `.tres` хранится подресурсом.

| Поле | Смысл |
|---|---|
| `Affix` | ресурс [[AffixDef]]: характеристика, вид, название |
| `Value` | значение на уровне 1; границы `Min`/`Max` бонуса к нему не применяются |

`ToRoll()` даёт [[AffixRoll]]; пустой `Affix` — `InvalidOperationException`.

## ToSpec

- `ToSpec()` строит запись базы сам.
- `ToSpec(ItemBaseSpec itemBase)` берёт готовую запись базы и проверяет, что её Id совпадает с `Base.Id`. Так `ItemDatabaseDef.NamedSpecs()` отдаёт именным ту же запись базы, что у обычных предметов.

Неверные числа — исключение конструктора [[NamedItemSpec]]. Проверяет данные сцена [[ItemDataCheck]].

## Экземпляры

Шесть именных, все эпические. Таблица с числами — в [[Именные предметы]].
