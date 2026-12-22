---
tags: [модель, ресурс]
---

# WideSwingDef

Числа пассивной способности оружия. Класс ресурса `Game.Abilities.WideSwingDef : AbilityDef`, файл `features/abilities/melee/WideSwingDef.cs`. Экземпляр `data/abilities/wide_swing.tres`. Как работает: [[Широкий замах]]. Эффект на заход — [[WideSwingEffect]] (`CreateEffect()`).

| Поле | В `wide_swing.tres` | Смысл |
|---|---|---|
| `ArcPercentPerTake` | 0,25 | на сколько шире зона удара за взятие (доля ширины) |
| `RangePercentPerTake` | 0,25 | на сколько дальше зона удара за взятие (доля глубины) |

`Kind` = 1 (пассивная), `Weapon` = 1 (ближний бой: предлагается, только если в одном из слотов меч), `MaxTakes` = 3. После трёх взятий зона ×1,75. Числа черновые.
