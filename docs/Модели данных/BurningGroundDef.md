---
tags: [модель, ресурс]
---

# BurningGroundDef

«Горящая земля» — механическое усиление огненного шара (предел 1). Класс ресурса `Game.Abilities.BurningGroundDef : AbilityDef`, файл `features/abilities/upgrades/BurningGroundDef.cs`. Экземпляр `data/abilities/fireball_burning_ground.tres`. Эффект на заход — [[BurningGroundEffect]].

| Поле | Единицы | В `fireball_burning_ground.tres` | Смысл |
|---|---|---|---|
| `Strikes` | шт. | 3 | сколько дополнительных ударов после взрыва |
| `Interval` | с | 0,5 | промежуток: удары через 0,5; 1,0; 1,5 с после взрыва |
| `Damage` | урон | 8 | урон одного удара (Magic, растёт от Интеллекта) |
| `RadiusFactor` | доля | 1 | радиус как доля радиуса взрыва (с усилениями площади) |
| `StrikeScene` | сцена | `area_strike.tscn` | удар, корень [[AreaStrike]] |

Общие поля [[AbilityDef]]: `Kind` = 3, `Upgrades` — Id применяемой, `MaxTakes` = 1, `Weight` = 1. Числа черновые. Как работает: [[Усиления применяемых]], [[Огненный шар]].
