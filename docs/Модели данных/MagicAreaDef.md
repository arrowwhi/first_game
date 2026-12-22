---
tags: [модель, ресурс]
---

# MagicAreaDef

Числа пассивной способности оружия. Класс ресурса `Game.Abilities.MagicAreaDef : AbilityDef`, файл `features/abilities/magic/MagicAreaDef.cs`. Экземпляр `data/abilities/magic_area.tres`. Как работает: [[Увеличенная площадь]]. Эффект на заход — [[MagicAreaEffect]] (`CreateEffect()`).

| Поле | В `magic_area.tres` | Смысл |
|---|---|---|
| `AreaPercentPerTake` | 0,2 | на сколько шире радиус удара посоха по площади за взятие |
| `BurstRadiusPerTake` | 1 | радиус взрыва наводящегося снаряда за взятие, м |
| `BurstDamageFactor` | 0,5 | урон взрыва — доля урона посоха |
| `BurstScene` | `area_strike.tscn` из `features/weapons/magic/` | сцена взрыва ([[AreaStrike]]) |

`Kind` = 1, `Weapon` = 3 (магическое), `MaxTakes` = 3: после трёх взятий удар по площади ×1,6, взрыв радиусом 3 м. Числа черновые.
