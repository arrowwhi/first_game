---
tags: [модель, ресурс]
---

# ChainLightningDef

Числа пассивной способности оружия. Класс ресурса `Game.Abilities.ChainLightningDef : AbilityDef`, файл `features/abilities/magic/ChainLightningDef.cs`. Экземпляр `data/abilities/chain_lightning.tres`. Как работает: [[Цепная молния]]. Эффект на заход — [[ChainLightningEffect]] (`CreateEffect()`).

| Поле | В `chain_lightning.tres` | Смысл |
|---|---|---|
| `Jumps` | 2 | сколько перескоков после первого попадания |
| `Radius` | 5 | в каком радиусе от предыдущей цели ищется следующая, м |
| `DamageFactor` | 0,5 | урон перескока — доля урона первого попадания |
| `BoltScene` | `chain_lightning_bolt.tscn` | видимая линия перескока ([[ChainLightningBolt]]) |

`Kind` = 1, `Weapon` = 3, `MaxTakes` = 1. Числа черновые.
