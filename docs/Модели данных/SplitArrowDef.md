---
tags: [модель, ресурс]
---

# SplitArrowDef

Числа пассивной способности «Раздвоение стрелы». Класс ресурса `Game.Abilities.SplitArrowDef : AbilityDef`, файл `features/abilities/passive/SplitArrowDef.cs`. Экземпляр `data/abilities/split_arrow.tres`. Как работает: [[Раздвоение стрелы]]. Эффект на заход — [[SplitArrowEffect]] (`CreateEffect()`).

| Поле | В `split_arrow.tres` | Смысл |
|---|---|---|
| `SpreadDegrees` | 12 | на сколько градусов вторая стрела отклоняется от первой (против часовой стрелки сверху) |
| `DamageFactor` | 0,6 | доля урона обычной стрелы у второй |

`Kind` = 1 (пассивная), `Weapon` = 2 (дальнобойное: предлагается, только если надет лук), `MaxTakes` = 1 (меняет механику). Числа черновые.
