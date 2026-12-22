---
tags: [модель, ресурс]
---

# DoubleSpinDef

«Двойной оборот» — механическое усиление вихря клинков (предел 1). Класс ресурса `Game.Abilities.DoubleSpinDef : AbilityDef`, файл `features/abilities/upgrades/DoubleSpinDef.cs`. Экземпляр `data/abilities/whirlwind_double_spin.tres`. Эффект на заход — [[DoubleSpinEffect]].

| Поле | Единицы | В `whirlwind_double_spin.tres` | Смысл |
|---|---|---|---|
| `Delay` | с | 0,35 | через сколько после первого удара второй |
| `DamageFactor` | доля | 1 | урон второго удара как доля урона вихря (с усилениями) |

Общие поля [[AbilityDef]]: `Kind` = 3, `Upgrades` — Id применяемой, `MaxTakes` = 1, `Weight` = 1. Числа черновые. Как работает: [[Усиления применяемых]], [[Вихрь клинков]].
