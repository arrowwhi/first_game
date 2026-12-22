---
tags: [модель, ресурс]
---

# RicochetDef

Числа пассивной способности оружия. Класс ресурса `Game.Abilities.RicochetDef : AbilityDef`, файл `features/abilities/ranged/RicochetDef.cs`. Экземпляр `data/abilities/ricochet.tres`. Как работает: [[Рикошет]]. Эффект на заход — [[RicochetEffect]] (`CreateEffect()`).

| Поле | В `ricochet.tres` | Смысл |
|---|---|---|
| `Bounces` | 1 | сколько раз стрела отскакивает после попадания |
| `Radius` | 6 | в каком радиусе от задетого врага ищется следующий, м |

`Kind` = 1, `Weapon` = 2, `MaxTakes` = 1. Числа черновые.
