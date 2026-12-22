---
tags: [модель, ресурс]
---

# ShieldThornsDef

Числа пассивной способности оружия. Класс ресурса `Game.Abilities.ShieldThornsDef : AbilityDef`, файл `features/abilities/melee/ShieldThornsDef.cs`. Экземпляр `data/abilities/shield_thorns.tres`. Как работает: [[Шипы на щите]]. Эффект на заход — [[ShieldThornsEffect]] (`CreateEffect()`).

| Поле | В `shield_thorns.tres` | Смысл |
|---|---|---|
| `ReturnPercentPerTake` | 0,3 | доля принятого щитом урона, которая возвращается атакующему, за взятие |

`Kind` = 1, `Weapon` = 1 (щит поднимается только с мечом), `MaxTakes` = 3: после трёх взятий возвращается 90%. Числа черновые.
