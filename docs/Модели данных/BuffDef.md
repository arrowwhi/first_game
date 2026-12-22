---
tags: [модель, ресурс]
---

# BuffDef

Временное усиление с арены (`DESIGN.md`, раздел 8): вид, длительность и изменения характеристик героя. Класс ресурса `Game.Items.BuffDef : Resource`, файл `features/items/BuffDef.cs`, помечен `[GlobalClass]`. Экземпляры — `data/loot/buffs/`. Шаг 9. В Core уходит записью [[BuffSpec]] через `ToSpec()`.

## Поля

| Поле | Смысл |
|---|---|
| `Id` | имя файла без `.tres` |
| `Kind` | вид [[BuffKind]], в `.tres` числом |
| `Duration` | сколько секунд действует |
| `Effects` | изменения характеристик, подресурсы [[BuffEffectDef]] |

`ToSpec()` собирает [[BuffSpec]]; пустой элемент `Effects` даёт `InvalidOperationException`, неверные числа — исключение конструктора записи.

Список усилений задаёт сцена `features/items/loot_controller.tscn` (поле `_buffs` у [[LootController]]): по одному на каждый вид. Явный список, а не сканирование папки (`CLAUDE.md`, «Данные», правило 5).

## Экземпляры

Числа черновые.

| Файл (`Id`) | `Kind` | `Duration` | Изменения |
|---|---|---|---|
| `double_damage` | `DoubleDamage` (1) | 10 | `DamageBonus` (23): Flat +1 |
| `speed` | `Speed` (2) | 10 | `MoveSpeed`: Percent +0,5 |

«Двойной урон» — прибавка +1 к `DamageBonus`: отдельный итоговый множитель `1 + DamageBonus` в формуле ([[DamageCalculator]]) даёт ровно ×2 при любой силе типа. Подробно — [[Временные усиления]].

## Связи

- Запись: [[BuffSpec]]. Изменения: [[BuffEffectDef]]. Вид: [[BuffKind]].
- Применяет: [[LootController]]. Механизм: [[Временные усиления]].
