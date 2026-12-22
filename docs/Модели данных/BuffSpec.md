---
tags: [модель]
---

# BuffSpec

Временное усиление в Core: вид, длительность и изменения характеристик. Класс `Game.Core.Items.BuffSpec`, файл `core/Items/BuffSpec.cs`. Шаг 9. Ресурс [[BuffDef]] отдаёт эту запись через `ToSpec()`.

В том же файле — запись `BuffEffect(StatId Stat, ModifierKind Kind, float Value)`: одно изменение характеристики (в слое Godot — [[BuffEffectDef]]).

## Члены

| Член | Смысл |
|---|---|
| `Kind` | вид [[BuffKind]] |
| `Duration` | длительность в секундах, больше нуля и конечная |
| `Effects` | `IReadOnlyList<BuffEffect>`, своя копия |
| `CreateModifiers(object source)` | модификаторы ([[Modifier]]) для [[StatBlock]] с источником `source`; по нему же они снимаются одним `StatBlock.RemoveBySource(source)` |

Конструктор проверяет вид, длительность, каждое изменение (не `null`, характеристика и вид модификатора из перечислений, значение конечное) и бросает `ArgumentNullException` или `ArgumentOutOfRangeException`. Это класс, а не `record`: внутри список, и сравнение `record` по значению сравнило бы его по ссылке.

## Тесты

`tests/Items/BuffSpecTests.cs`: поля, копия списка, модификаторы снимаются по источнику, неверные значения отвергаются.

## Связи

- Ресурс: [[BuffDef]]. Время считает [[BuffTimers]]. Применяет [[LootController]]. Механизм: [[Временные усиления]].
