---
tags: [модель, ресурс]
---

# DodgeRollMoveDef

Числа переката лучника ([[Перекат]]). Наследник [[HeroMoveDef]], файл `shared/moves/DodgeRollMoveDef.cs`, экземпляр `data/moves/dodge_roll.tres` («Перекат»).

| Поле | `dodge_roll.tres` | Смысл |
|---|---|---|
| `Distance` | 4 | дальность рывка, м |
| `Duration` | 0,3 | длительность рывка и неуязвимости, с |
| `Cooldown` | 2,5 | перезарядка, с, от начала рывка |
| `PassThroughEnemies` | `true` | на время рывка тело героя не сталкивается с телами врагов (слой `enemy`); сквозь стены рывок не идёт никогда |

`ToSpec()` → [[DodgeRollRules]] (неверные числа — `ArgumentOutOfRangeException`, узел [[DodgeRoll]] пишет ошибку, переката нет). `PassThroughEnemies` в Core не уходит: это правило физики, его применяет узел.
