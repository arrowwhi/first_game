---
tags: [модель, ресурс]
---

# CritChanceDef

Числа пассивной способности «Шанс крита». Класс ресурса `Game.Abilities.CritChanceDef : AbilityDef`, файл `features/abilities/CritChanceDef.cs`. Экземпляр `data/abilities/crit_chance.tres`.

| Поле | В `crit_chance.tres` | Смысл |
|---|---|---|
| `BonusPerTake` | 0,05 | прибавка к шансу крита за одно взятие (доля) |

`Kind` = 1 (пассивная), `Weapon` = 0 (общая), `MaxTakes` = 3. Каждое взятие [[RunAbilitiesController]] вешает на героя `Modifier(CritChance, Flat, BonusPerTake, контроллер)` ([[Modifier]]); три взятия — три модификатора, четвёртое не даёт [[RunAbilities]]. Шанс у героя: 0,05 базы + 0,05 за взятие, до 0,2. Числа черновые.
