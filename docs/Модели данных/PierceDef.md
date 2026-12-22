---
tags: [модель, ресурс]
---

# PierceDef

Числа пассивной способности оружия. Класс ресурса `Game.Abilities.PierceDef : AbilityDef`, файл `features/abilities/ranged/PierceDef.cs`. Экземпляр `data/abilities/pierce.tres`. Как работает: [[Пробивание насквозь]]. Эффект на заход — [[PierceEffect]] (`CreateEffect()`).

| Поле | В `pierce.tres` | Смысл |
|---|---|---|
| `ExtraTargets` | 2 | сколько врагов стрела пробивает, не останавливаясь: всего до 1 + 2 = 3 целей |

`Kind` = 1, `Weapon` = 2 (дальнобойное), `MaxTakes` = 1. Числа черновые.
