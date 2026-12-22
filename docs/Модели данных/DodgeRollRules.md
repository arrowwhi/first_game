---
tags: [модель]
---

# DodgeRollRules

Числа переката: дальность, длительность, перезарядка. Неизменяемая запись `Game.Core.Combat.DodgeRollRules`, файл `core/Combat/DodgeRollRules.cs`. Создаётся из [[DodgeRollMoveDef]] через `ToSpec()`.

| Свойство | Смысл | Ограничение |
|---|---|---|
| `Distance` | дальность рывка, м | больше 0 |
| `Duration` | длительность рывка, с | больше 0 |
| `Cooldown` | перезарядка, с, от начала рывка | не меньше 0 |
| `Speed` | `Distance / Duration`, м/с | — |

Конструктор проверяет ограничения и конечность чисел и бросает `ArgumentOutOfRangeException`. Состояние — [[DodgeRollState]]. Механизм: [[Перекат]].
